extends FeatureTest
## Full API test of the INI module: INIOptions, INIReader, INIWriter, INISerializer, INIDeserializer. Same tests as scripts/cs/Test.cs.

const PATH := "user://ini_checks.ini"


func _run_tests() -> void:
	_test_data_file_resource()
	_test_data_file_cfg()
	_res_cleanup()
	_test_format_rules()
	_test_typed_round_trip()
	_test_nested_and_lists()
	_test_one_object_alone()
	_test_enums_colors_empty_values()
	_test_name_and_options()
	_test_errors()
	_test_files_and_layout()
	_test_reader_writer()
	await _test_requests()
	_cleanup()


func _make_item(id: int) -> IniItem:
	var item := IniItem.new()
	item.id = id
	item.rarity = IniItem.Rarity.RARE
	item.tags = PackedStringArray(["melee", "metal"])
	return item


func _item_type() -> Array[IniItem]:
	var proto: Array[IniItem] = []
	return proto


func _test_format_rules() -> void:
	var records: Array = [{"id": "first_blood", "tags": ["melee", "metal"], "reward": {"gold": 50}}, {"id": "survivor"}]
	var text := INISerializer.serialize(records)
	expect_equal(text, "[0]\nid=first_blood\ntags=melee,metal\n\n[0/reward]\ngold=50\n\n[1]\nid=survivor\n", "a list is numbered sections, a nested object a section path")
	expect(not text.contains("$type"), "no type marker is written")
	var back: Array = INIDeserializer.deserialize(text, null)
	expect_equal(back.size(), 2, "the file reads as two records")
	expect_equal(back[0].tags, "melee,metal", "without a type every value is text")
	expect_equal(back[0].reward.gold, "50", "a nested object reads as a dictionary")
	var alone := INISerializer.serialize({"name": "Ada", "position": {"x": 4, "y": 2}})
	expect_equal(alone, "name=Ada\nposition.x=4\nposition.y=2\n", "one record alone is the top keys, parts are dotted keys")
	var quoted := INISerializer.serialize({"a": "  padded ", "b": ";x", "c": "#c0c0c8ff", "d": "plain text"})
	expect(quoted.contains("a=\"  padded \"") and quoted.contains("b=\";x\"") and quoted.contains("d=plain text"), "text is quoted only where needed")
	var commented: Array = INIDeserializer.deserialize("; one\n# two\n[0]\n id = a \n", null)
	expect_equal(commented[0].id, "a", "comments are skipped and spaces around the equal sign are trimmed")


func _test_typed_round_trip() -> void:
	var items: Array[IniItem] = [_make_item(1), _make_item(2)]
	var text := INISerializer.serialize(items)
	expect(text.contains("[0]") and text.contains("[1]"), "typed objects are numbered sections")
	expect(not text.contains("$type") and not text.contains("$script"), "no type marker for objects")
	var back: Array = INIDeserializer.deserialize(text, _item_type())
	expect_equal(back.size(), 2, "the typed array reads back")
	expect_equal(back[1].id, 2, "an int variable reads from text")
	expect_equal(back[1].label, "torch", "a String variable reads back")
	expect_equal(back[1].grid_size, Vector2i(2, 3), "a value with parts reads back from dotted keys")
	expect_equal(back[1].tags, PackedStringArray(["melee", "metal"]), "a list of simple values reads back from one text")
	var target: Array[IniItem] = []
	expect_equal(INIDeserializer.deserialize_into(text, target), OK, "deserialize_into fills a typed array")
	expect_equal(target.size(), 2, "the target holds both records")


func _test_nested_and_lists() -> void:
	var quest := IniQuest.new()
	quest.id = "first_blood"
	quest.reward = IniReward.new()
	quest.reward.gold = 50
	for i in 2:
		var objective := IniObjective.new()
		objective.text = "kill %d" % i
		objective.count = i + 1
		quest.objectives.append(objective)
	var quests: Array[IniQuest] = [quest]
	var text := INISerializer.serialize(quests)
	expect(text.contains("[0/reward]\ngold=50"), "a nested object is [0/reward]")
	expect(text.contains("[0/objectives/0]") and text.contains("[0/objectives/1]"), "a list inside an object is numbered sections")
	var proto: Array[IniQuest] = []
	var back: Array = INIDeserializer.deserialize(text, proto)
	expect_equal(back.size(), 1, "the quest reads back")
	expect_equal(back[0].reward.gold, 50, "the nested object reads back")
	expect_equal(back[0].objectives.size(), 2, "the list reads back")
	expect_equal(back[0].objectives[1].count, 2, "an element of the list reads back")


