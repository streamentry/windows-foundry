import importlib.util
import json
from pathlib import Path
import re
import shutil
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile

TOOLS = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("foundry_msix", TOOLS / "foundry_msix.py")
x = importlib.util.module_from_spec(spec)
spec.loader.exec_module(x)
NS = {"m": "http://schemas.microsoft.com/appx/manifest/foundation/windows10",
      "uap": "http://schemas.microsoft.com/appx/manifest/uap/windows10"}
# Synthetic Partner Center-shaped values for tests only; they identify no real product.
SYNTHETIC_IDENTITY = {"identityName": "12345Example.SyntheticApp", "publisher": "CN=00000000-0000-0000-0000-000000000000",
                      "publisherDisplayName": "Synthetic Publisher", "storeProductId": "9ZZZZZZZZZZZ"}


class MsixTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        shutil.copytree(TOOLS.parent / "templates", self.root / "templates")
        self.app = self.root / "apps" / "sample-app"
        self.app.mkdir(parents=True)
        self.manifest = {"slug": "sample-app", "displayName": 'Sample & "Quoted" café', "status": "prototype"}

    def tearDown(self):
        self.temp.cleanup()

    def read(self, stage_dir):
        return ET.parse(stage_dir / "Package.appxmanifest").getroot()

    def test_version_mapping(self):
        self.assertEqual("1.2.3.0", x.package_version("1.2.3"))
        for bad in ("1.2", "1.2.3.4", "01.2.3", "1.2.65536", "a.b.c"):
            with self.assertRaises(ValueError, msg=bad):
                x.package_version(bad)

    def test_test_flavor_renders_local_test_identity_and_assets(self):
        stage_dir = self.root / "stage"
        identity = x.stage(self.root, self.manifest, "test", "0.1.0", stage_dir)
        doc = self.read(stage_dir)
        node = doc.find("m:Identity", NS)
        self.assertEqual("WindowsFoundry.LocalTest.SampleApp", node.get("Name"))
        self.assertEqual("CN=Windows Foundry Local Test", node.get("Publisher"))
        self.assertEqual("0.1.0.0", node.get("Version"))
        self.assertEqual('Sample & "Quoted" café (local test)', doc.find("m:Properties/m:DisplayName", NS).text)
        self.assertEqual(identity["identityName"], node.get("Name"))
        for name, size in x.ASSETS.items():
            self.assertEqual(size, x.png_size(stage_dir / "Assets" / name))
        # Every logo the manifest references must be staged.
        visual = doc.find(".//uap:VisualElements", NS)
        referenced = {visual.get("Square150x150Logo"), visual.get("Square44x44Logo"),
                      visual.find("uap:DefaultTile", NS).get("Wide310x150Logo"), doc.find("m:Properties/m:Logo", NS).text}
        self.assertEqual({"Assets\\" + n for n in x.ASSETS}, referenced)

    def test_only_listed_apps_write_the_real_registry(self):
        def stage(slug):
            app = self.root / "apps" / slug
            if not app.exists():
                shutil.copytree(self.root / "apps" / self.manifest["slug"], app)
            x.stage(self.root, {**self.manifest, "slug": slug}, "test", "0.1.0", self.root / ("stage-" + slug))
            return (self.root / ("stage-" + slug) / "Package.appxmanifest").read_text(encoding="utf-8")
        plain, real = stage(self.manifest["slug"]), stage("context-menu-manager")
        self.assertNotIn("unvirtualizedResources", plain)
        self.assertNotIn("RegistryWriteVirtualization", plain)
        self.assertIn('<rescap:Capability Name="unvirtualizedResources" />', real)
        self.assertIn("<desktop6:RegistryWriteVirtualization>disabled<", real)
        # Windows 11 opts out for this one key only; every other write stays private to the package.
        self.assertEqual([r"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked"],
                         re.findall("<virtualization:ExcludedKey>(.*?)</virtualization:ExcludedKey>", real))
        ET.fromstring(real)
        self.assertEqual({"context-menu-manager"}, set(x.REAL_REGISTRY_APPS))

    def test_store_flavor_fails_closed_without_status_identity_or_artwork(self):
        with self.assertRaisesRegex(ValueError, "beta or ready"):
            x.stage(self.root, self.manifest, "store", "1.0.0", self.root / "s1")
        ready = {**self.manifest, "status": "ready"}
        with self.assertRaisesRegex(ValueError, "Missing Partner Center identity"):
            x.stage(self.root, ready, "store", "1.0.0", self.root / "s2")
        (self.app / "store").mkdir()
        (self.app / "store" / "identity.json").write_text(json.dumps(SYNTHETIC_IDENTITY), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "Missing original Store artwork"):
            x.stage(self.root, ready, "store", "1.0.0", self.root / "s3")
        assets = self.app / "store" / "assets"
        assets.mkdir()
        for name, size in x.ASSETS.items():
            (assets / name).write_bytes(x.solid_png(size[0] + 1, size[1], (1, 2, 3)))
        with self.assertRaisesRegex(ValueError, "must be"):
            x.stage(self.root, ready, "store", "1.0.0", self.root / "s4")
        for name, size in x.ASSETS.items():
            (assets / name).write_bytes(x.solid_png(*size, (1, 2, 3)))
        x.stage(self.root, ready, "store", "1.0.0", self.root / "s5")
        node = self.read(self.root / "s5").find("m:Identity", NS)
        self.assertEqual(SYNTHETIC_IDENTITY["identityName"], node.get("Name"))
        self.assertEqual(SYNTHETIC_IDENTITY["publisher"], node.get("Publisher"))

    def test_store_identity_rejects_malformed_or_test_values(self):
        (self.app / "store").mkdir()
        ready = {**self.manifest, "status": "beta"}
        for patch in ({"publisher": x.TEST_PUBLISHER}, {"publisher": "CN=X, " + x.UNSIGNED_OID}, {"storeProductId": "ABC"}, {"identityName": "bad name"},
                      {"extra": "x"}):
            (self.app / "store" / "identity.json").write_text(json.dumps({**SYNTHETIC_IDENTITY, **patch}), encoding="utf-8")
            with self.assertRaises(ValueError, msg=patch):
                x.store_identity(self.app, ready)

    def test_store_build_mode_and_unsigned(self):
        props = x.msbuild_properties("store", "win-arm64", "1.0.0", Path("C:/s"), Path("C:/o"))
        self.assertIn("-p:UapAppxPackageBuildMode=StoreUpload", props)
        self.assertIn("-p:AppxPackageSigningEnabled=false", props)
        self.assertIn("-p:UapAppxPackageBuildMode=SideloadOnly", x.msbuild_properties("test", "win-x64", "1.0.0", Path("C:/s"), Path("C:/o")))
        with self.assertRaises(ValueError):
            x.msbuild_properties("test", "win-x86", "1.0.0", Path("C:/s"), Path("C:/o"))

    def test_packages_use_the_shared_runtime(self):
        for flavor in ("test", "store"):
            props = x.msbuild_properties(flavor, "win-x64", "1.0.0", Path("C:/s"), Path("C:/o"))
            self.assertIn("-p:WindowsAppSDKSelfContained=false", props)
        out = self.root / "package"
        (out / "Dependencies" / "x64").mkdir(parents=True)
        (out / "Dependencies" / "x64" / "Microsoft.WindowsAppRuntime.2.msix").write_bytes(b"")

        def build(name, dependency, extra=()):
            body = f'<Package xmlns="{NS["m"]}"><Dependencies>{dependency}</Dependencies></Package>'
            with zipfile.ZipFile(out / name, "w") as z:
                z.writestr("AppxManifest.xml", body)
                for item in extra:
                    z.writestr(item, "x")
            return out / name
        runtime = '<PackageDependency Name="Microsoft.WindowsAppRuntime.2" />'
        good = build("good.msix", runtime)
        self.assertEqual([good], x.built_packages(out))
        x.verify_runtime_dependency(good)
        with zipfile.ZipFile(out / "good.msixupload", "w") as z:
            z.write(good, "good.msix")
        x.verify_runtime_dependency(out / "good.msixupload")
        with self.assertRaisesRegex(ValueError, "does not declare"):
            x.verify_runtime_dependency(build("none.msix", ""))
        with self.assertRaisesRegex(ValueError, "also bundles"):
            x.verify_runtime_dependency(build("both.msix", runtime, ["Microsoft.UI.Xaml.dll"]))
        x.verify_programs(build("app.msix", runtime, ["App.exe", "App.runtimeconfig.json"]))
        with self.assertRaisesRegex(ValueError, "helper.runtimeconfig.json"):
            x.verify_programs(build("helper.msix", runtime, ["App.exe", "App.runtimeconfig.json", "Helper.runtimeconfig.json"]))


if __name__ == "__main__":
    unittest.main()
