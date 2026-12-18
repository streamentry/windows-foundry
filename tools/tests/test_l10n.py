import importlib.util
from pathlib import Path
import tempfile
import unittest

TOOLS = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("foundry_l10n", TOOLS / "foundry_l10n.py")
l10n = importlib.util.module_from_spec(spec)
spec.loader.exec_module(l10n)


def resw(entries):
    body = "".join(f'<data name="{k}" xml:space="preserve"><value>{v}</value></data>' for k, v in entries.items())
    return f'<?xml version="1.0" encoding="utf-8"?><root>{body}</root>'


class LocalizationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.app = Path(self.temp.name) / "sample-app"
        self.project = self.app / "src" / "Sample.App"

    def tearDown(self):
        self.temp.cleanup()

    def write(self, locale, entries, project=None):
        folder = (project or self.project) / "Strings" / locale
        folder.mkdir(parents=True, exist_ok=True)
        (folder / "Resources.resw").write_text(resw(entries), encoding="utf-8")

    def test_app_without_strings_has_no_problems_and_no_coverage(self):
        self.app.mkdir(parents=True)
        self.assertEqual([], l10n.check(self.app))
        self.assertEqual({}, l10n.coverage(self.app))

    def test_consistent_locales_pass_and_report_coverage(self):
        self.write("en-US", {"Title.Text": "Text counter", "ResultFormat": "{0:N0} characters"})
        self.write("de-DE", {"Title.Text": "Textzähler", "ResultFormat": "{0:N0} Zeichen"})
        self.write("vi", {"Title.Text": "Bộ đếm chữ"})  # missing key falls back to en-US
        self.assertEqual([], l10n.check(self.app))
        self.assertEqual({"en-US": 1.0, "de-DE": 1.0, "vi": 0.5}, l10n.coverage(self.app))

    def test_placeholder_mismatch_unknown_key_and_bad_folder_are_reported(self):
        self.write("en-US", {"ResultFormat": "{0:N0} characters of {1}"})
        self.write("fr-FR", {"ResultFormat": "{0} caractères", "Stale": "x"})
        self.write("english", {"ResultFormat": "{0} {1}"})
        problems = l10n.check(self.app)
        self.assertIn("src/Sample.App fr-FR: 'ResultFormat' placeholders [0] differ from en-US [0, 1]", problems)
        self.assertIn("src/Sample.App fr-FR: key 'Stale' does not exist in en-US", problems)
        self.assertIn("src/Sample.App: 'english' is not a BCP-47 language folder", problems)

    def test_missing_source_and_duplicate_keys_are_reported(self):
        self.write("de-DE", {"A": "a"})
        self.assertEqual(["src/Sample.App: missing Strings/en-US/Resources.resw (the fallback language)"], l10n.check(self.app))
        folder = self.project / "Strings" / "en-US"
        folder.mkdir(parents=True)
        (folder / "Resources.resw").write_text('<root><data name="A"><value>a</value></data><data name="A"><value>b</value></data></root>', encoding="utf-8")
        self.assertTrue(any("duplicate key A" in p for p in l10n.check(self.app)))

    def test_escaped_braces_are_not_placeholders(self):
        self.assertEqual({0}, l10n.placeholders("{{literal}} {0} {{1}}"))
        self.assertEqual({0, 2}, l10n.placeholders("{0,-5:N0} and {2:yyyy-MM-dd}"))

    def test_build_output_folders_are_ignored(self):
        self.write("en-US", {"A": "a"})
        self.write("xx-bad", {"Z": "z"}, project=self.project / "obj")
        self.assertEqual([], l10n.check(self.app))

    def test_locale_names(self):
        for good in ("en-US", "vi", "zh-Hans", "zh-Hant-TW", "es-419", "sr-Latn-RS", "qps-ploc", "fil"):
            self.assertRegex(good, l10n.LOCALE)
        for bad in ("english", "en_US", "EN-us", "zh-hans"):
            self.assertNotRegex(bad, l10n.LOCALE)


if __name__ == "__main__":
    unittest.main()