func _test_one_object_alone() -> void:
	var text := INISerializer.serialize(_make_item(5))
	expect(not text.contains("[0]"), "one object alone has no section")
	expect(text.contains("id=5") and text.contains("grid_size.x=2"), "its variables are top keys, parts dotted")
	var item: IniItem = INIDeserializer.deserialize(text, IniItem)
	expect_equal(item.id, 5, "one object alone reads back")


func _test_enums_colors_empty_values() -> void:
	var text := INISerializer.serialize(_make_item(1))
	expect(text.contains("rarity=rare"), "an enum is written by name")
	expect(text.contains("tint=\"#ff8000ff\""), "a color is written as #rrggbbaa")
	var item: IniItem = INIDeserializer.deserialize(text, IniItem)
	expect_equal(item.rarity, IniItem.Rarity.RARE, "the enum name reads back")
	expect(item.tint.is_equal_approx(Color(1, 128.0 / 255.0, 0)), "the color reads back")
	var empty: IniItem = INIDeserializer.deserialize("id=3\nlabel=\ntags=\n", IniItem)
	expect_equal(empty.id, 3, "a value beside empty values reads")
	expect_equal(empty.label, "", "an empty text reads as an empty String")
	expect_equal(empty.tags.size(), 0, "an empty list reads as an empty list")
	var clash: IniItem = INIDeserializer.deserialize("value=9\n", IniItem)
	expect_equal(clash.value, 9, "a variable called value is a normal key")


func _test_name_and_options() -> void:
	var options := INIOptions.new()
	options.name = "items"
	var stats: Array = [{"id": "kills", "value": 3}, {"id": "deaths", "value": 1}]
	var text := INISerializer.serialize(stats, options)
	expect_equal(text, "[items/0]\nid=kills\nvalue=3\n\n[items/1]\nid=deaths\nvalue=1\n", "a name gives [items/0]")
	var back: Array = INIDeserializer.deserialize("[video]\nx=1\n\n" + text, null, options)
	expect_equal(back.size(), 2, "a read with a name takes exactly that list")
	expect_equal(back[0].value, "3", "the value reads as text without a type")
	options.blank_line = false
	expect(not INISerializer.serialize(stats, options).contains("\n\n"), "blank_line = false writes no empty line")
	expect(INIOptions.create_from_project_settings().blank_line, "the project setting data_files/ini/blank_line defaults to true")
	expect(INIOptions.new().mapping != null, "mapping is never null")


func _test_errors() -> void:
	var missing := INIDeserializer.try_deserialize("[items/0]\nid=a\n", null, _named("quests"))
	expect_equal(missing.get_error(), ERR_DOES_NOT_EXIST, "a name without sections fails with ERR_DOES_NOT_EXIST")
	var twice := INIDeserializer.try_deserialize("[0]\nid=a\n[0]\nid=b\n", null)
	expect_equal(twice.get_error(), ERR_INVALID_DATA, "a section twice fails with ERR_INVALID_DATA")
	expect_equal(twice.get_error_line(), 3, "the error has its line")
	expect(twice.get_value() == null, "an error carries no value")
	var orphan := INIDeserializer.try_deserialize("[0]\nid=a\n[1]\nid=b\n[0/reward]\ngold=1\n", null)
	expect_equal(orphan.get_error(), ERR_PARSE_ERROR, "a sub-section away from its record fails with ERR_PARSE_ERROR")
	var broken := INIDeserializer.try_deserialize("[0]\nno equal sign\n", null)
	expect_equal(broken.get_error_line(), 2, "a line without an equal sign fails with its line")
	var wrong_file := INIDeserializer.try_deserialize_from_file_into("user://ini_does_not_exist.ini", [])
	expect(not wrong_file.is_ok(), "a missing file fails")
	var bad_value := INIDeserializer.try_deserialize("id=abc\n", IniItem)
	expect(not bad_value.is_ok(), "a value that does not convert fails")
	expect_equal(bad_value.get_error_variable(), "id", "the error names the variable")
	var duplicate := INIDeserializer.try_deserialize("[0]\nid=a\nid=b\n", null)
	expect_equal(duplicate.get_warnings().size(), 1, "a key twice gives a warning")


func _named(name: String) -> INIOptions:
	var options := INIOptions.new()
	options.name = name
	return options


