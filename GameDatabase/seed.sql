PRAGMA foreign_keys = ON;
BEGIN;

INSERT INTO players (id, name, health, coins) VALUES
    (1, 'Survivor', 100, 600),
    (2, 'Explorer', 85, 250);

INSERT INTO items (id, name, weight) VALUES
    (1, 'Wood', 2),
    (2, 'Scrap', 1),
    (3, 'Bandage', 1),
    (4, 'Small medkit', 3),
    (5, 'Large medkit', 5),
    (6, 'Zombie remains', 5),
    (7, 'Field ration', 2);

INSERT INTO inventory (player_id, item_id, quantity) VALUES
    (1, 1, 8), (1, 3, 2), (1, 6, 2), (2, 1, 3), (2, 2, 5);

INSERT INTO scores (player_id, score) VALUES
    (1, 250), (1, 180), (2, 120);

COMMIT;
