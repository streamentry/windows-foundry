"""MSIX distribution adapter (account-independent part).

Two flavors:
- ``test``: a local sideload identity that can never be uploaded to the Store. Its publisher matches the
  local test certificate (tools/msix-test-cert.ps1), which signs it for install, update and uninstall tests.
  Placeholder artwork is generated and is never customer-facing.
- ``store``: requires the identity assigned by Partner Center (apps/<slug>/store/identity.json) and original
  artwork (apps/<slug>/store/assets). It fails closed when either is missing; identity values are never
  derived from ``appId``. Microsoft signs Store packages after certification, so nothing is signed here.

Both flavors use the shared Windows App Runtime framework package instead of bundling the Windows App SDK: the Store
installs and services it, and each package stays small. Unpackaged (Velopack) builds still bundle it.
"""
import html
import io
import json
from pathlib import Path
import re
import struct
import xml.etree.ElementTree as ET
import zipfile
import zlib

UNSIGNED_OID = "OID.2.25.311729368913984317654407730594956997722=1"
# Must equal the subject of the local test certificate created by tools/msix-test-cert.ps1. Windows rejects
# unsigned packages with Executable activations (0x80073D2B), so test packages are signed with that certificate.
TEST_PUBLISHER = "CN=Windows Foundry Local Test"
TEST_PUBLISHER_DISPLAY = "Windows Foundry (local test)"
FLAVORS = {"test", "store"}
STORE_STATUSES = {"beta", "ready"}
IDENTITY_KEYS = {"identityName", "publisher", "publisherDisplayName", "storeProductId"}
IDENTITY_NAME = re.compile(r"[A-Za-z0-9][-.A-Za-z0-9]{2,49}")
STORE_PRODUCT_ID = re.compile(r"9[A-Z0-9]{11}")
PUBLISHER = re.compile(r"CN=[^\x00-\x1f]{1,8189}")
# Package-relative logo files referenced by templates/msix/Package.appxmanifest.tpl and their pixel sizes.
ASSETS = {
    "StoreLogo.png": (50, 50),
    "Square44x44Logo.png": (44, 44),
    "Square150x150Logo.png": (150, 150),
    "Wide310x150Logo.png": (310, 150),
}


def _require(condition, message):
    if not condition:
        raise ValueError(message)


def package_version(version):
    """Convert SemVer X.Y.Z to the four-part MSIX version X.Y.Z.0 (Store reserves the last field)."""
    parts = version.split(".")
    _require(len(parts) == 3 and all(p.isdigit() and (p == "0" or not p.startswith("0")) for p in parts),
             f"Invalid version: {version}")
    _require(all(int(p) <= 65535 for p in parts), f"MSIX version fields must be <= 65535: {version}")
    return version + ".0"


def pascal(slug):
    return "".join(x.capitalize() for x in slug.split("-"))


def test_identity(manifest):
    name = "WindowsFoundry.LocalTest." + pascal(manifest["slug"])
    _require(IDENTITY_NAME.fullmatch(name), f"Test identity name too long or invalid: {name}")
    return {
        "identityName": name,
        "publisher": TEST_PUBLISHER,
        "publisherDisplayName": TEST_PUBLISHER_DISPLAY,
        "displayName": manifest["displayName"] + " (local test)",
    }


def store_identity(app_folder, manifest):
    _require(manifest["status"] in STORE_STATUSES,
             f"Store packages require status beta or ready; {manifest['slug']} is {manifest['status']}")
    path = app_folder / "store" / "identity.json"
    _require(path.is_file(), f"Missing Partner Center identity: {path}. Copy the values from Partner Center > "
                             "Product identity; never infer them.")
    data = json.loads(path.read_text(encoding="utf-8"))
    _require(isinstance(data, dict) and set(data) == IDENTITY_KEYS and all(isinstance(v, str) for v in data.values()),
             f"{path} must contain exactly {sorted(IDENTITY_KEYS)} as strings")
    _require(IDENTITY_NAME.fullmatch(data["identityName"]), "Invalid identityName")
    _require(PUBLISHER.fullmatch(data["publisher"]) and UNSIGNED_OID not in data["publisher"]
             and data["publisher"] != TEST_PUBLISHER, "Invalid publisher")
    _require(data["publisherDisplayName"].strip(), "Invalid publisherDisplayName")
    _require(STORE_PRODUCT_ID.fullmatch(data["storeProductId"]), "Invalid storeProductId")
    return {**data, "displayName": manifest["displayName"]}