func _test_files_and_layout() -> void:
	var items: Array[IniItem] = [_make_item(7)]
	expect_equal(INISerializer.serialize_to_file(PATH, items), OK, "serialize_to_file writes the file")
	expect(not FileAccess.file_exists(PATH + ".tmp"), "the temp file is renamed")
	var layout_path := "user://ini_checks_data_layout.ini"
	expect(FileAccess.file_exists(layout_path), "the layout file is written next to the data")
	var layout_text := FileAccess.get_file_as_string(layout_path)
	expect(layout_text.contains("type=") and not layout_text.contains("value_type"), "the layout file keeps the column key type")
	var records: Array = INIDeserializer.deserialize_from_file(PATH, null)
	expect_equal(records[0].id, 7, "a read without a type is typed by the layout file")
	var typed: Array = INIDeserializer.deserialize_from_file(PATH, _item_type())
	expect_equal(typed[0].id, 7, "deserialize_from_file reads typed objects")
	var target: Array[IniItem] = []
	expect_equal(INIDeserializer.deserialize_from_file_into(PATH, target), OK, "deserialize_from_file_into fills the target")
	var result := INIDeserializer.try_deserialize_from_file_into(PATH, target)
	expect(result.is_ok(), "try_deserialize_from_file_into is ok")
	# A named write keeps the other sections.
	var file := FileAccess.open(PATH, FileAccess.WRITE)
	file.store_string("[video]\nfullscreen=true\n\n[items/0]\nid=old\n\n[audio]\nvolume=3\n")
	file.close()
	expect_equal(INISerializer.serialize_to_file(PATH, [{"id": "new"}], _named("items")), OK, "a named write succeeds")
	var kept := FileAccess.get_file_as_string(PATH)
	expect(kept.contains("[video]") and kept.contains("[audio]") and kept.contains("id=new") and not kept.contains("id=old"), "a named write replaces only its block")


func _test_reader_writer() -> void:
	var writer := INIWriter.open(PATH)
	expect_equal(writer.write_records([{"id": "a"}, {"id": "b"}, {"id": "c"}]), OK, "write_records writes")
	expect_equal(writer.close(), OK, "close renames the temp file")
	var reader := INIReader.open(PATH)
	expect(reader.is_open(), "the reader is open")
	expect_equal(reader.read_record().id, "a", "read_record returns the first record")
	expect_equal(reader.read_records(5).size(), 2, "read_records returns the rest")
	expect(reader.is_eof(), "is_eof after the last record")
	expect(reader.read_record() == null, "read_record returns null at the end")
	expect(reader.get_result().is_ok(), "the result is ok")
	expect(reader.get_line() > 0, "get_line counts lines")
	reader.close()
	var missing := INIReader.open("user://ini_does_not_exist.ini")
	expect(not missing.is_open(), "open of a missing file returns a reader that is not open")
	expect(missing.get_result().get_error() != OK, "and its result holds the error")


func _test_requests() -> void:
	var items: Array[IniItem] = [_make_item(3)]
	var save := INISerializer.request_serialize_to_file(PATH, items)
	await save.finished
	expect(save.get_result().is_ok(), "request_serialize_to_file writes the file")
	var target: Array[IniItem] = []
	var load_request := INIDeserializer.request_deserialize_from_file_into(PATH, target)
	await load_request.finished
	expect(load_request.get_result().is_ok(), "request_deserialize_from_file_into reads the file")
	expect_equal(target.size(), 1, "the target is filled on the main thread")


func _cleanup() -> void:
	for path in [PATH, "user://ini_checks_data_layout.ini"]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)


# ---- #879: the resource INI: text, read-only data, typed export, failing files
const FILE_DIR := "user://ini_file_resource"


func _res_write(file_name: String, text: String) -> String:
	DirAccess.make_dir_recursive_absolute(FILE_DIR)
	var path := FILE_DIR + "/" + file_name
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()
	return path


func _res_cleanup() -> void:
	for file_name in DirAccess.get_files_at(FILE_DIR):
		DirAccess.remove_absolute(FILE_DIR + "/" + file_name)
	DirAccess.remove_absolute(FILE_DIR)


