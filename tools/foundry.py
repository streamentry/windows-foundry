"""Cross-platform, dependency-free foundry control plane."""
import argparse
import json
import math
import os
from pathlib import Path
import re
import platform
import shutil
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
SLUG = re.compile(r"[a-z][a-z0-9]*(?:-[a-z0-9]+)*")
VERSION = re.compile(r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)")
ID = re.compile(r"WindowsFoundry\.[A-Za-z][A-Za-z0-9]*")
KEYS = {"schemaVersion","slug","displayName","appId","wingetId","solution","entryProject","testProjects","architectures","packaging","nativeCrates","status"}
DESIGN_SECTIONS = {"Concept","Signature element","Color","Layout and type","States and motion","Voice","Logo and art","Avoid","Design acceptance"}
IGNORED = {"bin","obj",".vs",".idea","target","__pycache__"}
ROOT_POLICY = {"README.md","AGENTS.md","LICENSE",".gitignore",".gitattributes",".editorconfig"}
RIDS = {"win-x64","win-arm64"}
WINDOWS_RESERVED = {"con","prn","aux","nul", *("com"+str(i) for i in range(1,10)), *("lpt"+str(i) for i in range(1,10))}

def require(condition, message):
    if not condition:
        raise ValueError(message)

def slug_ok(slug):
    return isinstance(slug,str) and len(slug)<=64 and SLUG.fullmatch(slug) and slug not in WINDOWS_RESERVED

def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"))

def inside(root, path):
    require(not path.is_symlink(), f"Symlink not allowed: {path}")
    resolved = path.resolve()
    require(resolved.is_relative_to(root.resolve()), f"Path escapes boundary: {path}")
    return resolved

def relative_file(base, value, suffix):
    require(isinstance(value,str) and "\\" not in value and ":" not in value, f"Invalid path: {value}")
    p = Path(value)
    require(not p.is_absolute() and ".." not in p.parts and p.suffix==suffix, f"Invalid path: {value}")
    result = inside(base, base/p)
    require(result.is_file(), f"Missing file: {result}")
    return result

def unique_list(value, allowed=None, nonempty=False):
    require(isinstance(value,list) and all(isinstance(x,str) for x in value), "Expected string array")
    require(len(set(value))==len(value) and (not nonempty or value), "Duplicate or empty array")
    require(allowed is None or set(value)<=allowed, f"Unsupported values: {value}")

def design_ok(path,status):
    require(path.is_file(), f"Missing DESIGN.md: {path.parent}")
    text=path.read_text(encoding="utf-8")
    missing=DESIGN_SECTIONS-{line[3:].strip() for line in text.splitlines() if line.startswith("## ")}
    require(not missing, f"DESIGN.md missing sections {sorted(missing)}: {path.parent}")
    require(status not in {"beta","ready"} or "TBD(design)" not in text, f"Unfinished DESIGN.md: {path.parent}")

DATE=re.compile(r"20\d\d-[01]\d-[0-3]\d")

def evidence_ok(folder,status):
    """apps/<slug>/evidence.json: machine-readable site listing and measured results.
    The site and trackers read it, so a claim exists in one place with its caveat and source."""
    e=read_json(folder/"evidence.json")
    require(set(e)=={"schemaVersion","site","results"} and e["schemaVersion"]==1, f"Invalid evidence.json: {folder}")
    site=e["site"]
    require(isinstance(site,dict) and isinstance(site.get("listed"),bool), f"evidence.json site.listed must be true or false: {folder}")
    if site["listed"]:
        require(set(site)=={"listed"}, f"A listed app has no site reason: {folder}")
        require(status not in {"internal","retired"}, f"An {status} app cannot be listed on the site: {folder}")
    else:
        require(set(site)=={"listed","reason"} and isinstance(site["reason"],str) and site["reason"].strip(), f"An unlisted app needs site.reason: {folder}")
    require(isinstance(e["results"],list), f"evidence.json results must be a list: {folder}")
    ids=set()
    for r in e["results"]:
        require(isinstance(r,dict) and set(r)=={"id","result","caveat","date","source","public"}, f"Invalid result in {folder}/evidence.json")
        require(slug_ok(r["id"]) and r["id"] not in ids, f"Invalid or duplicate result id {r['id']!r}: {folder}")
        ids.add(r["id"])
        for key in ("result","caveat"):
            require(isinstance(r[key],str) and 10<=len(r[key].strip())<=400, f"Result {r['id']} needs a {key} of 10-400 characters: {folder}")
        require(isinstance(r["date"],str) and DATE.fullmatch(r["date"]), f"Result {r['id']} date must be YYYY-MM-DD: {folder}")
        require(isinstance(r["public"],bool), f"Result {r['id']} public must be true or false: {folder}")
        source=r["source"].split("#",1)[0] if isinstance(r["source"],str) else ""
        require(source and not source.startswith(("/","..")) and (folder/source).is_file(), f"Result {r['id']} source must be a file in the app folder: {folder}")

