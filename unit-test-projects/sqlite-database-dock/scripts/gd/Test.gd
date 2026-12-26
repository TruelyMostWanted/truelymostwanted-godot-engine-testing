extends FeatureTest
## Cases O6 and P4 of the SQLite Database dock (#878): the database file on disk against what SQLiteDatabase reports.
## REQ-7 and REQ-9 of the Create Table window (#1627): the table made from a class.
## The dock is editor UI and not tested here. Same tests as scripts/cs/Test.cs.

const PATH := "user://sqlite_database_dock_checks.db"
const CREATE_SQL := "CREATE TABLE items (id INTEGER NOT NULL, kind TEXT NOT NULL DEFAULT 'sword', weight REAL DEFAULT 1.5, data BLOB, PRIMARY KEY (kind, id))"



class BaseItem extends Resource:
	@export var id: int
	@export var name: String


class Sword extends BaseItem:
	enum Kind { BLADE, AXE }
	@export var shop_id: int
	@export var kind: Kind
	@export var sharp: bool
	@export var pos: Vector2


func _run_tests() -> void:
	_remove()
	_test_create_table()
	_remove()
	_test_create_insert_retype_read()
	_remove()
	_test_own_properties()
	_test_save_into_class_table()


func _remove() -> void:
	DirAccess.remove_absolute(PATH)
	DirAccess.remove_absolute(PATH + "-journal")
	DirAccess.remove_absolute(PATH + "-wal")
	DirAccess.remove_absolute(PATH + "-shm")


func _file_contains(text: String) -> bool:
	# The file holds NUL bytes, so a String of the whole file would stop at the first one: compare as hex.
	return FileAccess.get_file_as_bytes(PATH).hex_encode().contains(text.to_utf8_buffer().hex_encode())


# O6: types, defaults, NOT NULL and a composite key: the CREATE TABLE text on disk is the text that was executed.
func _test_create_table() -> void:
	var db := SQLiteDatabase.new()
	expect_equal(db.open(PATH), OK, "O6: open a new database")
	expect_equal(db.execute(CREATE_SQL), OK, "O6: create the table")
	var stored := db.query("SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'items';")
	expect_equal(stored.size(), 1, "O6: sqlite_master holds the table")
	if stored.size() == 1:
		expect_equal(stored[0].sql, CREATE_SQL, "O6: the stored CREATE TABLE is exactly the executed text")
	var columns: Array[SQLiteColumn] = db.get_columns("items")
	expect_equal(columns.size(), 4, "O6: four columns")
	if columns.size() == 4:
		expect_equal(columns[0].declared_type, "INTEGER", "O6: id type")
		expect(columns[0].not_null, "O6: id is NOT NULL")
		expect_equal(columns[1].default_value, "'sword'", "O6: kind default")
		expect(columns[1].not_null, "O6: kind is NOT NULL")
		expect_equal(columns[2].declared_type, "REAL", "O6: weight type")
		expect_equal(columns[2].default_value, "1.5", "O6: weight default")
		expect(not columns[2].not_null, "O6: weight allows NULL")
		expect_equal(columns[3].affinity, SQLiteColumn.AFFINITY_BLOB, "O6: data is BLOB")
		expect_equal([columns[1].primary_key_index, columns[0].primary_key_index], [1, 2], "O6: composite key order is kind, id")
	db.close()
	var bytes := FileAccess.get_file_as_bytes(PATH)
	expect_equal(bytes.slice(0, 15).get_string_from_ascii(), "SQLite format 3", "O6: the file starts with the SQLite header")
	expect(_file_contains(CREATE_SQL), "O6: the CREATE TABLE text is in the file bytes")