func _test_data_file_resource() -> void:
	const SAMPLE := "; Game settings\nversion=1\n[video]\nwidth=800\nwindow.height=600\n[items/0]\nname=Axe\n[items/1]\nname=Bow\n"
	var path := _res_write("config.ini", SAMPLE)
	var loaded: INI = load(path)
	expect(loaded != null and loaded.get_class() == "INI", "load() of a .ini file gives a INI")
	expect_equal(loaded.get_text(), SAMPLE, "the text is kept with its comments")
	expect_equal(loaded.text, SAMPLE, "text is a property")
	expect_equal(loaded.get_error_line(), 0, "a valid file has no error line")
	expect(ClassDB.is_parent_class("INI", "TextFile"), "INI is a TextFile")
	var data: Dictionary = loaded.data
	expect_equal(data["version"], "1", "INI: a key before the first section is at the top")
	expect_equal(data["video"]["width"], "800", "INI: every value is a String")
	expect_equal(data["video"]["window"]["height"], "600", "INI: a dot in a key nests: window.height")
	expect_equal(typeof(data["items"]), TYPE_ARRAY, "INI: [items/0] and [items/1] become an Array")
	expect_equal(data["items"][1]["name"], "Bow", "INI: the second list entry")
	expect(data["video"].is_read_only(), "data is read-only at every level: a section")
	expect(data["items"].is_read_only(), "data is read-only at every level: a list")
	var before: Variant = loaded.data
	loaded.set("data", {})
	expect_equal(loaded.data, before, "data has no setter: assigning it changes nothing")
	var other_path := _res_write("other.toml", "a = 1\n")
	expect(load(other_path) as INI == null, "a field of type INI refuses a toml file: load() as INI is null")
	var holder: Resource = load("res://scripts/gd/IniHolder.gd").new()
	holder.config = loaded
	expect_equal(ResourceSaver.save(holder, FILE_DIR + "/holder.tres"), OK, "a resource with an @export var config: INI saves")
	var back: Resource = ResourceLoader.load(FILE_DIR + "/holder.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(back != null and back.config != null and back.config.get_class() == "INI", "the typed @export field loads as a INI")
	expect_equal(back.config.get_text(), SAMPLE, "the typed field has the text")
	var again: INI = INI.new()
	expect_equal(again.load(path), OK, "load(path) on a new INI reads the file")
	expect_equal(again.get_text(), SAMPLE, "the new INI has the text")
	var empty: INI = INI.new()
	expect_equal(empty.data, {}, "an empty INI has the empty value")
	expect_equal(empty.get_text(), "", "an empty INI has no text")
	var copy: INI = loaded.duplicate()
	expect_equal(copy.get_text(), SAMPLE, "duplicate() keeps the text")
	var save_path := FILE_DIR + "/saved.ini"
	expect_equal(loaded.save(save_path), OK, "save(path) writes the text")
	expect_equal(FileAccess.get_file_as_string(save_path), SAMPLE, "save() writes the text unchanged")
	var missing: INI = INI.new()
	expect(missing.load(FILE_DIR + "/missing.ini") != OK, "load() of a missing file returns an error")
	expect_equal(missing.get_text(), "", "text stays as it was after a missing file")
	var failing := [
		["size=1\nsize.x=2\n", 2],
		["[items/1]\nname=a\n", 1],
		["[res://a]\nk=1\n", 1],
		["a=1\n[x]\nlist=[1,\n  2]\n", 0],
	]
	for entry: Array in failing:
		var broken: INI = INI.new()
		broken.set_text(entry[0])
		var label := (entry[0] as String).c_escape()
		expect(not broken.get_error_message().is_empty(), "failing file %s: has an error message" % label)
		if entry[1] > 0:
			expect_equal(broken.get_error_line(), entry[1], "failing file %s: the error line" % label)
		else:
			expect(broken.get_error_line() > 0, "failing file %s: has an error line" % label)
		expect_equal(broken.data, {}, "failing file %s: data is the empty value" % label)
		expect_equal(broken.get_text(), entry[0], "failing file %s: the text is kept" % label)


func _test_data_file_cfg() -> void:
	# A .cfg loads as a TextFile; ConfigFile reads its values.
	var path := _res_write("game.cfg", "[player]\nname=\"Ann\"\nhp=100\n")
	var loaded: Resource = load(path)
	expect(loaded != null and loaded.get_class() == "TextFile", "load() of a .cfg with sections gives a TextFile")
	expect_equal((loaded as TextFile).get_text(), "[player]\nname=\"Ann\"\nhp=100\n", "the .cfg text is kept")
	var config := ConfigFile.new()
	expect_equal(config.load(path), OK, "ConfigFile reads the same file")
	expect_equal(config.get_value("player", "hp"), 100, "ConfigFile gives the int")