def manifests(root=ROOT):
    result = {}
    identities = set()
    for folder in sorted((root/"apps").iterdir()):
        if not folder.is_dir():
            continue
        require(not folder.is_symlink() and slug_ok(folder.name), f"Invalid app folder: {folder}")
        m = read_json(folder/"app.foundry.json")
        require(set(m)==KEYS and type(m["schemaVersion"]) is int and m["schemaVersion"]==1 and m["slug"]==folder.name, f"Invalid manifest: {folder}")
        require(isinstance(m["displayName"],str) and m["displayName"].strip(), "Missing display name")
        require(m["status"] in {"internal","prototype","beta","ready","retired"}, "Invalid status")
        for key in ("appId","wingetId"):
            require(isinstance(m[key],str) and ID.fullmatch(m[key]), f"Invalid {key}")
            identity = (key,m[key].casefold())
            require(identity not in identities, f"Duplicate {key}: {m[key]}")
            identities.add(identity)
        unique_list(m["architectures"],RIDS,True)
        unique_list(m["packaging"],{"velopack","msix"})
        unique_list(m["testProjects"],nonempty=True)
        unique_list(m["nativeCrates"])
        for crate in m["nativeCrates"]:
            require(slug_ok(crate) and (root/"native"/crate/"Cargo.toml").is_file(), f"Invalid native crate: {crate}")
        relative_file(folder,m["solution"],".slnx")
        relative_file(folder,m["entryProject"],".csproj")
        for test in m["testProjects"]:
            relative_file(folder,test,".csproj")
        require((folder/"PRODUCT.md").is_file(), f"Missing PRODUCT.md: {folder}")
        evidence_ok(folder,m["status"])
        design_ok(folder/"DESIGN.md",m["status"])
        result[folder.name]=m
    return result

def project_paths(root):
    for top in ("apps","libs"):
        for directory, dirs, files in os.walk(root/top):
            dirs[:] = sorted(d for d in dirs if d not in IGNORED and not d.startswith("."))
            for f in sorted(files):
                p=Path(directory)/f
                if f.endswith(".csproj"):
                    yield inside(root,p)
                elif f in {"Directory.Build.props","Directory.Build.targets","Directory.Packages.props"}:
                    raise ValueError(f"Nested root policy not allowed: {p}")

def scope(root,path):
    parts=path.relative_to(root).parts
    require(len(parts)>=3 and parts[0] in {"apps","libs"}, f"Project outside app/library: {path}")
    return parts[0],parts[1]

def graph(root=ROOT):
    root=root.resolve()
    projects=set(project_paths(root))
    edges={}
    names=set()
    for p in sorted(projects):
        require(p.stem.casefold() not in names, f"Duplicate project name: {p.stem}")
        names.add(p.stem.casefold())
        document=ET.parse(p)
        refs=set()
        for node in document.iter():
            tag=node.tag.split("}")[-1]
            if tag=="PackageReference":
                require(not {"Version","VersionOverride"} & set(node.attrib) and all(c.tag.split("}")[-1] not in {"Version","VersionOverride"} for c in node),f"Package version outside root: {p}")
            if tag in {"Import","Choose"}:
                raise ValueError(f"Unsupported dynamic graph construct: {p}")
            if tag!="ProjectReference":
                continue
            value=node.get("Include","")
            require(value and not any(x in value for x in ("$","@","%","*","?",";",":")) and "Update" not in node.attrib and "Remove" not in node.attrib, f"Nonliteral reference: {p}")
            target=inside(root,p.parent/value.replace("\\","/"))
            require(target in projects, f"Missing project reference: {p} -> {target}")
            a,b=scope(root,p),scope(root,target)
            require(b[0]=="libs" or a==b, f"Cross-app dependency: {p} -> {target}")
            refs.add(target)
        edges[p]=refs
    return edges

