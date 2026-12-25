from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import store_packages  # noqa: E402

GOOD = "PASS  launch 1.0.0.0: pid=1\nPASS  uninstall: gone\nPASS  uninstall: gone\nWACK overall result: PASS\n"


class StorePackagesTests(unittest.TestCase):
    def test_a_complete_log_has_no_problems(self):
        self.assertEqual([], store_packages.check_log(GOOD))

    def test_an_arm64_smoke_test_that_did_not_reach_uninstall_is_reported(self):
        # The x64 and ARM64 smoke tests each print one uninstall PASS line; a run with only one did not test both.
        self.assertEqual(["the smoke test did not reach uninstall on both x64 and ARM64"],
                         store_packages.check_log(GOOD.replace("PASS  uninstall: gone\n", "", 1)))

    def test_a_failed_step_a_missing_kit_result_and_an_early_stop_are_reported(self):
        self.assertEqual(["FAIL  drive: exit=1"], store_packages.check_log(GOOD + "FAIL  drive: exit=1"))
        self.assertEqual(["no WACK overall PASS"], store_packages.check_log(GOOD.replace("result: PASS", "result: FAIL")))
        self.assertEqual(2, len(store_packages.check_log("PASS  launch")))


if __name__ == "__main__":
    unittest.main()
