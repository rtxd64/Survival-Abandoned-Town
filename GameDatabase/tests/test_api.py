import sqlite3
import tempfile
import unittest
from pathlib import Path

from app import create_app


class GameApiTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.db_path = Path(self.temp.name) / "test.db"
        db = sqlite3.connect(self.db_path)
        db.execute("PRAGMA foreign_keys=ON")
        db.executescript((Path(__file__).parents[1] / "schema.sql").read_text(encoding="utf-8"))
        db.executescript((Path(__file__).parents[1] / "seed.sql").read_text(encoding="utf-8"))
        db.close()
        self.client = create_app(self.db_path).test_client()

    def tearDown(self):
        self.temp.cleanup()

    def test_get_player(self):
        response = self.client.get("/players/1")
        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.json["name"], "Survivor")

    def test_get_items(self):
        response = self.client.get("/items")
        self.assertEqual(response.status_code, 200)
        self.assertGreaterEqual(len(response.json["items"]), 3)

    def test_create_player(self):
        response = self.client.post("/players", json={"name": "Tester", "health": 100, "coins": 25})
        self.assertEqual(response.status_code, 201)
        self.assertEqual(response.json["name"], "Tester")

    def test_add_inventory_increments_existing_stack(self):
        response = self.client.post("/inventory", json={"player_id": 1, "item_id": 1, "quantity": 2})
        self.assertEqual(response.status_code, 200)
        self.assertEqual(response.json["quantity"], 10)

    def test_create_score(self):
        response = self.client.post("/scores", json={"player_id": 1, "score": 300})
        self.assertEqual(response.status_code, 201)
        self.assertEqual(response.json["score"], 300)

    def test_missing_player(self):
        self.assertEqual(self.client.get("/players/999").status_code, 404)

    def test_rejects_invalid_inventory_foreign_key(self):
        response = self.client.post("/inventory", json={"player_id": 999, "item_id": 1, "quantity": 1})
        self.assertEqual(response.status_code, 404)

    def test_rejects_boolean_integer(self):
        response = self.client.post("/scores", json={"player_id": True, "score": 4})
        self.assertEqual(response.status_code, 400)


if __name__ == "__main__":
    unittest.main()
