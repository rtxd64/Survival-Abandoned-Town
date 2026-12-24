# Survival Game Database

ฐานข้อมูล SQLite สำหรับโครงงาน Game API มีข้อมูลตัวอย่าง 2 ผู้เล่น

## ตาราง

| ตาราง | คอลัมน์ |
|---|---|
| players | id PK, name, health, coins |
| items | id PK, name, weight |
| inventory | id PK, player_id FK, item_id FK, quantity |
| scores | id PK, player_id FK, score |

## ความสัมพันธ์

- players 1:N inventory
- items 1:N inventory
- players 1:N scores
- players และ items มีความสัมพันธ์ M:N ผ่าน inventory

กำหนด UNIQUE(player_id, item_id) เพื่อเก็บไอเท็มชนิดเดียวกันเป็นแถวเดียว
เมื่อสร้างการเชื่อมต่อ SQLite ให้เปิด PRAGMA foreign_keys = ON ทุกครั้ง

## ไฟล์

- schema.sql โครงสร้างตารางและข้อจำกัด
- seed.sql ข้อมูลตัวอย่าง
- survival.db ฐานข้อมูลพร้อมใช้งาน
- build_database.py สร้างฐานข้อมูลใหม่จาก SQL

## สร้างฐานข้อมูลใหม่

รันจากโฟลเดอร์ GameDatabase

    python build_database.py --output new-survival.db

สคริปต์จะไม่เขียนทับไฟล์ที่มีอยู่

## ตัวอย่าง SQL

    SELECT p.name, i.name AS item, inv.quantity
    FROM inventory inv
    JOIN players p ON p.id = inv.player_id
    JOIN items i ON i.id = inv.item_id
    WHERE p.id = 1;

## Flask API

ติดตั้ง Flask และรันเซิร์ฟเวอร์ภายในเครื่อง

    python -m pip install -r requirements.txt
    python app.py

เปิดที่ http://127.0.0.1:5000 เซิร์ฟเวอร์นี้ใช้สำหรับพัฒนาในเครื่อง

| Method | Endpoint | หน้าที่ |
|---|---|---|
| GET | /players/1 | ดูข้อมูลผู้เล่น |
| GET | /items | ดูรายการไอเท็ม |
| POST | /players | สร้างผู้เล่น |
| GET | /players/1/inventory | ดูกระเป๋าผู้เล่น |
| POST | /inventory | เพิ่มจำนวนไอเท็มในกระเป๋า |
| POST | /scores | บันทึกคะแนน |

ตัวอย่าง POST /players

    {
      "name": "New survivor",
      "health": 100,
      "coins": 0
    }

ตัวอย่าง POST /inventory

    {
      "player_id": 1,
      "item_id": 3,
      "quantity": 1
    }

ตัวอย่าง POST /scores

    {
      "player_id": 1,
      "score": 250
    }

ทุก POST ใช้ Content-Type: application/json และตอบกลับเป็น JSON
หากเพิ่มไอเท็มชนิดเดิมให้ผู้เล่น ระบบจะบวกจำนวนเข้ากับแถวเดิม
API ตรวจข้อมูลผิดรูปแบบและคืน HTTP status 400, 404 หรือ 409 ตามกรณี

## ทดสอบ API

    python -m unittest discover -s tests -v

ทดสอบ Postman ได้โดยส่ง GET ไปที่ http://127.0.0.1:5000/items
และส่ง POST JSON ตามตัวอย่างด้านบน

## เชื่อมจาก Unity

มีสคริปต์ `Assets/Scripts/GameApiClient.cs` สำหรับเรียก API ด้วย `UnityWebRequest`

1. เปิด API ก่อน โดยรัน `python app.py` ในโฟลเดอร์ `GameDatabase`
2. เพิ่มคอมโพเนนต์ `GameApiClient` ให้กับ GameObject ในฉาก เช่น Player
3. ตั้ง `Base Url` เป็น `http://127.0.0.1:5000` และ `Player Id` เป็นรหัสผู้เล่น
4. เปิด `Load Data On Start` เพื่อโหลดผู้เล่น รายการไอเท็ม และกระเป๋าเมื่อเริ่มฉาก
5. เรียก `SaveScore(score)` เมื่อต้องการส่งคะแนน

ข้อมูลที่โหลดเก็บใน `CurrentPlayer`, `CurrentItems` และ `CurrentInventory` และมี event
`PlayerLoaded`, `ItemsLoaded`, `InventoryLoaded`, `ScoreSaved` กับ `RequestFailed`
สำหรับให้ UI หรือสคริปต์เกมรับข้อมูลต่อ

ตัวอย่างเรียกจากสคริปต์อื่น:

```csharp
apiClient.PlayerLoaded += player => Debug.Log($"Player: {player.name}, HP: {player.health}");
apiClient.ItemsLoaded += items => Debug.Log($"Items: {items.Length}");
apiClient.InventoryLoaded += inventory => Debug.Log($"Inventory rows: {inventory.items.Length}");
apiClient.SaveScore(250);
```

`127.0.0.1` ใช้ได้เมื่อ API และ Unity ทำงานบนคอมพิวเตอร์เครื่องเดียวกัน หากรันเกมบนอุปกรณ์อื่น
ให้เปลี่ยน Base Url เป็น IP ของเครื่องที่รัน API และตั้งค่าเครือข่ายให้เข้าถึงพอร์ต 5000 ได้
