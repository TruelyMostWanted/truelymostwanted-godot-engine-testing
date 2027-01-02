"""The other program of the BSON example: pymongo, the Python driver of MongoDB (pip install pymongo).

python bson_files.py write             writes ../resources/players.bson and lookalike.bson, the files that come with the game
python bson_files.py check <folder>    reads player.bson, players.bson and players_class.bson, which the game saved there, and
                                       writes my_file.bson for the button "Load my own file". The button "Open the folder"
                                       shows the folder.
"""

import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

import bson
from bson import Decimal128, Int64, ObjectId, Timestamp

RESOURCES = Path(__file__).resolve().parent.parent / "resources"


def make_player(number):
    return {
        "_id": ObjectId(f"65a1f0c2e4b0a1b2c3d4{number:04x}"),
        "playerName": f"Player {number}",
        "gold": number,
        "xp": Int64(5_000_000_000 + number),
        "speed": 3.0,
        "price": Decimal128("1.10"),
        "changed": Timestamp(1_700_000_000, number),
        "lastVisit": datetime(2026, 12, 24, 18, 30, tzinfo=timezone.utc) + timedelta(milliseconds=number),
        "picture": bytes([number % 256, 0, 255]),
    }


def write():
    (RESOURCES / "players.bson").write_bytes(b"".join(bson.encode(make_player(number)) for number in range(1, 201)))
    # A plain record that only looks like an ObjectId.
    (RESOURCES / "lookalike.bson").write_bytes(bson.encode({"note": {"$oid": "65a1f0c2e4b0a1b2c3d4e5f6"}}))


def check(folder):
    for name, value in bson.decode((folder / "player.bson").read_bytes()).items():
        print(f"{name}: {type(value).__name__} {value!r}"[:100])
    before = bson.decode_all((RESOURCES / "players.bson").read_bytes())
    for name in ("players.bson", "players_class.bson"):
        after = bson.decode_all((folder / name).read_bytes())
        print(f"{name}: {len(after)} players, changed: {[new for old, new in zip(before, after) if old != new]}")
    (folder / "my_file.bson").write_bytes(b"".join(bson.encode(make_player(number)) for number in range(1, 4)))
    print("Wrote my_file.bson with 3 players.")


if sys.argv[1:] == ["write"]:
    write()
elif len(sys.argv) == 3 and sys.argv[1] == "check":
    check(Path(sys.argv[2]))
else:
    sys.exit(__doc__)
