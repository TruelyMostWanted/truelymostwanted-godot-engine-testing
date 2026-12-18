extends Node
## Minimal example of the Database dock and the Dataset dock: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Database-Dock

const SHOP := "res://data-docks/resources/shop.db"
const SAVE := "user://shop_save.db"


func _ready() -> void:
	_database_dock()
	_dataset_dock()
	get_tree().quit()


func _database_dock() -> void:
	# Read the rows you edited in the dock.
	var shop := SQLiteDatabase.new()
	shop.open(SHOP, SQLiteDatabase.OPEN_MODE_READ_ONLY)
	print(shop.query("SELECT name, price FROM items ORDER BY id;"))

	# Read a view.
	print(shop.query("SELECT name FROM cheap_items ORDER BY name;"))
	shop.close()

	# Write like Save: all edits in one transaction.
	DirAccess.copy_absolute(SHOP, SAVE)
	var save := SQLiteDatabase.new()
	save.open(SAVE)
	save.begin_transaction()
	save.execute("UPDATE items SET price = ? WHERE id = ?;", [0.75, 1])
	save.execute("INSERT INTO items (name) VALUES (?);", ["Bread"])
	if save.commit() != OK:
		save.rollback()
	print(save.query("SELECT name, price FROM items ORDER BY id;"))
	save.close()
	DirAccess.remove_absolute(SAVE)


func _dataset_dock() -> void:
	# Insert a column and write a block of cells: change a copy of data, then write the text again.
	var csv := CSV.new()
	csv.text = "name,hp\nknight,100\narcher,80\n"
	var lines: Array = csv.data.duplicate(true)
	for line: Dictionary in lines:
		line["speed"] = "1.0"
	lines[0]["speed"] = "120"
	csv.text = CSVSerializer.serialize(lines)
	print(csv.data[0].keys())
	print(csv.data[0]["speed"])

	# A JSON array of dictionaries is one row per dictionary.
	var json := JSON.new()
	json.parse("[{\"name\": \"knight\", \"hp\": 100}]", true)
	var rows: Array = json.data
	print(rows.size())
	print(json.get_parsed_text())
