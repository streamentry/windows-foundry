"""Validate the first-20 catalog against actual app manifests without loading MSBuild."""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def inspect(root=ROOT):
    catalog = json.loads((root / "docs/products/first-20.json").read_text(encoding="utf-8"))
    ideas = catalog["ideas"]
    by_id = {i["id"]: i for i in ideas}
    if len(ideas) != 20 or set(by_id) != set(range(1, 21)):
        raise ValueError("First-20 catalog must retain exactly IDs 1..20")
    tracks = {9: 1, 13: 4}
    primary = [i for i in ideas if i["id"] not in tracks]
    if len({i["slug"] for i in primary}) != len(primary):
        raise ValueError("Duplicate independent product slug")
    holds = set(catalog.get("commercialHoldIds", []))
    for idea_id, parent in tracks.items():
        if by_id[idea_id]["slug"] != by_id[parent]["slug"] or by_id[idea_id]["status"] != f"merged-into-{parent}":
            raise ValueError(f"Feature track {idea_id} must retain parent {parent}")
    rows = []
    for idea in primary:
        slug = idea["slug"]
        directory = root / "apps" / slug
        manifest_path = directory / "app.foundry.json"
        if not manifest_path.is_file():
            raise ValueError(f"Missing independent product manifest: {slug}")
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        if manifest["slug"] != slug or manifest["status"] != idea["status"]:
            raise ValueError(f"Catalog/manifest mismatch: {slug}")
        for key in ("solution", "entryProject"):
            path = directory / manifest[key]
            if not path.is_file() or not path.resolve().is_relative_to(directory.resolve()):
                raise ValueError(f"Missing or escaping {key}: {slug}")
        if not (directory / "PRODUCT.md").is_file() or not manifest["testProjects"]:
            raise ValueError(f"Missing product brief or tests: {slug}")
        if idea["id"] in holds and manifest["status"] == "ready":
            raise ValueError(f"Held product cannot be ready: {slug}")
        rows.append({"id": idea["id"], "slug": slug, "source_status": manifest["status"], "commercial_hold": idea["id"] in holds})
    return {"original_ideas": len(ideas), "distinct_products": len(primary), "feature_tracks": tracks, "products": sorted(rows, key=lambda x: x["id"])}

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.parse_args()
    try:
        print(json.dumps(inspect(), indent=2))
    except (ValueError, KeyError, OSError, TypeError) as exc:
        parser.exit(1, f"portfolio: {exc}\n")