def closure(edges, seeds):
    seen=set()
    active=set()
    def visit(p):
        require(p not in active, f"Project reference cycle at {p}")
        if p in seen:
            return
        active.add(p)
        for q in edges[p]:
            visit(q)
        active.remove(p)
        seen.add(p)
    for seed in seeds:
        visit(seed)
    return seen

def _l10n():
    import importlib.util
    spec=importlib.util.spec_from_file_location("foundry_l10n",Path(__file__).with_name("foundry_l10n.py"))
    module=importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
    return module

def agent_guides_ok(root):
    """AGENTS.md is the always-loaded core; docs/agents/*.md are loaded on demand.
    Every guide must be listed in AGENTS.md, and every relative link in the contract must resolve."""
    core=root/"AGENTS.md"
    if not core.is_file():
        return
    text=core.read_text(encoding="utf-8")
    guides=sorted((root/"docs"/"agents").glob("*.md"))
    for g in guides:
        require(f"(docs/agents/{g.name})" in text, f"Agent guide not listed in AGENTS.md: {g.name}")
    for doc in (core,*guides):
        for target in re.findall(r"\]\(([^)#:]+)(?:#[^)]*)?\)", doc.read_text(encoding="utf-8")):
            require((doc.parent/target).exists(), f"Broken link in {doc.relative_to(root)}: {target}")

TELEMETRY_LIB="libs/Foundry.Telemetry/Foundry.Telemetry.csproj"
PRIVACY_URL="https://runlumi.app/windows/privacy/"
ANALYTICS_SDKS=("microsoft.appcenter","microsoft.applicationinsights","segment","mixpanel","amplitude","googleanalytics","firebase","posthog","countly","aptabase","sentry")

def telemetry_ok(root,slug,m,edges):
    """Every app ships first-party usage statistics wired the same way (AGENTS.md, docs/agents/telemetry.md):
    the library, Start/Stop in App.xaml.cs with the manifest's app id, a labelled Settings switch bound to it, and a
    privacy link. A missing piece fails validation, so a new or edited app cannot drop it silently."""
    base=root/"apps"/slug
    entry=relative_file(base,m["entryProject"],".csproj")
    require((root/TELEMETRY_LIB).resolve() in edges[entry], f"{slug}: entry project must reference {TELEMETRY_LIB}")
    folder=entry.parent
    def text(pattern):
        return "\n".join(x.read_text(encoding="utf-8-sig") for x in sorted(folder.rglob(pattern)) if not IGNORED & set(x.relative_to(folder).parts))
    app_cs=folder/"App.xaml.cs"
    code=app_cs.read_text(encoding="utf-8-sig") if app_cs.is_file() else ""
    start=f'Foundry.UsageStatistics.Start("{m["appId"].lower()}", "{slug}");'
    require(start in code, f"{slug}: App.xaml.cs must call {start}")
    require("Foundry.UsageStatistics.Stop()" in code, f"{slug}: App.xaml.cs must call Foundry.UsageStatistics.Stop() when the window closes")
    xaml=text("*.xaml")
    toggle=re.search(r"<ToggleSwitch\b[^>]*\bx:Name=\"ShareUsageToggle\"[^>]*>",xaml)
    require(toggle, f"{slug}: needs a ToggleSwitch x:Name=\"ShareUsageToggle\" in its Settings flyout")
    labelled='Header="Share anonymous usage statistics"' in toggle.group(0) or ('x:Uid="ShareUsageToggle"' in toggle.group(0) and "ShareUsageToggle.Header" in text("Resources.resw"))
    require(labelled, f"{slug}: the ShareUsageToggle switch needs the header \"Share anonymous usage statistics\"")
    require(PRIVACY_URL in xaml, f"{slug}: the Settings flyout must link the privacy policy {PRIVACY_URL}")
    require("UsageStatistics.Bind(ShareUsageToggle)" in text("*.cs"), f"{slug}: bind the switch with Foundry.UsageStatistics.Bind(ShareUsageToggle)")

