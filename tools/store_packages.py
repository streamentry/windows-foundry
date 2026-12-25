"""Download and check the Store packages of one app before uploading them to Partner Center.

    python tools/store_packages.py <slug> --test-run <run id> --store-run <run id> --out <folder outside the repo>

Both runs are `msix-package.yml` runs of the same commit: the test flavor proves install, launch, update, uninstall and
the Windows App Certification Kit on x64, and install, launch, update and uninstall on ARM64; the store flavor produces
the files to upload. Every check fails closed.
Writes <slug>-x64.msixupload and <slug>-arm64.msixupload. Needs the GitHub CLI, signed in.
"""
import argparse
import json
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

import foundry_msix

ROOT = Path(__file__).resolve().parents[1]
REPOSITORY = "streamentry/windows-foundry"
UPLOAD_LIMIT = 10 * 2**20  # the largest file the browser upload tools accept; Partner Center itself accepts far more


def require(condition, message):
    if not condition:
        raise SystemExit("NOT READY: " + message)


def gh(*args):
    done = subprocess.run(["gh", *args, "-R", REPOSITORY], capture_output=True, text=True, encoding="utf-8")
    require(done.returncode == 0, f"gh {args[0]} {args[1]}: {done.stderr.strip()}")
    return done.stdout


def check_log(log):
    """Problems in a test run's log; empty when every smoke step and the certification kit passed."""
    problems = re.findall(r"FAIL  .*", log)
    if "WACK overall result: PASS" not in log:
        problems.append("no WACK overall PASS")
    # One smoke test runs for x64 and one for ARM64 (job smoke-arm64); both must reach uninstall.
    if len(re.findall(r"PASS  uninstall", log)) < 2:
        problems.append("the smoke test did not reach uninstall on both x64 and ARM64")
    return problems


def check_package(package, identity, arch):
    """Raises ValueError unless this is the app's own Store package for arch; returns its capabilities."""
    foundry_msix.verify_runtime_dependency(package)
    foundry_msix.verify_programs(package)
    with foundry_msix.open_package(package) as msix:
        damaged = msix.testzip()
        manifest = msix.read("AppxManifest.xml").decode("utf-8-sig")
    tag = re.search(r"<Identity [^>]+>", manifest)[0]
    for value in (identity["identityName"], identity["publisher"], arch):
        if f'"{value}"' not in tag:
            raise ValueError(f"{package.name}: identity lacks {value}: {tag}")
    if damaged:
        raise ValueError(f"{package.name}: damaged file {damaged}")
    if package.stat().st_size >= UPLOAD_LIMIT:
        raise ValueError(f"{package.name}: {package.stat().st_size} bytes is too large for the browser upload tools")
    return re.findall(r'Capability Name="(\w+)"', manifest)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("slug")
    parser.add_argument("--test-run", required=True)
    parser.add_argument("--store-run", required=True)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    store = ROOT / "apps" / args.slug / "store"
    identity = json.loads((store / "identity.json").read_text(encoding="utf-8"))
    reasons = json.loads((store / "listing.json").read_text(encoding="utf-8")).get("restrictedCapabilities", {})
    commits = set()
    for run in (args.test_run, args.store_run):
        state = json.loads(gh("run", "view", run, "--json", "status,conclusion,headSha"))
        require(state["conclusion"] == "success", f"run {run} is {state['status']} {state['conclusion']}")
        commits.add(state["headSha"])
    require(len(commits) == 1, f"the runs are from different commits: {sorted(commits)}")
    problems = check_log(gh("run", "view", args.test_run, "--log"))
    require(not problems, "; ".join(problems))
    args.out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        gh("run", "download", args.store_run, "-D", folder)
        for arch in ("x64", "arm64"):
            found = [p for p in Path(folder).rglob(f"*_{arch}.msixupload")]
            require(len(found) == 1, f"expected one {arch} package, found {len(found)}")
            try:
                capabilities = check_package(found[0], identity, arch)
            except ValueError as error:
                require(False, str(error))
            unexplained = [c for c in capabilities if c != "internetClient" and not reasons.get(c)]
            require(not unexplained, f"listing.json restrictedCapabilities gives no reason for {unexplained}")
            target = args.out / f"{args.slug}-{arch}.msixupload"
            shutil.copy(found[0], target)
            print(f"READY {target} ({target.stat().st_size / 2**20:.2f} MB, {', '.join(capabilities)})")


if __name__ == "__main__":
    main()
