# ผลทดสอบ Survival Game API

เวลาทดสอบ: 2026-12-24 08:35:44 +07:00
เซิร์ฟเวอร์: http://127.0.0.1:5000

| # | Request | ผล | HTTP |
|---:|---|---|---:|
| 1 | `GET /players/1` — GET player | ผ่าน | 200 |
| 2 | `GET /items` — GET items | ผ่าน | 200 |
| 3 | `POST /players` — POST create player | ผ่าน | 201 |
| 4 | `POST /scores` — POST save score | ผ่าน | 201 |
| 5 | `POST /inventory` — POST add inventory | ผ่าน | 200 |
| 6 | `GET /players/4/inventory` — GET player inventory | ผ่าน | 200 |

สรุป: 6/6 ผ่าน.

ผลตอบกลับแต่ละรายการ:

## GET /players/1 — GET player

```json
{
  "coins": 600,
  "health": 100,
  "id": 1,
  "name": "Survivor"
}
```

## GET /items — GET items

```json
{
  "items": [
    {
      "id": 1,
      "name": "Wood",
      "weight": 2.0
    },
    {
      "id": 2,
      "name": "Scrap",
      "weight": 1.0
    },
    {
      "id": 3,
      "name": "Bandage",
      "weight": 1.0
    },
    {
      "id": 4,
      "name": "Small medkit",
      "weight": 3.0
    },
    {
      "id": 5,
      "name": "Large medkit",
      "weight": 5.0
    },
    {
      "id": 6,
      "name": "Zombie remains",
      "weight": 5.0
    },
    {
      "id": 7,
      "name": "Field ration",
      "weight": 2.0
    }
  ]
}
```

## POST /players — POST create player

```json
{
  "coins": 0,
  "health": 100,
  "id": 4,
  "name": "Postman-5d8d38cb208d4b32813c54cd33fb4343"
}
```

## POST /scores — POST save score

```json
{
  "id": 4,
  "message": "Score saved",
  "player_id": 4,
  "score": 250
}
```

## POST /inventory — POST add inventory

```json
{
  "item_id": 3,
  "name": "Bandage",
  "player_id": 4,
  "quantity": 1
}
```

## GET /players/4/inventory — GET player inventory

```json
{
  "items": [
    {
      "item_id": 3,
      "name": "Bandage",
      "quantity": 1,
      "weight": 1.0
    }
  ],
  "player_id": 4
}
```

