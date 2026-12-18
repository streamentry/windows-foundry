"""Static accessibility guard for app XAML.

Derived from a UI Automation scan of all 19 apps on Windows 11 (2026-12-15): WinUI does not give a Button an
accessible name when its content is a panel (icon + text), so screen readers announced just "button". Every such
control must set AutomationProperties.Name. Inputs need a Header or an explicit name, and every Window a Title.
Localized XAML may supply these through x:Uid from the project's Strings/en-US/Resources.resw ("Uid.Header",
"Uid.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name"); a Window's title, which x:Uid cannot set,
comes from the "WindowTitle" resource assigned in code.
"""
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
BUTTONS = {"Button", "ToggleButton", "RepeatButton", "HyperlinkButton", "DropDownButton", "SplitButton", "AppBarButton"}
INPUTS = {"TextBox", "PasswordBox", "ComboBox", "NumberBox", "AutoSuggestBox", "Slider", "DatePicker", "TimePicker"}
NAME = "AutomationProperties.Name"
X = "{http://schemas.microsoft.com/winfx/2006/xaml}"


def local(tag):
    return tag.split("}")[-1]


def resources(xaml):
    """en-US resource values of the XAML file's project (name -> value), or {} when it is not localized."""
    path = xaml.parent / "Strings" / "en-US" / "Resources.resw"
    if not path.is_file():
        return {}
    return {d.get("name"): (d.findtext("value") or "") for d in ET.parse(path).getroot().iter("data")}


def problems(path):
    found = []
    strings = resources(path)
    root = ET.parse(path).getroot()

    def prop(node, name):
        uid = node.get(X + "Uid")
        if node.get(name, "").strip():
            return True
        if not uid:
            return False
        key = uid + "." + (name if "." not in name else "[using:Microsoft.UI.Xaml.Automation]" + name)
        return bool(strings.get(key, "").strip())

    if local(root.tag) == "Window" and not root.get("Title", "").strip() and not strings.get("WindowTitle", "").strip():
        found.append("Window has no Title")
    for node in root.iter():
        tag = local(node.tag)
        # AppBarButton exposes its Label as the accessible name (confirmed by the UIA scan of file-organizer).
        named = prop(node, NAME) or tag == "AppBarButton" and prop(node, "Label")
        if tag in BUTTONS and not named:
            content = [c for c in node if "." not in local(c.tag)]  # ignore property elements like Button.Flyout
            text = (node.text or "").strip() or prop(node, "Content")
            if content or not text:
                found.append(f"{tag} x:Name={node.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')} has non-text content and no {NAME}")
        if tag in INPUTS and not named and not prop(node, "Header"):
            found.append(f"{tag} x:Name={node.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')} has no Header or {NAME}")
    return found


class AccessibilityTests(unittest.TestCase):
    def test_app_xaml_controls_have_accessible_names(self):
        files = sorted((ROOT / "apps").glob("*/src/*/*.xaml"))
        self.assertTrue(files)
        report = {str(p.relative_to(ROOT)): problems(p) for p in files}
        failures = {k: v for k, v in report.items() if v}
        self.assertEqual({}, failures)

    def test_detects_icon_button_without_name(self):
        import tempfile
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "W.xaml"
            p.write_text('<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="T">'
                         '<StackPanel><Button><SymbolIcon Symbol="Copy" /></Button><Button>OK</Button>'
                         '<TextBox /><TextBox Header="Name" /></StackPanel></Window>', encoding="utf-8")
            self.assertEqual(2, len(problems(p)))

    def test_names_from_localization_resources_count(self):
        import tempfile
        with tempfile.TemporaryDirectory() as d:
            p = Path(d) / "W.xaml"
            p.write_text('<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" '
                         'xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"><StackPanel>'
                         '<TextBox x:Uid="Input" /><TextBox x:Uid="Empty" /><Button x:Uid="Copy"><SymbolIcon Symbol="Copy" /></Button>'
                         '</StackPanel></Window>', encoding="utf-8")
            self.assertEqual(4, len(problems(p)))  # no resources: no Title, two unnamed inputs, an unnamed icon button
            strings = Path(d) / "Strings" / "en-US"
            strings.mkdir(parents=True)
            (strings / "Resources.resw").write_text(
                '<root><data name="WindowTitle"><value>T</value></data><data name="Input.Header"><value>Text</value></data>'
                '<data name="Empty.Header"><value> </value></data>'
                '<data name="Copy.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name"><value>Copy</value></data></root>',
                encoding="utf-8")
            self.assertEqual(["TextBox x:Name=None has no Header or AutomationProperties.Name"], problems(p))


if __name__ == "__main__":
    unittest.main()
