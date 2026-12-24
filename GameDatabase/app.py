"""Flask API for the Survival SQLite project.

Run locally with: python app.py
"""
import os
import sqlite3
from pathlib import Path

from flask import Flask, jsonify, request

HERE = Path(__file__).resolve().parent
DEFAULT_DB = HERE / "survival.db"


def connect_database(path):
    db = sqlite3.connect(str(path), timeout=5)
    db.row_factory = sqlite3.Row
    db.execute("PRAGMA foreign_keys = ON")
    return db


def error(message, status):
    return jsonify({"error": message}), status


def integer_field(data, field, *, minimum=0, maximum=2_147_483_647):
    value = data.get(field)
    # JSON booleans are subclasses of int in Python, so explicitly reject them.
    if isinstance(value, bool) or not isinstance(value, int):
        raise ValueError(f"{field} must be an integer")
    if value < minimum or value > maximum:
        raise ValueError(f"{field} must be between {minimum} and {maximum}")
    return value


def create_app(database_path=None):
    app = Flask(__name__)
    app.config["DATABASE"] = str(database_path or os.environ.get("SURVIVAL_DB_PATH", DEFAULT_DB))

    def get_db():
        if "survival.db" not in request.environ:
            request.environ["survival.db"] = connect_database(app.config["DATABASE"])
        return request.environ["survival.db"]

    @app.teardown_request
    def close_db(_exception):
        db = request.environ.pop("survival.db", None)
        if db is not None:
            db.close()

    def json_body():
        if not request.is_json:
            raise ValueError("Content-Type must be application/json")
        data = request.get_json(silent=True)
        if not isinstance(data, dict):
            raise ValueError("Request body must be a JSON object")
        return data

    @app.get("/")
    def home():
        return """<!doctype html>
<html lang="th"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Survival Game API</title>
<style>
body{font:16px system-ui,sans-serif;max-width:760px;margin:48px auto;padding:0 20px;color:#18212b}
h1{margin-bottom:8px} .ok{color:#18794e} table{border-collapse:collapse;width:100%;margin-top:24px}
td,th{text-align:left;border-bottom:1px solid #d8dee6;padding:10px}
code{background:#eef2f6;padding:3px 6px;border-radius:4px}
</style>
<h1>Survival Game API</h1>
<p class="ok">เซิร์ฟเวอร์ทำงานแล้ว</p>
<p>เรียก GET endpoint เพื่อดูข้อมูล หรือส่ง POST เป็น JSON ผ่าน Postman</p>
<p><a href="/docs">เปิดหน้า API Documentation (Swagger UI)</a> · <a href="/openapi.json">OpenAPI JSON</a></p>
<table><thead><tr><th>Method</th><th>Endpoint</th><th>หน้าที่</th></tr></thead><tbody>
<tr><td>GET</td><td><code>/players/1</code></td><td>ดูผู้เล่น</td></tr>
<tr><td>GET</td><td><code>/items</code></td><td>ดูไอเท็ม</td></tr>
<tr><td>POST</td><td><code>/players</code></td><td>สร้างผู้เล่น</td></tr>
<tr><td>GET</td><td><code>/players/1/inventory</code></td><td>ดูกระเป๋า</td></tr>
<tr><td>POST</td><td><code>/inventory</code></td><td>เพิ่มไอเท็ม</td></tr>
<tr><td>POST</td><td><code>/scores</code></td><td>บันทึกคะแนน</td></tr>
</tbody></table></html>"""

    @app.get("/openapi.json")
    def openapi_spec():
        return jsonify({
            "openapi": "3.0.3",
            "info": {
                "title": "Survival Game API",
                "version": "1.0.0",
                "description": "API สำหรับจัดการผู้เล่น ไอเท็ม คะแนน และกระเป๋าเกมเอาตัวรอด"
            },
            "servers": [{"url": request.host_url.rstrip("/")}],
            "tags": [
                {"name": "Players", "description": "ข้อมูลผู้เล่นและกระเป๋า"},
                {"name": "Items", "description": "รายการไอเท็ม"},
                {"name": "Scores", "description": "คะแนนผู้เล่น"}
            ],
            "paths": {
                "/players/{player_id}": {
                    "get": {
                        "tags": ["Players"], "summary": "ดูข้อมูลผู้เล่น",
                        "parameters": [{"name": "player_id", "in": "path", "required": True,
                                        "schema": {"type": "integer", "minimum": 1},
                                        "example": 1}],
                        "responses": {
                            "200": {"description": "ข้อมูลผู้เล่น", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Player"}}}},
                            "404": {"$ref": "#/components/responses/NotFound"}
                        }
                    }
                },
                "/items": {
                    "get": {
                        "tags": ["Items"], "summary": "ดูรายการไอเท็ม",
                        "responses": {
                            "200": {"description": "รายการไอเท็มทั้งหมด", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/ItemsResponse"}}}}
                        }
                    }
                },
                "/players": {
                    "post": {
                        "tags": ["Players"], "summary": "สร้างผู้เล่น",
                        "requestBody": {"required": True, "content": {"application/json": {"schema": {"$ref": "#/components/schemas/PlayerCreate"}, "example": {"name": "New survivor", "health": 100, "coins": 0}}}},
                        "responses": {
                            "201": {"description": "สร้างผู้เล่นสำเร็จ", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Player"}}}},
                            "400": {"$ref": "#/components/responses/BadRequest"},
                            "409": {"description": "ชื่อผู้เล่นซ้ำ", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Error"}}}}
                        }
                    }
                },
                "/players/{player_id}/inventory": {
                    "get": {
                        "tags": ["Players"], "summary": "ดูกระเป๋าผู้เล่น",
                        "parameters": [{"name": "player_id", "in": "path", "required": True,
                                        "schema": {"type": "integer", "minimum": 1},
                                        "example": 1}],
                        "responses": {
                            "200": {"description": "รายการไอเท็มในกระเป๋า", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/InventoryResponse"}}}},
                            "404": {"$ref": "#/components/responses/NotFound"}
                        }
                    }
                },
                "/inventory": {
                    "post": {
                        "tags": ["Items"], "summary": "เพิ่มไอเท็มเข้ากระเป๋า",
                        "requestBody": {"required": True, "content": {"application/json": {"schema": {"$ref": "#/components/schemas/InventoryCreate"}, "example": {"player_id": 1, "item_id": 3, "quantity": 1}}}},
                        "responses": {
                            "200": {"description": "เพิ่มจำนวนไอเท็มสำเร็จ", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/InventoryItemAdded"}}}},
                            "400": {"$ref": "#/components/responses/BadRequest"},
                            "404": {"$ref": "#/components/responses/NotFound"}
                        }
                    }
                },
                "/scores": {
                    "post": {
                        "tags": ["Scores"], "summary": "บันทึกคะแนน",
                        "requestBody": {"required": True, "content": {"application/json": {"schema": {"$ref": "#/components/schemas/ScoreCreate"}, "example": {"player_id": 1, "score": 250}}}},
                        "responses": {
                            "201": {"description": "บันทึกคะแนนสำเร็จ", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/ScoreSaved"}}}},
                            "400": {"$ref": "#/components/responses/BadRequest"},
                            "404": {"$ref": "#/components/responses/NotFound"}
                        }
                    }
                }
            },
            "components": {
                "schemas": {
                    "Player": {"type": "object", "required": ["id", "name", "health", "coins"], "properties": {
                        "id": {"type": "integer", "example": 1}, "name": {"type": "string", "example": "Survivor"},
                        "health": {"type": "integer", "example": 100}, "coins": {"type": "integer", "example": 600}}},
                    "PlayerCreate": {"type": "object", "required": ["name", "health", "coins"], "properties": {
                        "name": {"type": "string", "example": "New survivor"}, "health": {"type": "integer", "minimum": 0, "example": 100},
                        "coins": {"type": "integer", "minimum": 0, "example": 0}}},
                    "Item": {"type": "object", "required": ["id", "name", "weight"], "properties": {
                        "id": {"type": "integer", "example": 3}, "name": {"type": "string", "example": "Bandage"},
                        "weight": {"type": "number", "example": 1}}},
                    "ItemsResponse": {"type": "object", "properties": {"items": {"type": "array", "items": {"$ref": "#/components/schemas/Item"}}}},
                    "InventoryCreate": {"type": "object", "required": ["player_id", "item_id", "quantity"], "properties": {
                        "player_id": {"type": "integer", "minimum": 1, "example": 1}, "item_id": {"type": "integer", "minimum": 1, "example": 3},
                        "quantity": {"type": "integer", "minimum": 1, "example": 1}}},
                    "InventoryItem": {"type": "object", "properties": {"item_id": {"type": "integer", "example": 3}, "name": {"type": "string", "example": "Bandage"},
                        "weight": {"type": "number", "example": 1}, "quantity": {"type": "integer", "example": 2}}},
                    "InventoryResponse": {"type": "object", "properties": {"player_id": {"type": "integer", "example": 1},
                        "items": {"type": "array", "items": {"$ref": "#/components/schemas/InventoryItem"}}}},
                    "InventoryItemAdded": {"type": "object", "properties": {"player_id": {"type": "integer", "example": 1}, "item_id": {"type": "integer", "example": 3},
                        "name": {"type": "string", "example": "Bandage"}, "quantity": {"type": "integer", "example": 3}}},
                    "ScoreCreate": {"type": "object", "required": ["player_id", "score"], "properties": {
                        "player_id": {"type": "integer", "minimum": 1, "example": 1}, "score": {"type": "integer", "minimum": 0, "example": 250}}},
                    "ScoreSaved": {"type": "object", "properties": {"message": {"type": "string", "example": "Score saved"}, "id": {"type": "integer", "example": 4},
                        "player_id": {"type": "integer", "example": 1}, "score": {"type": "integer", "example": 250}}},
                    "Error": {"type": "object", "properties": {"error": {"type": "string", "example": "Player not found"}}}
                },
                "responses": {
                    "BadRequest": {"description": "ข้อมูลไม่ถูกต้อง", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Error"}}}},
                    "NotFound": {"description": "ไม่พบข้อมูลที่ระบุ", "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Error"}}}}
                }
            }
        })

    @app.get("/docs")
    def api_docs():
        return """<!doctype html>
<html lang="th"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Survival Game API — Swagger UI</title>
<link rel="stylesheet" href="https://unpkg.com/swagger-ui-dist@5.36.0/swagger-ui.css"></head>
<body><div id="swagger-ui"></div>
<script src="https://unpkg.com/swagger-ui-dist@5.36.0/swagger-ui-bundle.js"></script>
<script>window.onload = () => SwaggerUIBundle({url: '/openapi.json', dom_id: '#swagger-ui', deepLinking: true, presets: [SwaggerUIBundle.presets.apis, SwaggerUIBundle.SwaggerUIStandalonePreset], layout: 'BaseLayout'});</script>
</body></html>"""

    @app.get("/players/<int:player_id>")
    def get_player(player_id):
        row = get_db().execute(
            "SELECT id, name, health, coins FROM players WHERE id = ?", (player_id,)
        ).fetchone()
        if row is None:
            return error("Player not found", 404)
        return jsonify(dict(row))

    @app.get("/items")
    def get_items():
        rows = get_db().execute(
            "SELECT id, name, weight FROM items ORDER BY id"
        ).fetchall()
        return jsonify({"items": [dict(row) for row in rows]})

    @app.post("/players")
    def create_player():
        try:
            data = json_body()
            name = data.get("name")
            if not isinstance(name, str) or not name.strip() or len(name.strip()) > 80:
                raise ValueError("name must contain 1 to 80 characters")
            health = integer_field(data, "health", maximum=999)
            coins = integer_field(data, "coins")
        except ValueError as exc:
            return error(str(exc), 400)

        db = get_db()
        try:
            with db:
                cursor = db.execute(
                    "INSERT INTO players (name, health, coins) VALUES (?, ?, ?)",
                    (name.strip(), health, coins),
                )
                row = db.execute(
                    "SELECT id, name, health, coins FROM players WHERE id = ?",
                    (cursor.lastrowid,),
                ).fetchone()
            return jsonify(dict(row)), 201
        except sqlite3.IntegrityError:
            return error("Player name already exists", 409)

    @app.get("/players/<int:player_id>/inventory")
    def get_inventory(player_id):
        db = get_db()
        player = db.execute("SELECT id FROM players WHERE id = ?", (player_id,)).fetchone()
        if player is None:
            return error("Player not found", 404)
        rows = db.execute(
            """SELECT i.id AS item_id, i.name, i.weight, inv.quantity
               FROM inventory AS inv
               JOIN items AS i ON i.id = inv.item_id
               WHERE inv.player_id = ?
               ORDER BY i.id""",
            (player_id,),
        ).fetchall()
        return jsonify({"player_id": player_id, "items": [dict(row) for row in rows]})

    @app.post("/scores")
    def create_score():
        try:
            data = json_body()
            player_id = integer_field(data, "player_id", minimum=1)
            score = integer_field(data, "score")
        except ValueError as exc:
            return error(str(exc), 400)
        db = get_db()
        if db.execute("SELECT id FROM players WHERE id = ?", (player_id,)).fetchone() is None:
            return error("Player not found", 404)
        with db:
            cursor = db.execute(
                "INSERT INTO scores (player_id, score) VALUES (?, ?)",
                (player_id, score),
            )
            row = db.execute(
                "SELECT id, player_id, score FROM scores WHERE id = ?",
                (cursor.lastrowid,),
            ).fetchone()
        result = dict(row)
        result["message"] = "Score saved"
        return jsonify(result), 201

    @app.post("/inventory")
    def add_inventory():
        try:
            data = json_body()
            player_id = integer_field(data, "player_id", minimum=1)
            item_id = integer_field(data, "item_id", minimum=1)
            quantity = integer_field(data, "quantity", minimum=1, maximum=9999)
        except ValueError as exc:
            return error(str(exc), 400)
        db = get_db()
        if db.execute("SELECT id FROM players WHERE id = ?", (player_id,)).fetchone() is None:
            return error("Player not found", 404)
        if db.execute("SELECT id FROM items WHERE id = ?", (item_id,)).fetchone() is None:
            return error("Item not found", 404)
        try:
            with db:
                db.execute(
                    """INSERT INTO inventory (player_id, item_id, quantity)
                       VALUES (?, ?, ?)
                       ON CONFLICT(player_id, item_id)
                       DO UPDATE SET quantity = inventory.quantity + excluded.quantity""",
                    (player_id, item_id, quantity),
                )
                row = db.execute(
                    """SELECT inv.player_id, inv.item_id, i.name, inv.quantity
                       FROM inventory AS inv JOIN items AS i ON i.id = inv.item_id
                       WHERE inv.player_id = ? AND inv.item_id = ?""",
                    (player_id, item_id),
                ).fetchone()
            return jsonify(dict(row)), 200
        except sqlite3.IntegrityError:
            return error("Could not add inventory item", 400)

    @app.errorhandler(404)
    def route_not_found(_exc):
        return error("Endpoint not found", 404)

    @app.errorhandler(405)
    def method_not_allowed(_exc):
        return error("HTTP method not allowed", 405)

    return app


app = create_app()

if __name__ == "__main__":
    # Keep the development server bound to this computer.
    app.run(host="127.0.0.1", port=int(os.environ.get("PORT", "5000")), debug=False)
