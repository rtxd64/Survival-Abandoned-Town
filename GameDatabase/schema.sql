PRAGMA foreign_keys = ON;

CREATE TABLE players (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE CHECK (length(trim(name)) > 0),
    health INTEGER NOT NULL DEFAULT 100 CHECK (health >= 0),
    coins INTEGER NOT NULL DEFAULT 0 CHECK (coins >= 0)
);

CREATE TABLE items (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL UNIQUE CHECK (length(trim(name)) > 0),
    weight REAL NOT NULL CHECK (weight >= 0)
);

CREATE TABLE inventory (
    id INTEGER PRIMARY KEY,
    player_id INTEGER NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    item_id INTEGER NOT NULL REFERENCES items(id) ON DELETE RESTRICT,
    quantity INTEGER NOT NULL CHECK (quantity > 0),
    UNIQUE (player_id, item_id)
);

CREATE TABLE scores (
    id INTEGER PRIMARY KEY,
    player_id INTEGER NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    score INTEGER NOT NULL CHECK (score >= 0)
);

CREATE INDEX idx_inventory_item ON inventory(item_id);
CREATE INDEX idx_scores_player ON scores(player_id);