def png_size(path):
    raw = path.read_bytes()[:24]
    _require(len(raw) == 24 and raw[:8] == b"\x89PNG\r\n\x1a\n" and raw[12:16] == b"IHDR", f"Not a PNG: {path}")
    return struct.unpack(">II", raw[16:24])


def solid_png(width, height, rgb):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    row = b"\x00" + bytes(rgb) * width
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(row * height, 9)) + chunk(b"IEND", b""))


def stage_assets(flavor, app_folder, dest):
    dest.mkdir(parents=True, exist_ok=True)
    if flavor == "test":
        for name, size in ASSETS.items():
            (dest / name).write_bytes(solid_png(*size, (0x5A, 0x5A, 0x5A)))
        return
    source = app_folder / "store" / "assets"
    for name, size in ASSETS.items():
        path = source / name
        _require(path.is_file() and not path.is_symlink(), f"Missing original Store artwork: {path}")
        _require(png_size(path) == size, f"{path} must be {size[0]}x{size[1]} pixels")
        (dest / name).write_bytes(path.read_bytes())


# Windows keeps a packaged app's HKCU\\Software writes in a private copy that other programs cannot see. These apps exist
# to change a setting File Explorer reads, so their packages opt out. The capability is restricted: add an app only when
# its feature is broken without it, with a drive that checks the registry from outside the app. Name only the keys the
# app writes: Windows 11 opts out for those keys alone, and older Windows, which ignores the key list, for all of HKCU.
# Microsoft refused the capability when the package opted out everywhere (Explorer Doctor, 2026-12-24).
REAL_REGISTRY_APPS = {
    "context-menu-manager": (r"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked",),
}


def registry_property(keys):
    if not keys:
        return ""
    excluded = "".join("        <virtualization:ExcludedKey>HKEY_CURRENT_USER\\" + html.escape(k)
                       + "</virtualization:ExcludedKey>\n" for k in keys)
    return ("    <desktop6:RegistryWriteVirtualization>disabled</desktop6:RegistryWriteVirtualization>\n"
            "    <virtualization:RegistryWriteVirtualization>\n      <virtualization:ExcludedKeys>\n" + excluded
            + "      </virtualization:ExcludedKeys>\n    </virtualization:RegistryWriteVirtualization>\n")


def render_manifest(template, identity, version, description, real_registry=()):
    template = template.replace(
        "__REGISTRY_PROPERTY__",
        registry_property(real_registry),
    ).replace("__REGISTRY_CAPABILITY__",
              '    <rescap:Capability Name="unvirtualizedResources" />\n' if real_registry else "")
    values = {
        "__IDENTITY_NAME__": identity["identityName"],
        "__PUBLISHER__": identity["publisher"],
        "__VERSION__": package_version(version),
        "__DISPLAY_NAME__": identity["displayName"],
        "__PUBLISHER_DISPLAY_NAME__": identity["publisherDisplayName"],
        "__DESCRIPTION__": description,
    }
    text = template
    for key, value in values.items():
        text = text.replace(key, html.escape(value, quote=True))
    _require("__" not in text.replace("$targetnametoken$", "").replace("$targetentrypoint$", ""),
             "Unrendered manifest token")
    return text