def telemetry_policy_ok(root):
    """The MSIX manifest declares the network capability the statistics need, and no third-party analytics SDK is used."""
    manifest=root/"templates"/"msix"/"Package.appxmanifest.tpl"
    if manifest.is_file():
        require('<Capability Name="internetClient" />' in manifest.read_text(encoding="utf-8"), "MSIX template must declare the internetClient capability (usage statistics)")
    packages=root/"Directory.Packages.props"
    if packages.is_file():
        for node in ET.parse(packages).iter():
            name=node.get("Include","").lower()
            require(not name.startswith(ANALYTICS_SDKS), f"Third-party analytics SDK not allowed: {node.get('Include')}")

def validate(root=ROOT):
    root=root.resolve()
    require(not list(root.glob("*.sln")) and not list(root.glob("*.slnx")), "No root solution")
    agent_guides_ok(root)
    apps=manifests(root)
    edges=graph(root)
    closure(edges,edges)
    owners={}
    for slug,m in apps.items():
        base=root/"apps"/slug
        own={p for p in edges if scope(root,p)==("apps",slug)}
        seeds={relative_file(base,m["entryProject"],".csproj"),*(relative_file(base,t,".csproj") for t in m["testProjects"])}
        deps=closure(edges,seeds)
        require(own<=deps, f"Unlisted project in {slug}")
        solution=relative_file(base,m["solution"],".slnx")
        listed=set()
        for node in ET.parse(solution).iter("Project"):
            value=node.get("Path","")
            require(value and not any(x in value for x in ("$","*","?",":")), f"Invalid solution project: {solution}")
            listed.add(inside(root,solution.parent/value.replace("\\","/")))
        require(listed==deps, f"Solution must contain exactly the app dependency closure: {solution}")
        owners[slug]={scope(root,p) for p in deps if scope(root,p)[0]=="libs"}
        problems=_l10n().check(base)
        require(not problems, f"Localization resources in {slug}: "+"; ".join(problems))
        telemetry_ok(root,slug,m,edges)
    telemetry_policy_ok(root)
    return apps,owners

def affected(root, paths):
    apps, owners=validate(root)
    selected=set()
    for raw in paths:
        p=Path(raw.replace("\\","/"))
        parts=p.parts
        if not parts:
            continue
        if parts[0]=="apps" and len(parts)>=2:
            if parts[1] in apps:
                selected.add(parts[1])
        elif parts[0]=="libs" and len(parts)>=2:
            selected.update(slug for slug,deps in owners.items() if ("libs",parts[1]) in deps)
        elif parts[0]=="native":
            selected.update(slug for slug,m in apps.items() if m["nativeCrates"])
        elif parts[0] in {"docs","site","ideas"} or str(p) in ROOT_POLICY:
            continue
        else:
            selected.update(apps)
    return sorted(selected)

