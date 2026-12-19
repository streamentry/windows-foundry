"""Usage statistics are mandatory (AGENTS.md): these tests fail when an app or the template loses any part of the wiring."""
import importlib.util
from pathlib import Path
import shutil
import tempfile
import unittest

source=Path(__file__).resolve().parents[1]/"foundry.py"
spec=importlib.util.spec_from_file_location("foundry",source)
f=importlib.util.module_from_spec(spec)
spec.loader.exec_module(f)

APP="reference-counter"
ENTRY=Path("apps/reference-counter/src/ReferenceCounter.App")

class TelemetryGuardTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.root=Path(self.temp.name)
        for name in ("libs","templates"):
            shutil.copytree(f.ROOT/name,self.root/name,ignore=shutil.ignore_patterns("bin","obj",".vs"))
        shutil.copy(f.ROOT/"Directory.Packages.props",self.root/"Directory.Packages.props")
        (self.root/"apps").mkdir()
        shutil.copytree(f.ROOT/"apps"/APP,self.root/"apps"/APP,ignore=shutil.ignore_patterns("bin","obj",".vs"))

    def tearDown(self):
        self.temp.cleanup()

    def edit(self,relative,old,new):
        path=self.root/relative
        text=path.read_text(encoding="utf-8-sig")
        self.assertIn(old,text)
        path.write_text(text.replace(old,new),encoding="utf-8")

    def assertFails(self,message):
        with self.assertRaisesRegex(ValueError,message):
            f.validate(self.root)

    def test_every_real_app_is_wired(self):
        apps,_=f.validate(f.ROOT)
        edges=f.graph(f.ROOT)
        self.assertGreater(len(apps),0)
        for slug,m in apps.items():
            with self.subTest(app=slug):
                f.telemetry_ok(f.ROOT.resolve(),slug,m,edges)

    def test_generated_app_is_wired_with_its_own_app_id(self):
        f.validate(self.root)
        dest=f.new_app(self.root,"usage-sample","Usage Sample")
        code=(dest/"src"/"UsageSample.App"/"App.xaml.cs").read_text(encoding="utf-8")
        self.assertIn('Foundry.UsageStatistics.Start("windowsfoundry.usagesample", "usage-sample");',code)
        self.assertIn("Foundry.Telemetry.csproj",(dest/"UsageSample.slnx").read_text(encoding="utf-8"))

    def test_missing_library_reference_fails(self):
        lib='    <ProjectReference Include="../../../../libs/Foundry.Telemetry/Foundry.Telemetry.csproj" />\n'
        self.edit(ENTRY/"ReferenceCounter.App.csproj",lib,"")
        self.edit("apps/reference-counter/ReferenceCounter.slnx",'  <Project Path="../../libs/Foundry.Telemetry/Foundry.Telemetry.csproj" />\n',"")
        self.assertFails("must reference libs/Foundry.Telemetry")

    def test_missing_or_wrong_start_fails(self):
        self.edit(ENTRY/"App.xaml.cs",'"windowsfoundry.referencecounter"','"windowsfoundry.other"')
        self.assertFails("must call Foundry.UsageStatistics.Start")

    def test_missing_stop_fails(self):
        self.edit(ENTRY/"App.xaml.cs","        window.Closed += (_, _) => Foundry.UsageStatistics.Stop();\n","")
        self.assertFails("UsageStatistics.Stop")

    def test_missing_switch_fails(self):
        self.edit(ENTRY/"MainWindow.xaml",'<ToggleSwitch x:Name="ShareUsageToggle" x:Uid="ShareUsageToggle" />',"")
        self.assertFails("ShareUsageToggle")

    def test_unlabelled_switch_fails(self):
        self.edit(ENTRY/"MainWindow.xaml",'x:Name="ShareUsageToggle" x:Uid="ShareUsageToggle"','x:Name="ShareUsageToggle"')
        self.assertFails("needs the header")

    def test_missing_privacy_link_fails(self):
        self.edit(ENTRY/"MainWindow.xaml","https://runlumi.app/windows/privacy/","https://example.com/")
        self.assertFails("privacy policy")

    def test_unbound_switch_fails(self):
        self.edit(ENTRY/"MainWindow.xaml.cs","        Foundry.UsageStatistics.Bind(ShareUsageToggle);\n","")
        self.assertFails("Bind")

    def test_msix_without_network_capability_fails(self):
        self.edit("templates/msix/Package.appxmanifest.tpl",'    <Capability Name="internetClient" />\n',"")
        self.assertFails("internetClient")

    def test_third_party_analytics_sdk_fails(self):
        self.edit("Directory.Packages.props","</ItemGroup>",'  <PackageVersion Include="Microsoft.AppCenter.Analytics" Version="5.0.0" />\n  </ItemGroup>')
        self.assertFails("Third-party analytics")

if __name__=="__main__":
    unittest.main()