def stage(root, manifest, flavor, version, stage_dir):
    """Write Package.appxmanifest and Assets/ into stage_dir and return the identity used."""
    _require(flavor in FLAVORS, f"Unknown MSIX flavor: {flavor}")
    _require(manifest["status"] != "retired", "Retired app cannot package")
    app_folder = root / "apps" / manifest["slug"]
    identity = test_identity(manifest) if flavor == "test" else store_identity(app_folder, manifest)
    template = (root / "templates" / "msix" / "Package.appxmanifest.tpl").read_text(encoding="utf-8")
    stage_dir.mkdir(parents=True, exist_ok=True)
    text = render_manifest(template, identity, version, manifest["displayName"],
                           REAL_REGISTRY_APPS.get(manifest["slug"], ()))
    (stage_dir / "Package.appxmanifest").write_text(text, encoding="utf-8")
    stage_assets(flavor, app_folder, stage_dir / "Assets")
    return identity


def msbuild_properties(flavor, rid, version, stage_dir, out_dir):
    _require(rid in {"win-x64", "win-arm64"}, f"Unsupported RID: {rid}")
    return [
        "-p:FoundryMsixStage=" + str(stage_dir) + "\\",
        "-p:WindowsPackageType=MSIX",
        "-p:EnableMsixTooling=true",
        "-p:GenerateAppxPackageOnBuild=true",
        "-p:AppxPackageSigningEnabled=false",
        "-p:AppxBundle=Never",
        "-p:AppxSymbolPackageEnabled=false",
        "-p:UapAppxPackageBuildMode=" + ("StoreUpload" if flavor == "store" else "SideloadOnly"),
        "-p:AppxPackageDir=" + str(out_dir) + "\\",
        "-p:Version=" + version,
        "-p:WindowsAppSDKSelfContained=false",
        # The startup deployment call installs the Main and Singleton packages (push notifications and similar), which
        # no app here uses. The framework package dependency in the manifest is enough. Remove this if an app needs them.
        "-p:WindowsAppSdkDeploymentManagerInitialize=false",
    ]


def built_packages(out_dir):
    """The app's own packages; the packaging tools may also copy framework packages into Dependencies/."""
    return sorted(p for p in out_dir.rglob("*") if p.suffix in {".msix", ".msixupload"}
                  and "Dependencies" not in p.relative_to(out_dir).parts)


def open_package(package):
    """The .msix as a ZipFile, taken out of its .msixupload when needed."""
    data = package.read_bytes()
    if package.suffix == ".msixupload":
        with zipfile.ZipFile(io.BytesIO(data)) as upload:
            _require(upload.testzip() is None, f"{package.name} is damaged")
            inner = [n for n in upload.namelist() if n.endswith(".msix")]
            _require(len(inner) == 1, f"Expected one .msix in {package.name}, found {len(inner)}")
            data = upload.read(inner[0])
    return zipfile.ZipFile(io.BytesIO(data))


def verify_programs(package):
    """Fail when a program's json files are packaged without its exe.

    Native AOT packaging drops the exe of a referenced helper project and keeps its json files. Explorer Doctor's
    menu timer was lost this way (2026-12-23), and install and launch tests still passed.
    """
    with open_package(package) as msix:
        names = {n.lower() for n in msix.namelist()}
    suffix = ".runtimeconfig.json"
    missing = sorted(n for n in names if n.endswith(suffix) and n.removesuffix(suffix) + ".exe" not in names)
    _require(not missing, f"{package.name} lacks the exe for: {missing}")


def verify_runtime_dependency(package):
    """Fail unless the package declares the Windows App Runtime framework and does not also bundle it."""
    with open_package(package) as msix:
        names = {n.lower() for n in msix.namelist()}
        manifest = ET.fromstring(msix.read("AppxManifest.xml"))
    dependencies = [e.get("Name", "") for e in manifest.iter() if e.tag.endswith("}PackageDependency")]
    _require(any(n.startswith("Microsoft.WindowsAppRuntime.") for n in dependencies),
             f"{package.name} does not declare the Windows App Runtime framework: {dependencies}")
    bundled = sorted(names & {"microsoft.ui.xaml.dll", "onnxruntime.dll", "directml.dll"})
    _require(not bundled, f"{package.name} also bundles the Windows App SDK: {bundled}")
