import importlib.util
from pathlib import Path
import unittest

source = Path(__file__).resolve().parents[1] / "portfolio.py"
spec = importlib.util.spec_from_file_location("portfolio", source)
portfolio = importlib.util.module_from_spec(spec)
spec.loader.exec_module(portfolio)

class PortfolioTests(unittest.TestCase):
    def test_catalog_matches_real_repository(self):
        result = portfolio.inspect()
        self.assertEqual(20, result["original_ideas"])
        self.assertEqual(18, result["distinct_products"])
        self.assertEqual({9: 1, 13: 4}, result["feature_tracks"])
        self.assertEqual(18, len({p["slug"] for p in result["products"]}))
        self.assertTrue(next(p for p in result["products"] if p["id"] == 19)["commercial_hold"])

if __name__ == "__main__":
    unittest.main()
