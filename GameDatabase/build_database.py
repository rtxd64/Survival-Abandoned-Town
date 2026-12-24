"""Create a SQLite database from schema.sql and seed.sql without overwriting files."""
import argparse
from pathlib import Path
import sqlite3

HERE = Path(__file__).resolve().parent


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=HERE / "survival.db")
    args = parser.parse_args()
    output = args.output.resolve()
    source = sqlite3.connect(":memory:")
    try:
        source.executescript((HERE / "schema.sql").read_text(encoding="utf-8"))
        source.executescript((HERE / "seed.sql").read_text(encoding="utf-8"))
        if source.execute("PRAGMA foreign_key_check").fetchall():
            raise RuntimeError("Foreign key validation failed")
        if source.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
            raise RuntimeError("Database integrity check failed")
        # Exclusive creation protects an existing game database.
        with output.open("xb"):
            pass
        try:
            destination = sqlite3.connect(output)
            try:
                source.backup(destination)
            finally:
                destination.close()
        except Exception:
            output.unlink(missing_ok=True)
            raise
    finally:
        source.close()
    print(f"Created {output}")


if __name__ == "__main__":
    main()
