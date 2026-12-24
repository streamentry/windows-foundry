import importlib.util
import json
import os
from pathlib import Path
import shutil
import struct
import sys
import tempfile
import unittest

source=Path(__file__).resolve().parents[1]/"foundry.py"
spec=importlib.util.spec_from_file_location("foundry",source)
f=importlib.util.module_from_spec(spec)
spec.loader.exec_module(f)

class FoundryTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.root=Path(self.temp.name)
        for name in ("libs","templates"):
            shutil.copytree(f.ROOT/name,self.root/name,ignore=shutil.ignore_patterns("bin","obj",".vs"))
        (self.root/"apps").mkdir()
        shutil.copytree(f.ROOT/"apps"/"reference-counter",self.root/"apps"/"reference-counter",ignore=shutil.ignore_patterns("bin","obj",".vs"))

    def tearDown(self):
        self.temp.cleanup()

    def test_reference_and_generation(self):
        self.assertEqual(["reference-counter"],list(f.validate(self.root)[0]))
        f.new_app(self.root,"another-app",'A "quoted" name & Unicode café')
        self.assertEqual({"reference-counter","another-app"},set(f.validate(self.root)[0]))

    def test_affected_and_root_fanout(self):
        f.new_app(self.root,"second-app","Second App")
        self.assertEqual(["second-app"],f.affected(self.root,["apps/second-app/a.cs"]))
        self.assertEqual(["reference-counter","second-app"],f.affected(self.root,["libs/Foundry.Storage/AppPaths.cs"]))
        self.assertEqual(["reference-counter","second-app"],f.affected(self.root,["Directory.Packages.props"]))
        self.assertEqual([],f.affected(self.root,["docs/QUALITY.md"]))
        self.assertEqual([],f.affected(self.root,["site/src/pages/index.astro"]))

    def test_ideas_only_change_selects_no_apps(self):
        f.new_app(self.root,"second-app","Second App")
        ideas=["ideas/WORKLOG.md","ideas/registry.json","ideas/top-250.csv"]
        self.assertEqual([],f.affected(self.root,ideas))
        self.assertEqual([],f.affected(f.ROOT,ideas))
        self.assertEqual(["second-app"],f.affected(self.root,["ideas/registry.json","apps/second-app/a.cs"]))
        self.assertEqual(["reference-counter","second-app"],f.affected(self.root,["ideas-notes/a.md"]))

    def test_code_and_tooling_changes_keep_their_fanout(self):
        f.new_app(self.root,"second-app","Second App")
        (self.root/"native"/"demo-core").mkdir(parents=True)
        (self.root/"native"/"demo-core"/"Cargo.toml").write_text('[package]\nname = "demo-core"\n',encoding="utf-8")
        p=self.root/"apps"/"second-app"/"app.foundry.json"
        m=json.loads(p.read_text(encoding="utf-8"));m["nativeCrates"]=["demo-core"];p.write_text(json.dumps(m),encoding="utf-8")
        both=["reference-counter","second-app"]
        self.assertEqual(["second-app"],f.affected(self.root,["apps/second-app/a.cs"]))
        self.assertEqual(both,f.affected(self.root,["libs/Foundry.Storage/AppPaths.cs"]))
        self.assertEqual(["second-app"],f.affected(self.root,["native/demo-core/src/lib.rs"]))
        self.assertEqual(both,f.affected(self.root,["tools/foundry.py"]))
        self.assertEqual(both,f.affected(self.root,["tools/tests/test_foundry.py"]))
        self.assertEqual(both,f.affected(self.root,[".github/workflows/ci-affected.yml"]))

    def test_agent_guides_listed_and_linked(self):
        (self.root/"docs"/"agents").mkdir(parents=True)
        (self.root/"docs"/"agents"/"a.md").write_text("[core](../../AGENTS.md)\n",encoding="utf-8")
        (self.root/"AGENTS.md").write_text("| [a.md](docs/agents/a.md) | x |\n",encoding="utf-8")
        f.agent_guides_ok(self.root)
        (self.root/"docs"/"agents"/"b.md").write_text("x\n",encoding="utf-8")
        with self.assertRaisesRegex(ValueError,"not listed"):
            f.agent_guides_ok(self.root)
        (self.root/"AGENTS.md").write_text("[a.md](docs/agents/a.md) [b.md](docs/agents/b.md) [gone](docs/missing.md)\n",encoding="utf-8")
        with self.assertRaisesRegex(ValueError,"Broken link"):
            f.agent_guides_ok(self.root)

    def test_evidence_rules(self):
        app=self.root/"apps"/"reference-counter"
        good={"schemaVersion":1,"site":{"listed":False,"reason":"Internal canary."},"results":[{"id":"speed","result":"Counted 1,000 words in 3 ms.","caveat":"One synthetic text on one PC.","date":"2026-12-19","source":"PRODUCT.md","public":True}]}
        def write(e):
            (app/"evidence.json").write_text(json.dumps(e),encoding="utf-8")
        write(good)
        f.validate(self.root)
        cases=[
            ({**good,"site":{"listed":True}},"cannot be listed"),
            ({**good,"site":{"listed":False}},"needs site.reason"),
            ({**good,"results":[{**good["results"][0],"source":"MISSING.md"}]},"source must be a file"),
            ({**good,"results":[{**good["results"][0],"date":"19/12/2026"}]},"YYYY-MM-DD"),
            ({**good,"results":[{**good["results"][0],"caveat":""}]},"caveat"),
            ({**good,"results":[good["results"][0],good["results"][0]]},"duplicate"),
        ]
        for evidence,message in cases:
            write(evidence)
            with self.assertRaisesRegex(ValueError,message):
                f.validate(self.root)

    def test_shard_1000(self):
        slugs=[f"app-{i}" for i in range(1000)]
        result=f.shards(slugs)["include"]
        self.assertLessEqual(len(result),200)
        self.assertEqual(slugs,[slug for shard in result for slug in shard["apps"]])
        self.assertEqual([],f.shards([])["include"])

    def test_cross_app_reference_fails(self):
        f.new_app(self.root,"second-app","Second")
        p=self.root/"apps/second-app/src/SecondApp.Core/SecondApp.Core.csproj"
        p.write_text('<Project><ItemGroup><ProjectReference Include="../../../reference-counter/src/ReferenceCounter.Core/ReferenceCounter.Core.csproj" /></ItemGroup></Project>')
        with self.assertRaises(ValueError):
            f.validate(self.root)

    def test_missing_reference_fails(self):
        p=self.root/"apps/reference-counter/src/ReferenceCounter.Core/ReferenceCounter.Core.csproj"
        p.write_text('<Project><ItemGroup><ProjectReference Include="missing.csproj" /></ItemGroup></Project>')
        with self.assertRaises(ValueError):
            f.validate(self.root)

    def test_invalid_slug(self):
        for slug in ("../escape","CON","con","-bad","bad--name"):
            with self.assertRaises(ValueError):
                f.new_app(self.root,slug,"Name")

    def test_duplicate_identity(self):
        f.new_app(self.root,"second-app","Second")
        p=self.root/"apps/second-app/app.foundry.json"
        m=json.loads(p.read_text());m["appId"]="WindowsFoundry.ReferenceCounter";p.write_text(json.dumps(m))
        with self.assertRaises(ValueError):
            f.validate(self.root)

    def test_design_doc_required(self):
        p=self.root/"apps/reference-counter/DESIGN.md"
        text=p.read_text(encoding="utf-8")
        p.write_text(text.replace("## Signature element","## Other"),encoding="utf-8")
        with self.assertRaisesRegex(ValueError,"Signature element"):
            f.validate(self.root)
        p.unlink()
        with self.assertRaisesRegex(ValueError,"Missing DESIGN.md"):
            f.validate(self.root)

    def test_unfinished_design_blocks_beta(self):
        f.new_app(self.root,"second-app","Second")
        p=self.root/"apps/second-app/app.foundry.json"
        m=json.loads(p.read_text(encoding="utf-8"));m["status"]="beta"
        p.write_text(json.dumps(m),encoding="utf-8")
        with self.assertRaisesRegex(ValueError,"Unfinished DESIGN.md"):
            f.validate(self.root)

    def test_no_root_solution(self):
        (self.root/"AllApps.sln").touch()
        with self.assertRaises(ValueError):
            f.validate(self.root)

    def test_publish_requires_app_resources(self):
        out=self.root/"out";out.mkdir()
        with self.assertRaisesRegex(ValueError,"missing executable"):
            f.published_exe(out,"Sample.App")
        (out/"Sample.App.exe").touch();(out/"Other.pri").touch()
        with self.assertRaisesRegex(ValueError,"missing UI resources"):
            f.published_exe(out,"Sample.App")
        (out/"Sample.App.pri").touch()
        self.assertEqual(out/"Sample.App.exe",f.published_exe(out,"Sample.App"))

    @unittest.skipUnless(sys.platform=="win32","Windows only")
    def test_launch_check_rejects_app_that_exits(self):
        exe=Path(os.environ["SystemRoot"])/"System32"/"whoami.exe"
        with self.assertRaisesRegex(ValueError,"exited at launch"):
            f.launch_check(exe)

    def test_app_icons_are_wired(self):
        repo=Path(__file__).resolve().parents[2]
        sizes={"StoreLogo":(50,50),"Square44x44Logo":(44,44),"Square150x150Logo":(150,150),"Wide310x150Logo":(310,150)}
        icons=sorted(repo.glob("apps/*/assets/icon.ico"))
        self.assertTrue(icons)
        for icon in icons:
            app=icon.parents[1]
            with self.subTest(app=app.name):
                raw=icon.read_bytes()
                frames={raw[6+16*i] or 256 for i in range(struct.unpack("<H",raw[4:6])[0])}
                self.assertLessEqual({16,24,32,48,256},frames)
                source=next(app.glob("src/*.App/App.xaml.cs")).read_text(encoding="utf-8")
                self.assertIn("Foundry.AppIcon.Apply(window)",source)
                for name,size in sizes.items():
                    png=(app/"store"/"assets"/(name+".png")).read_bytes()
                    self.assertEqual(size,struct.unpack(">II",png[16:24]),name)

if __name__=="__main__":
    unittest.main()
