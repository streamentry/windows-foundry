"""Checks an app's localization resources (``Strings/<locale>/Resources.resw`` under any project).

The en-US resource file is the source. Every other locale must:
- use a well-formed BCP-47 folder name,
- define no key that en-US lacks (a stale or misspelt key is never shown),
- keep each string's composite-format placeholders ({0}, {1:N0} ...) identical in index set to en-US.

A locale may leave keys out: MRT Core falls back to en-US for them. ``coverage`` reports how complete each locale
is, so "supported" can be counted only for complete, reviewed locales (AGENTS.md, Language support).
Apps without any ``Strings`` folder are reported as not localized, not as errors, so existing apps keep validating
until they migrate one at a time.
"""
from __future__ import annotations

from pathlib import Path
import re
import xml.etree.ElementTree as ET

SOURCE = "en-US"
LOCALE = re.compile(r"^[a-z]{2,3}(?:-[A-Z][a-z]{3})?(?:-(?:[A-Z]{2}|\d{3}))?$|^qps-ploc[am]?$")
PLACEHOLDER = re.compile(r"(?<!\{)\{(\d+)(?:,[-+]?\d+)?(?::[^{}]*)?\}(?!\})")


def read_resw(path: Path) -> dict[str, str]:
    """Returns name -> value. Duplicate names are an error (the resource compiler would reject them)."""
    try:
        tree = ET.parse(path)
    except ET.ParseError as e:
        raise ValueError(f"{path}: not valid XML ({e})") from e
    values: dict[str, str] = {}
    for node in tree.getroot().iter("data"):
        name = node.get("name") or ""
        if not name:
            raise ValueError(f"{path}: <data> without a name")
        if name in values:
            raise ValueError(f"{path}: duplicate key {name}")
        value = node.find("value")
        values[name] = "" if value is None or value.text is None else value.text
    return values


def placeholders(text: str) -> set[int]:
    return {int(m.group(1)) for m in PLACEHOLDER.finditer(text)}


def locales(app_folder: Path) -> dict[str, dict[str, Path]]:
    """project folder -> {locale: Resources.resw}, for every project of the app that has a Strings folder."""
    found: dict[str, dict[str, Path]] = {}
    for strings in sorted(app_folder.rglob("Strings")):
        if not strings.is_dir() or any(p in ("bin", "obj") for p in strings.parts):
            continue
        project = strings.parent.relative_to(app_folder).as_posix()
        for folder in sorted(p for p in strings.iterdir() if p.is_dir()):
            found.setdefault(project, {})[folder.name] = folder / "Resources.resw"
    return found


def check(app_folder: Path) -> list[str]:
    """Returns problems; an empty list means the app's resources are consistent."""
    problems: list[str] = []
    for project, files in locales(app_folder).items():
        if SOURCE not in files or not files[SOURCE].is_file():
            problems.append(f"{project}: missing Strings/{SOURCE}/Resources.resw (the fallback language)")
            continue
        try:
            source = read_resw(files[SOURCE])
        except ValueError as e:
            problems.append(str(e))
            continue
        for locale, path in files.items():
            if not LOCALE.match(locale):
                problems.append(f"{project}: '{locale}' is not a BCP-47 language folder")
                continue
            if locale == SOURCE:
                continue
            if not path.is_file():
                problems.append(f"{project}: Strings/{locale} has no Resources.resw")
                continue
            try:
                strings = read_resw(path)
            except ValueError as e:
                problems.append(str(e))
                continue
            for key in sorted(set(strings) - set(source)):
                problems.append(f"{project} {locale}: key '{key}' does not exist in {SOURCE}")
            for key in sorted(set(strings) & set(source)):
                want, got = placeholders(source[key]), placeholders(strings[key])
                if want != got:
                    problems.append(f"{project} {locale}: '{key}' placeholders {sorted(got)} differ from {SOURCE} {sorted(want)}")
    return problems


def coverage(app_folder: Path) -> dict[str, float]:
    """locale -> share of en-US keys it translates, across the app's projects (en-US itself is 1.0)."""
    total: dict[str, int] = {}
    done: dict[str, int] = {}
    for files in locales(app_folder).values():
        if SOURCE not in files or not files[SOURCE].is_file():
            continue
        source = read_resw(files[SOURCE])
        for locale, path in files.items():
            if not path.is_file():
                continue
            keys = set(read_resw(path)) & set(source)
            total[locale] = total.get(locale, 0) + len(source)
            done[locale] = done.get(locale, 0) + len(keys)
    return {k: (done[k] / total[k] if total[k] else 1.0) for k in total}
