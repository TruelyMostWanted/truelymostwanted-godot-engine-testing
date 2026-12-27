extends FeatureTest
## INI section tables (engine #728): a section prefix of an INI file is a table of its own, read and written as one block of INIOptions.name.
## Same tests as scripts/cs/Test.cs.
## Ported to #879: DataTable.load/save of INI files and comment-keeping saves are gone (a DataTable is saved as .tres or .res only);
## the table names are the keys of INIDeserializer.deserialize_from_file() without a type.

const ROOT := "user://ini-section-tables/gd/"
const AUDIO := "; audio\n[Audiobus/Master]\nvolume_db=0.0\n\n[Audiobus/Music]\nvolume_db=-6.0\nmuted=true\n\n[Window]\nwidth=1280\n"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(ROOT)
	_test_example()
	_test_table_names()
	_test_one_section()
	_test_list()
	_test_typed_by_name()
	_test_write_one_table()
	DirAccess.remove_absolute(ROOT + "audio.ini")
	DirAccess.remove_absolute(ROOT + "items.ini")


func _write_audio() -> String:
	var path := ROOT + "audio.ini"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(AUDIO)
	file.close()
	return path


func _test_example() -> void:
	var path := _write_audio()
	var data: Dictionary = INIDeserializer.deserialize_from_file(path, null)
	expect(data.has("Audiobus"), "the section prefix Audiobus is a key")
	expect_equal(data["Audiobus"]["Music"]["volume_db"], "-6.0", "a nested section reads its value as text without a type")
	expect_equal(data["Audiobus"]["Music"]["muted"], "true", "a bool stays text without a type")


func _test_table_names() -> void:
	var path := _write_audio()
	var data: Dictionary = INIDeserializer.deserialize_from_file(path, null)
	expect_equal(Array(data.keys()), ["Audiobus", "Window"], "the table names are the keys in file order")


func _test_one_section() -> void:
	var path := _write_audio()
	var data: Dictionary = INIDeserializer.deserialize_from_file(path, null)
	expect_equal(data["Window"].size(), 1, "a section without a sub-section is one table with one key")
	expect_equal(data["Window"]["width"], "1280", "an int value reads as text without a type")


func _test_list() -> void:
	var path := ROOT + "items.ini"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("[Items/0]\nname=Sword\n\n[Items/1]\nname=Shield\n")
	file.close()
	var options := INIOptions.new()
	options.name = "Items"
	var items: Array = INIDeserializer.deserialize_from_file(path, null, options)
	expect_equal(items.size(), 2, "the list Items has two records")
	expect_equal(items[1]["name"], "Shield", "the records keep their order")


func _test_typed_by_name() -> void:
	## A read by name types the records of that section: the layout describes one record, the labels are dropped.
	var path := _write_audio()
	var layout := DataLayout.new()
	var volume := DataLayoutColumn.new()
	volume.name = &"volume_db"
	volume.value_type = TYPE_FLOAT
	var muted := DataLayoutColumn.new()
	muted.name = &"muted"
	muted.value_type = TYPE_BOOL
	layout.columns = [volume, muted] as Array[DataLayoutColumn]
	var options := INIOptions.new()
	options.name = "Audiobus"
	options.layout = layout
	var records: Array = INIDeserializer.deserialize_from_file(path, null, options)
	expect_equal(records.size(), 2, "typed by name: two records in file order")
	expect_equal(typeof(records[0]["volume_db"]), TYPE_FLOAT, "typed by name: volume_db is a float")
	expect_equal(records[0]["volume_db"], 0.0, "typed by name: the first record is Master")
	expect_equal(records[1]["volume_db"], -6.0, "typed by name: the second record is Music")
	expect_equal(typeof(records[1]["muted"]), TYPE_BOOL, "typed by name: muted is a bool")
	expect_equal(records[1]["muted"], true, "typed by name: muted is true")


func _test_write_one_table() -> void:
	## A write with a list name replaces only that block: the table Window stays in the file.
	var path := ROOT + "items.ini"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("[Window]\nwidth=1280\n\n[Items/0]\nname=Sword\n\n[Items/1]\nname=Shield\n")
	file.close()
	var options := INIOptions.new()
	options.name = "Items"
	var items: Array = INIDeserializer.deserialize_from_file(path, null, options)
	items[1]["name"] = "Axe"
	INISerializer.serialize_to_file(path, items, options)
	var text := FileAccess.get_file_as_string(path)
	expect(text.contains("[Window]\nwidth=1280\n"), "the other table Window stays in the file")
	var again: Array = INIDeserializer.deserialize_from_file(path, null, options)
	expect_equal(again[1]["name"], "Axe", "the written value reads back")
	expect_equal(INIDeserializer.deserialize_from_file(path, null).has("Window"), true, "the table Window is still read")
