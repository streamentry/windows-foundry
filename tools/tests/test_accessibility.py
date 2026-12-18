"""Static accessibility guard for app XAML.

Derived from a UI Automation scan of all 19 apps on Windows 11 (2026-12-15): WinUI does not give a Button an
accessible name when its content is a panel (icon + text), so screen readers announced just "button". Every such
control must set AutomationProperties.Name. Inputs need a Header or an explicit name, and every Window a Title.
"""
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
BUTTONS = {"Button", "ToggleButton", "RepeatButton", "HyperlinkButton", "DropDownButton", "SplitButton", "AppBarButton"}
INPUTS = {"TextBox", "PasswordBox", "ComboBox", "NumberBox", "AutoSuggestBox", "Slider", "DatePicker", "TimePicker"}
NAME = "AutomationProperties.Name"


def local(tag):
    return tag.split("}")[-1]


def problems(path):
    found = []
    root = ET.parse(path).getroot()
    if local(root.tag) == "Window" and not root.get("Title", "").strip():
        found.append("Window has no Title")
    for node in root.iter():
        tag = local(node.tag)
        # AppBarButton exposes its Label as the accessible name (confirmed by the UIA scan of file-organizer).
        named = bool(node.get(NAME, "").strip()) or tag == "AppBarButton" and bool(node.get("Label", "").strip())
        if tag in BUTTONS and not named:
            content = [c for c in node if "." not in local(c.tag)]  # ignore property elements like Button.Flyout
            text = (node.text or "").strip() or node.get("Content", "").strip()
            if content or not text:
                found.append(f"{tag} x:Name={node.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')} has non-text content and no {NAME}")
        if tag in INPUTS and not named and not node.get("Header", "").strip():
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


if __name__ == "__main__":
    unittest.main()
