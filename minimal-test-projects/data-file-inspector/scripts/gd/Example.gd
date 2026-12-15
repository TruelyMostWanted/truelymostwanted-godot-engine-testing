extends Node
## Minimal example of Data File Inspector: the snippets of the wiki guide, in order, one function per section.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Data-File-Inspector
## The view itself is editor UI: click a data file in the FileSystem dock (no code). scripts/gd/measure_inspector.gd
## measures it in the editor (File > Run in the script editor).


func _ready() -> void:
	# The same data from code
	_same_data_from_code()
	# A data check before the game starts
	_data_check()
	get_tree().quit()


func _same_data_from_code() -> void:
	var records: Array = CSVDeserializer.deserialize_from_file("res://data-file-inspector/resources/units.csv")
	print("%d rows, %d columns" % [records.size(), records[0].size()])
	print(records[0].keys())
	var enemies := load("res://data-file-inspector/resources/enemies.json") as JSON
	print(enemies.data["enemies"].size())


func _data_check() -> void:
	# The layout gives the columns and the value types; validate() checks the key column (name) for empty and repeated keys.
	var records: Array = CSVDeserializer.deserialize_from_file("res://data-file-inspector/resources/units.csv")
	var table := DataTable.create_from_records(records)
	table.layout = load("res://data-file-inspector/resources/units_schema.tres") as DataLayout
	table.key_column = &"name"
	var result: DataResult = table.validate()
	print("%d issues" % result.get_warnings().size())
	for warning in result.get_warnings():
		print(warning)
	var enemies := load("res://data-file-inspector/resources/enemies.json") as JSON
	for enemy: Dictionary in enemies.data["enemies"]:
		print(enemy["name"], " ", enemy["hp"])
