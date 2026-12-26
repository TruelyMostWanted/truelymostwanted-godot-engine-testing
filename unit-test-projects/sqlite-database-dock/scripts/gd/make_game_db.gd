@tool
extends EditorScript
## Makes `res://resources/game.db` anew: the example of the wiki page "SQLite Database Dock", section "Planned changes" (#1617).
## Every question of the dock before a table rebuild can be reached with it:
## - Move `price` of `swords`: all rules stay.
## - Delete `shop_id`: two rules and the index `swords_shop` go too.
## - Change the type of `id` to TEXT: `AUTOINCREMENT` cannot stay.
## - Delete `price`: the view `cheap_swords` and the trigger `loot_added` need it.
## - Move a column of `notes`: a full-text table cannot be rebuilt.
## Work on a copy: a rebuild changes the file.

const PATH := "res://resources/game.db"
const STATEMENTS: Array[String] = [
	"""CREATE TABLE shops (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL
);""",
	"""CREATE TABLE swords (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    name TEXT NOT NULL,
    price REAL DEFAULT 0 CHECK (price >= 0),
    shop_id INTEGER REFERENCES shops(id) ON DELETE CASCADE,
    UNIQUE (name, shop_id)
);""",
	"CREATE INDEX swords_shop ON swords (shop_id);",
	"CREATE TABLE loot (sword_id INTEGER, chest TEXT);",
	"CREATE VIEW cheap_swords AS SELECT name FROM swords WHERE price < 10;",
	"CREATE TRIGGER loot_added AFTER INSERT ON loot BEGIN UPDATE swords SET price = 0 WHERE id = new.sword_id; END;",
	"CREATE VIRTUAL TABLE notes USING fts5(title, body);",
	"INSERT INTO shops (id, name) VALUES (1, 'Harbor'), (2, 'Castle'), (3, 'Forest');",
	"INSERT INTO swords (name, price, shop_id) VALUES ('Dagger', 5, 1), ('Dawn', 40, 2), ('Oak Blade', 8.5, 3);",
	"INSERT INTO notes (title, body) VALUES ('Harbor', 'The smith sells daggers.'), ('Castle', 'Closed at night.');",
]


func _run() -> void:
	if make(PATH) == OK:
		print("Made %s." % PATH)


## Replaces the file at `path`. An error is printed and returned.
static func make(path: String) -> Error:
	if FileAccess.file_exists(path):
		var removed := DirAccess.remove_absolute(path)
		if removed != OK:
			printerr("%s cannot be replaced: %s" % [path, error_string(removed)])
			return removed
	var db := SQLiteDatabase.new()
	var err := db.open(path)
	for statement in STATEMENTS:
		if err == OK:
			err = db.execute(statement)
	if err != OK:
		printerr("%s was not made: %s" % [path, db.get_last_error_message()])
	db.close()
	return err