# P4: create, insert, retype a column, read: the rows equal what a second connection reads from the file.
func _test_create_insert_retype_read() -> void:
	var db := SQLiteDatabase.new()
	expect_equal(db.open(PATH), OK, "P4: open a new database")
	expect_equal(db.execute("CREATE TABLE items (id INTEGER PRIMARY KEY, name TEXT NOT NULL, weight REAL)"), OK, "P4: create the table")
	expect_equal(db.begin_transaction(), OK, "P4: begin a transaction")
	for row in [[1, "bow", 1.5], [2, "axe", 4.0], [3, "staff", 2.25]]:
		expect_equal(db.execute("INSERT INTO items (id, name, weight) VALUES (?, ?, ?)", row), OK, "P4: insert %s" % row[1])
	expect_equal(db.commit(), OK, "P4: commit")
	expect_equal(db.get_row_count("items"), 3, "P4: three rows")
	# Retype weight REAL -> TEXT: SQLite cannot alter a type, so the table is rebuilt.
	expect_equal(db.begin_transaction(), OK, "P4: begin the retype")
	expect_equal(db.execute("CREATE TABLE items_new (id INTEGER PRIMARY KEY, name TEXT NOT NULL, weight TEXT)"), OK, "P4: create the new table")
	expect_equal(db.execute("INSERT INTO items_new SELECT id, name, CAST(weight AS TEXT) FROM items"), OK, "P4: copy the rows")
	expect_equal(db.execute("DROP TABLE items"), OK, "P4: drop the old table")
	expect_equal(db.execute("ALTER TABLE items_new RENAME TO items"), OK, "P4: rename the new table")
	expect_equal(db.commit(), OK, "P4: commit the retype")
	var live := db.query("SELECT id, name, weight FROM items ORDER BY id")
	db.close()

	var reader := SQLiteDatabase.new()
	expect_equal(reader.open(PATH, SQLiteDatabase.OPEN_MODE_READ_ONLY), OK, "P4: open the file again, read-only")
	var rows := reader.query("SELECT id, name, weight FROM items ORDER BY id")
	expect_equal(rows.size(), 3, "P4: the file holds three rows")
	expect_equal(JSON.stringify(rows), JSON.stringify(live), "P4: the rows read from the file equal the rows read before closing")
	if rows.size() == 3:
		expect_equal(rows[1].name, "axe", "P4: the second name")
		expect_equal(rows[2].weight, "2.25", "P4: the retyped value is text")
		expect_equal(rows[1].weight, "4.0", "P4: the retyped whole number is text")
	var columns: Array[SQLiteColumn] = reader.get_columns("items")
	expect_equal(columns[2].declared_type, "TEXT", "P4: the column type is TEXT after the retype")
	expect_equal(reader.get_table_names(), PackedStringArray(["items"]), "P4: only the rebuilt table is left")
	reader.close()
	expect(_file_contains("staff"), "P4: the row text is in the file bytes")


# The columns saving an empty list of swords makes: `name type`, sorted.
func _get_sword_columns(options: SQLiteOptions) -> Array[String]:
	var db := SQLiteDatabase.new()
	db.open(":memory:")
	var swords: Array[Sword] = []
	var result := SQLiteSerializer.try_serialize_to_table(db, "swords", swords, options)
	expect(result.is_ok(), "REQ-7: an empty list makes the table")
	var names: Array[String] = []
	for column: SQLiteColumn in db.get_columns("swords"):
		names.append("%s %s" % [column.name, column.declared_type])
	names.sort()
	db.close()
	return names


# REQ-7: all properties, or only those of the chosen class.
func _test_own_properties() -> void:
	var options := SQLiteOptions.create_from_project_settings()
	var own: Array[String] = ["kind TEXT enum", "pos.x REAL vector2", "pos.y REAL vector2", "sharp INTEGER bool", "shop_id INTEGER"]
	var all: Array[String] = ["id INTEGER", "kind TEXT enum", "name TEXT", "pos.x REAL vector2", "pos.y REAL vector2", "sharp INTEGER bool", "shop_id INTEGER"]
	expect_equal(_get_sword_columns(options), all, "REQ-7: with inherited properties")
	var selection := PropertySelection.new()
	selection.properties = PackedStringArray(["shop_id", "kind", "sharp", "pos"])
	options.mapping.selection = selection
	expect_equal(_get_sword_columns(options), own, "REQ-7: only the properties of Sword")


# REQ-9: an object saves into the unchanged table made from its class.
func _test_save_into_class_table() -> void:
	var db := SQLiteDatabase.new()
	db.open(":memory:")
	expect_equal(db.execute("CREATE TABLE swords (shop_id INTEGER, kind TEXT enum, sharp INTEGER bool, \"pos.x\" REAL vector2, \"pos.y\" REAL vector2, id INTEGER PRIMARY KEY NOT NULL, name TEXT);"), OK, "REQ-9: create the table")
	var sword := Sword.new()
	sword.id = 1
	sword.name = "Dawn"
	sword.kind = Sword.Kind.AXE
	sword.sharp = true
	sword.pos = Vector2(1, 2)
	var swords: Array[Sword] = [sword]
	var result := SQLiteSerializer.try_serialize_to_table(db, "swords", swords)
	expect(result.is_ok(), "REQ-9: saving gives no error")
	expect_equal(result.get_warnings().size(), 0, "REQ-9: saving gives no warning")
	expect_equal(db.get_column_count("swords"), 7, "REQ-9: no column is added")
	var rows := db.query("SELECT * FROM swords;")
	expect_equal(rows.size(), 1, "REQ-9: one row")
	if rows.size() == 1:
		expect_equal(rows[0]["kind"], "axe", "REQ-9: the enum is its name")
		expect_equal(rows[0]["sharp"], 1, "REQ-9: the bool is 1")
		expect_equal(rows[0]["pos.y"], 2.0, "REQ-9: the Vector2 is in two columns")
	db.close()