def shards(slugs,max_shards=200):
    require(1<=max_shards<=200,"Shard limit must be 1..200")
    size=max(1,math.ceil(len(slugs)/max_shards))
    return {"include":[{"id":i//size+1,"apps":slugs[i:i+size]} for i in range(0,len(slugs),size)]}

def run(*args, cwd=ROOT):
    print("+",subprocess.list2cmdline([str(x) for x in args]),flush=True)
    subprocess.run([str(x) for x in args],cwd=cwd,check=True)

def new_app(root,slug,name):
    require(slug_ok(slug),"Invalid slug")
    require(isinstance(name,str) and name.strip() and len(name)<=100 and not any(ord(c)<32 for c in name),"Invalid display name")
    pascal="".join(x.capitalize() for x in slug.split("-"))
    require(ID.fullmatch("WindowsFoundry."+pascal),"Invalid namespace")
    dest=root/"apps"/slug
    require(not dest.exists(),"App already exists")
    for m in manifests(root).values():
        require(m["appId"].casefold()!=("WindowsFoundry."+pascal).casefold(),"App ID collision")
    template=root/"templates"/"foundry-window-app"
    import html
    values={"__SLUG__":slug,"__NAME_JSON__":json.dumps(name,ensure_ascii=False),"__NAME_CSHARP__":json.dumps(name,ensure_ascii=False),"__NAME_XML__":html.escape(name,quote=True),"__PASCAL__":pascal,"__TELEMETRY_APP__":("WindowsFoundry."+pascal).lower()}
    try:
        dest.mkdir()
        for source in sorted(template.rglob("*.tpl")):
            path=source.relative_to(template).as_posix().removesuffix(".tpl").replace("__PASCAL__",pascal)
            out=dest/path
            out.parent.mkdir(parents=True,exist_ok=True)
            text=source.read_text(encoding="utf-8")
            for key,value in values.items():
                text=text.replace(key,value)
            out.write_text(text,encoding="utf-8")
        validate(root)
    except Exception:
        shutil.rmtree(dest)
        raise
    return dest

def check(root,slug):
    apps,_=validate(root)
    m=apps[slug]
    folder=root/"apps"/slug
    run("dotnet","build",folder/m["entryProject"],"-c","Release","-p:Platform=x64",cwd=root)
    for test in m["testProjects"]:
        run("dotnet","test",folder/test,"-c","Release","--logger","trx",cwd=root)

def host_rid():
    return "win-arm64" if platform.machine().lower()=="arm64" else "win-x64"

def published_exe(out,name):
    exe=out/(name+".exe")
    require(exe.is_file(),"Publish output missing executable")
    require((out/(name+".pri")).is_file(),f"Publish output missing UI resources: {name}.pri")
    return exe

def has_app_window(pid):
    """True when the process shows a WinUI window; error dialogs do not count."""
    import ctypes
    from ctypes import wintypes
    user32=ctypes.windll.user32
    found=[]
    @ctypes.WINFUNCTYPE(wintypes.BOOL,wintypes.HWND,wintypes.LPARAM)
    def visit(hwnd,_):
        owner=wintypes.DWORD()
        user32.GetWindowThreadProcessId(wintypes.HWND(hwnd),ctypes.byref(owner))
        if owner.value==pid and user32.IsWindowVisible(wintypes.HWND(hwnd)):
            name=ctypes.create_unicode_buffer(256)
            user32.GetClassNameW(wintypes.HWND(hwnd),name,256)
            found.append(name.value=="WinUIDesktopWin32WindowClass")
        return True
    user32.EnumWindows(visit,0)
    return any(found)

def launch_check(exe,timeout=30,settle=2):
    """Start the app, require its window and that it stays running, then stop it."""
    process=subprocess.Popen([str(exe)],cwd=exe.parent)
    try:
        deadline=time.monotonic()+timeout
        while not has_app_window(process.pid):
            require(process.poll() is None,f"App exited at launch with code {process.returncode}: {exe}")
            require(time.monotonic()<deadline,f"App showed no window within {timeout} s: {exe}")
            time.sleep(0.25)
        time.sleep(settle)
        require(process.poll() is None,f"App exited after launch with code {process.returncode}: {exe}")
    finally:
        if process.poll() is None:
            process.kill()
        process.wait()
    print(f"Launch check passed: {exe.name}")

def publish(root,slug,rid,version):
    apps,_=validate(root)
    m=apps[slug]
    require(rid in m["architectures"] and VERSION.fullmatch(version),"Invalid architecture or version")
    require(m["status"]!="retired","Retired app cannot publish")
    require(not m["nativeCrates"],"Native DLL integration not qualified yet")
    out=root/"artifacts"/slug/version/rid
    require(not out.exists(),f"Refusing to overwrite: {out}")
    run("dotnet","publish",root/"apps"/slug/m["entryProject"],"-c","Release","-r",rid,"-p:Platform="+rid.removeprefix("win-"),"-p:FoundryNativePublish=true","-p:PublishAot=true","-p:Version="+version,"--self-contained","true","-o",out,cwd=root)
    exe=published_exe(out,Path(m["entryProject"]).stem)
    if sys.platform=="win32" and rid==host_rid():
        launch_check(exe)
    else:
        print(f"NOT launch-checked: {rid} cannot run on this host")

def msix(root,slug,rid,version,flavor,aot=True):
    import foundry_msix
    apps,_=validate(root)
    m=apps[slug]
    require(rid in m["architectures"] and VERSION.fullmatch(version),"Invalid architecture or version")
    require(aot or flavor=="test","Store MSIX packages must be Native AOT")
    require(not m["nativeCrates"],"Native DLL integration not qualified yet")
    require(flavor=="test" or "msix" in m["packaging"],"Store MSIX requires 'msix' in the app manifest packaging list")
    base=root/"artifacts"/slug/version/("msix-"+flavor+("" if aot else "-jit"))/rid
    require(not base.exists(),f"Refusing to overwrite: {base}")
    stage_dir,out=base/"stage",base/"package"
    identity=foundry_msix.stage(root,m,flavor,version,stage_dir)
    mode=["-p:FoundryNativePublish=true","-p:PublishAot=true"] if aot else ["-p:PublishAot=false"]
    run("dotnet","publish",root/"apps"/slug/m["entryProject"],"-c","Release","-r",rid,"-p:Platform="+rid.removeprefix("win-"),*mode,"--self-contained","true",*foundry_msix.msbuild_properties(flavor,rid,version,stage_dir.resolve(),out.resolve()),cwd=root)
    packages=foundry_msix.built_packages(out)
    require(packages,"Packaging produced no .msix or .msixupload")
    for package in packages:
        foundry_msix.verify_runtime_dependency(package)
        foundry_msix.verify_programs(package)
    print(json.dumps({"identity":identity["identityName"],"packages":[str(p.relative_to(root)) for p in packages]},separators=(",",":")))
    return packages

def main():
    parser=argparse.ArgumentParser()
    sub=parser.add_subparsers(dest="command",required=True)
    sub.add_parser("validate")
    n=sub.add_parser("new"); n.add_argument("slug"); n.add_argument("--name",required=True)
    a=sub.add_parser("affected"); a.add_argument("--base"); a.add_argument("--head",default="HEAD"); a.add_argument("--all",action="store_true"); a.add_argument("--matrix",action="store_true")
    c=sub.add_parser("check"); c.add_argument("slugs",nargs="+")
    p=sub.add_parser("publish"); p.add_argument("slug"); p.add_argument("--rid",required=True); p.add_argument("--version",required=True)
    x=sub.add_parser("msix"); x.add_argument("slug"); x.add_argument("--rid",required=True); x.add_argument("--version",required=True); x.add_argument("--flavor",choices=["test","store"],required=True); x.add_argument("--jit",action="store_true",help="test flavor only: skip Native AOT where the MSVC linker is unavailable")
    r=sub.add_parser("release-plan"); r.add_argument("--tag",required=True)
    args=parser.parse_args()
    if args.command=="validate":
        apps,_=validate(); print(f"Validated {len(apps)} apps")
    elif args.command=="new":
        print(new_app(ROOT,args.slug,args.name))
    elif args.command=="affected":
        if args.all:
            selected=sorted(validate()[0])
        else:
            require(args.base and not args.base.startswith("-") and not args.head.startswith("-"),"Safe --base and --head required")
            raw=subprocess.check_output(["git","diff","--name-only","--no-renames","-z",args.base,args.head,"--"],cwd=ROOT)
            selected=affected(ROOT,raw.decode("utf-8").split("\0"))
        print(json.dumps(shards(selected,read_json(ROOT/"foundry.config.json")["maxShards"]) if args.matrix else selected,separators=(",",":")))
    elif args.command=="check":
        for slug in args.slugs:
            check(ROOT,slug)
    elif args.command=="publish":
        publish(ROOT,args.slug,args.rid,args.version)
    elif args.command=="msix":
        msix(ROOT,args.slug,args.rid,args.version,args.flavor,aot=not args.jit)
    else:
        match=re.fullmatch(r"([a-z][a-z0-9-]*)/v("+VERSION.pattern+r")",args.tag)
        require(match,"Expected <slug>/vX.Y.Z")
        slug,version=match.groups()
        m=validate()[0][slug]
        require(m["status"]!="retired","Retired app")
        print(json.dumps({"slug":slug,"version":version,"rids":m["architectures"]},separators=(",",":")))

if __name__=="__main__":
    try:
        main()
    except (ValueError,KeyError,OSError,ET.ParseError,subprocess.CalledProcessError) as exc:
        print(f"foundry: {exc}",file=sys.stderr)
        sys.exit(1)
