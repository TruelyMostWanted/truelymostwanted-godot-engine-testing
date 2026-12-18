extends FeatureTest
## Full API test of the YAML module: YAMLOptions, YAMLReader, YAMLWriter, YAMLSerializer, YAMLDeserializer. Same tests as scripts/cs/Test.cs.

const DIR := "user://yaml_checks"
const MAX_FRAMES := 600


func _run_tests() -> void:
	_test_data_file_resource()
	_res_cleanup()
	DirAccess.make_dir_recursive_absolute(DIR)
	_test_scalars()
	_test_reader()
	_test_documents()
	_test_refused()
	_test_round_trip()
	_test_one_object_and_values()
	_test_named_entry()
	_test_writer()
	_test_options()
	_test_layout_files()
	await _test_request()
	_cleanup()


func _write(path: String, text: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


func _read(path: String) -> String:
	return FileAccess.get_file_as_string(path)


func _items() -> Array[YamlItem]:
	return YamlItem.new().make_items()


func _test_scalars() -> void:
	var text := "a: true\nb: yes\nc: ~\nd: 0x1F\ne: 3.0\nf: 2001-12-14\ng: 'it''s'\nh: |\n  line1\n  line2\n"
	var record: Dictionary = YAMLDeserializer.deserialize(text)
	expect_equal(typeof(record.a), TYPE_BOOL, "only true and false are booleans")
	expect_equal(record.b, "yes", "yes is text")
	expect_equal(record.c, null, "~ is null")
	expect_equal(record.d, 31, "a hex number is an int")
	expect_equal(typeof(record.e), TYPE_FLOAT, "a number with a point is a float")
	expect_equal(record.f, "2001-12-14", "a date is text")
	expect_equal(record.g, "it's", "a single-quoted text")
	expect_equal(record.h, "line1\nline2\n", "a block text keeps its line breaks")


func _test_reader() -> void:
	var path := DIR + "/stream.yaml"
	_write(path, "- id: 1\n- id: 2\r\n- id: 3\n")
	var reader := YAMLReader.open(path)
	expect(reader.is_open(), "YAMLReader.open opens the file")
	var ids: Array[int] = []
	while not reader.is_eof():
		var record: Dictionary = reader.read_record()
		ids.append(record.id)
	expect_equal(ids, [1, 2, 3] as Array[int], "the reader gives the records in order")
	expect(reader.get_result().is_ok(), "no error after the last record")
	expect_equal(reader.read_record(), null, "read_record returns null at the end")
	reader.close()
	expect(not reader.is_open(), "close ends the reader")

	var again := YAMLReader.open(path)
	expect_equal(again.read_records(2).size(), 2, "read_records reads up to count records")
	again.close()

	var missing := YAMLReader.open(DIR + "/missing.yaml")
	expect(not missing.is_open(), "a failed open leaves the reader closed")
	expect_equal(missing.get_result().get_error(), ERR_FILE_NOT_FOUND, "the result holds the open error")
	expect(missing.is_eof(), "a failed reader is at its end")

	var anchors := DIR + "/anchors.yaml"
	_write(anchors, "base: &b {hp: 10, speed: 2}\nunit:\n  <<: *b\n  hp: 20\ncopy: *b\n")
	var anchor_reader := YAMLReader.open(anchors)
	var record: Dictionary = anchor_reader.read_record()
	expect_equal(record.unit.hp, 20, "an own key wins over a merge key")
	expect_equal(record.unit.speed, 2, "a merge key adds the anchored keys")
	expect_equal(record.copy.hp, 10, "an alias is a copy of the anchored value")
	anchor_reader.close()


func _test_documents() -> void:
	var path := DIR + "/documents.yaml"
	_write(path, "- 1\n---\n- 2\n")
	var reader := YAMLReader.open(path)
	expect_equal(reader.read_records(10).size(), 1, "only the first document is read")
	expect_equal(reader.get_result().get_warnings().size(), 1, "the reader says that more documents follow")
	reader.close()
	var all := YAMLReader.open(path)
	expect_equal(all.read_documents().size(), 2, "read_documents gives every document")
	expect(all.is_eof(), "the reader is at its end afterwards")
	all.close()
	var late := YAMLReader.open(path)
	late.read_record()
	expect_equal(late.read_documents().size(), 0, "read_documents after a read gives nothing")
	expect_equal(late.get_result().get_error(), ERR_UNAVAILABLE, "the result holds ERR_UNAVAILABLE")
	late.close()


func _test_refused() -> void:
	var indent := YAMLDeserializer.try_deserialize("a:\n  b: 1\n c: 2\n")
	expect(not indent.is_ok(), "a wrong indent is refused")
	expect_equal(indent.get_error(), ERR_PARSE_ERROR, "a wrong indent is a parse error")
	expect_equal(indent.get_error_line(), 3, "the error names the line")
	expect(indent.get_error_column() > 0, "the error names the column")
	expect_equal(indent.get_value(), null, "an error result has no value")
	var alias := YAMLDeserializer.try_deserialize("a: *nothing\n")
	expect_equal(alias.get_error(), ERR_PARSE_ERROR, "an unknown alias is a parse error")
	expect_equal(YAMLDeserializer.try_deserialize_from_file(DIR + "/none.yaml").get_error(), ERR_FILE_NOT_FOUND, "a missing file is ERR_FILE_NOT_FOUND")


func _test_round_trip() -> void:
	var path := DIR + "/items.yaml"
	var items := _items()
	expect_equal(YAMLSerializer.serialize_to_file(path, items), OK, "serialize_to_file writes the typed array")
	var text := _read(path)
	expect(not text.contains("$type"), "no type marker is written")
	expect(text.begins_with("- id: 1\n"), "records are written as a block sequence")
	var back: Array[YamlItem] = []
	expect_equal(YAMLDeserializer.deserialize_from_file_into(path, back), OK, "deserialize_from_file_into reads the typed array")
	expect_equal(back.size(), 2, "both records come back")
	expect_equal(back[0].id, 1, "the id")
	expect_equal(back[0].rarity, YamlItem.Rarity.RARE, "the enum")
	expect(back[0].tint.is_equal_approx(Color(1, 128.0 / 255.0, 0)), "the color, stored as 8-bit hex")
	expect_equal(back[0].tags, PackedStringArray(["melee", "metal"]), "the packed array")
	expect_equal(back[0].child.id, 10, "the nested object")
	expect_equal(back[1].label, "bow", "the second record")
	expect(back[1].child == null, "a null object stays null")

	var try_text := YAMLSerializer.try_serialize(items)
	expect(try_text.is_ok(), "try_serialize is ok")
	expect_equal(typeof(try_text.get_value()), TYPE_STRING, "try_serialize returns the text")
	expect(YAMLSerializer.try_serialize_to_file(path, items).is_ok(), "try_serialize_to_file is ok")
	var back_two: Array[YamlItem] = []
	expect(YAMLDeserializer.try_deserialize_from_file_into(path, back_two).is_ok(), "try_deserialize_from_file_into is ok")
	var back_three: Array[YamlItem] = []
	expect(YAMLDeserializer.try_deserialize_into(YAMLSerializer.serialize(items), back_three).is_ok(), "try_deserialize_into is ok")
	expect_equal(back_three.size(), 2, "the text form reads the typed array too")
	var plain: Array = YAMLDeserializer.deserialize_from_file(path)
	expect_equal(plain.size(), 2, "without a type the plain values come back")
	expect_equal(YAMLDeserializer.try_deserialize_from_file(path).get_value().size(), 2, "try_deserialize_from_file returns the plain values")
	var empty: Array[YamlItem] = []
	expect_equal(YAMLSerializer.serialize(empty), "[]\n", "an empty list is []")


func _test_one_object_and_values() -> void:
	var item := _items()[0]
	var text := YAMLSerializer.serialize(item)
	expect(not text.begins_with("-"), "one object is one mapping")
	var back: YamlItem = YAMLDeserializer.deserialize(text, YamlItem)
	expect_equal(back.id, 1, "deserialize builds the object from a script")
	var into := YamlItem.new()
	expect_equal(YAMLDeserializer.deserialize_into(text, into), OK, "deserialize_into fills an object")
	expect_equal(into.child.id, 10, "deserialize_into reads the nested object")
	var document := {"list": [[1, 2], [], {}], "text": "", "flag": true, "word": "yes", "number": "3"}
	var back_document: Dictionary = YAMLDeserializer.deserialize(YAMLSerializer.serialize(document))
	expect_equal(back_document, document, "nested lists, empty values and text that looks like other values round-trip")


func _test_named_entry() -> void:
	var path := DIR + "/named.yaml"
	_write(path, "# header\ntitle: Game # inline\n# the list\nitems:\n  - id: old\n# tail comment\nother:\n  a: 1\n")
	var options := YAMLOptions.new()
	options.name = "items"
	expect_equal(YAMLSerializer.serialize_to_file(path, _items(), options), OK, "a named write succeeds")
	var text := _read(path)
	expect(text.begins_with("# header\ntitle: Game # inline\n# the list\nitems:\n"), "the entries and comments before are kept")
	expect(text.contains("# tail comment\nother:\n  a: 1\n"), "the entry after is kept with its comment")
	expect(not text.contains("old"), "the named entry is replaced")
	var back: Array[YamlItem] = []
	expect_equal(YAMLDeserializer.deserialize_from_file_into(path, back, options), OK, "a named read takes that entry")
	expect_equal(back.size(), 2, "both records of the entry")
	var wrong := YAMLOptions.new()
	wrong.name = "nothing"
	expect_equal(YAMLDeserializer.try_deserialize_from_file(path, null, wrong).get_error(), ERR_DOES_NOT_EXIST, "a missing entry is ERR_DOES_NOT_EXIST")
	var reader := YAMLReader.open(path, options)
	expect_equal(reader.read_records(10).size(), 2, "YAMLReader takes the named entry")
	reader.close()
	var fresh := DIR + "/named_new.yaml"
	YAMLSerializer.serialize_to_file(fresh, _items(), options)
	expect(_read(fresh).begins_with("items:\n  - id: 1\n"), "a new file puts the list under the entry")


func _test_writer() -> void:
	var path := DIR + "/writer.yaml"
	var writer := YAMLWriter.open(path)
	expect_equal(writer.write_record({"id": "kills", "value": 3}), OK, "write_record")
	expect_equal(writer.write_records([{"id": "no", "tags": ["a"]}]), OK, "write_records")
	expect_equal(writer.close(), OK, "close finishes the file")
	expect_equal(_read(path), "- id: kills\n  value: 3\n- id: \"no\"\n  tags:\n    - a\n", "block style, and a text like a boolean is quoted")
	expect(not FileAccess.file_exists(path + ".tmp"), "the temp file is gone after close")
	var reader := YAMLReader.open(path)
	var record: Dictionary = reader.read_record()
	expect_equal(typeof(record.value), TYPE_INT, "value reads back as int")
	reader.close()
	_write(path, "a: [1\n")
	var bad := YAMLWriter.open(path, _named("a"))
	bad.write_record({"id": 1})
	expect_equal(bad.close(), ERR_INVALID_DATA, "a named write into invalid YAML is refused")
	expect_equal(_read(path), "a: [1\n", "the old file stays untouched")


func _named(entry: String) -> YAMLOptions:
	var options := YAMLOptions.new()
	options.name = entry
	return options


func _test_options() -> void:
	var options := YAMLOptions.new()
	expect_equal(options.indent_width, 2, "the default indent width is 2")
	expect_equal(options.quotes, YAMLOptions.QUOTE_STYLE_DOUBLE, "the default quote style is double")
	expect_equal(options.name, "", "the default name is empty")
	expect(options.layout == null, "the default layout is null")
	expect(not options.build_on_worker, "build_on_worker is off")
	expect(options.mapping != null, "mapping is never null")
	options.mapping = null
	expect(options.mapping != null, "setting mapping to null gives a fresh one")
	expect_equal(YAMLOptions.create_from_project_settings().indent_width, 2, "create_from_project_settings uses the project setting")
	options.indent_width = 4
	options.quotes = YAMLOptions.QUOTE_STYLE_SINGLE
	var text := YAMLSerializer.serialize({"a": "3", "b": "line\nbreak", "c": [1, 2]}, options)
	expect(text.contains("a: '3'\n"), "single quotes are applied")
	expect(text.contains("b: \"line\\nbreak\"\n"), "a text with a line break stays double-quoted")
	expect(text.contains("c:\n    - 1\n"), "the indent width is applied")

	options.name = "items"
	options.build_on_worker = true
	options.mapping.name_case = DataMapperOptions.NAME_CASE_CAMEL
	var path := DIR + "/options.tres"
	expect_equal(ResourceSaver.save(options, path), OK, "YAMLOptions saves as .tres")
	var loaded: YAMLOptions = load(path)
	expect_equal(loaded.indent_width, 4, "indent_width is saved")
	expect_equal(loaded.quotes, YAMLOptions.QUOTE_STYLE_SINGLE, "quotes is saved")
	expect_equal(loaded.name, "items", "name is saved")
	expect(loaded.build_on_worker, "build_on_worker is saved")
	expect_equal(loaded.mapping.name_case, DataMapperOptions.NAME_CASE_CAMEL, "the mapping sub-resource is saved")


func _test_layout_files() -> void:
	var id := DataLayoutColumn.new()
	id.name = "id"
	id.value_type = TYPE_STRING
	var grid := DataLayoutColumn.new()
	grid.name = "grid_size"
	grid.value_type = TYPE_VECTOR2I
	var columns: Array[DataLayoutColumn] = [id, grid]
	var layout := DataLayout.new()
	layout.columns = columns
	var path := DIR + "/stats.yaml"
	expect_equal(YAMLSerializer.get_layout_path(path), DIR + "/stats_data_layout.yaml", "the layout file sits next to the data")
	expect_equal(YAMLSerializer.get_layout_path(path, "objectives"), DIR + "/stats.objectives_data_layout.yaml", "one layout file per table")
	expect_equal(YAMLSerializer.save_layout(path, layout), OK, "save_layout writes the layout file")
	var text := _read(YAMLSerializer.get_layout_path(path))
	expect(text.contains("type: vector2i"), "the column key stays type")
	expect(not text.contains("value_type"), "value_type is not written")
	var loaded := YAMLDeserializer.load_layout(path)
	expect_equal(loaded.columns.size(), 2, "load_layout reads both columns")
	expect_equal(loaded.columns[1].value_type, TYPE_VECTOR2I, "type: vector2i loads into value_type")
	expect_equal(loaded.columns[1].name, &"grid_size", "the name")
	expect(YAMLSerializer.try_save_layout(path, layout, "objectives").is_ok(), "try_save_layout is ok")
	expect(YAMLDeserializer.try_load_layout(path, "objectives").is_ok(), "try_load_layout is ok")
	expect_equal(YAMLDeserializer.try_load_layout(DIR + "/none.yaml").get_error(), ERR_FILE_NOT_FOUND, "a missing layout file is ERR_FILE_NOT_FOUND")


func _wait(request: LoadRequest) -> void:
	var frames: int = 0
	await get_tree().process_frame
	while request.get_state() == LoadRequest.STATE_RUNNING and frames < MAX_FRAMES:
		await get_tree().process_frame
		frames += 1


func _test_request() -> void:
	var path := DIR + "/request.yaml"
	var write_request := YAMLSerializer.request_serialize_to_file(path, _items())
	await _wait(write_request)
	expect_equal(write_request.get_state(), LoadRequest.STATE_FINISHED, "request_serialize_to_file finishes")
	expect(write_request.get_result().is_ok(), "the write result is ok")
	var back: Array[YamlItem] = []
	var request := YAMLDeserializer.request_deserialize_from_file_into(path, back)
	await _wait(request)
	expect_equal(request.get_state(), LoadRequest.STATE_FINISHED, "request_deserialize_from_file_into finishes")
	expect(request.get_result().is_ok(), "the read result is ok")
	expect_equal(back.size(), 2, "the request filled the typed array")
	var missing: Array[YamlItem] = []
	var failed := YAMLDeserializer.request_deserialize_from_file_into(DIR + "/gone.yaml", missing)
	await _wait(failed)
	expect_equal(failed.get_state(), LoadRequest.STATE_FAILED, "a missing file fails the request")
	expect_equal(failed.get_result().get_error(), ERR_FILE_NOT_FOUND, "the result holds the error")


func _cleanup() -> void:
	var dir := DirAccess.open(DIR)
	for file in dir.get_files():
		dir.remove(file)
	DirAccess.remove_absolute(DIR)


# ---- #879: the resource YAML: text, read-only data, typed export, failing files
const FILE_DIR := "user://yaml_file_resource"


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
	const SAMPLE := "name: Axe\ntags:\n  - sharp\n  - metal\n---\nname: second\n"
	var path := _res_write("config.yaml", SAMPLE)
	var loaded: YAML = load(path)
	expect(loaded != null and loaded.get_class() == "YAML", "load() of a .yaml file gives a YAML")
	expect_equal(loaded.get_text(), SAMPLE, "the text is kept with its comments")
	expect_equal(loaded.text, SAMPLE, "text is a property")
	expect_equal(loaded.get_error_line(), 0, "a valid file has no error line")
	expect(ClassDB.is_parent_class("YAML", "TextFile"), "YAML is a TextFile")
	var data: Dictionary = loaded.data
	expect_equal(data["name"], "Axe", "YAML: data is the first document")
	expect_equal(data.size(), 2, "YAML: the second document is not in data")
	expect_equal(data["tags"], ["sharp", "metal"], "YAML: a list")
	expect(data["tags"].is_read_only(), "data is read-only at every level: a list")
	var before: Variant = loaded.data
	loaded.set("data", {})
	expect_equal(loaded.data, before, "data has no setter: assigning it changes nothing")
	var other_path := _res_write("other.ini", "a=1\n")
	expect(load(other_path) as YAML == null, "a field of type YAML refuses a ini file: load() as YAML is null")
	var holder: Resource = load("res://scripts/gd/YamlHolder.gd").new()
	holder.config = loaded
	expect_equal(ResourceSaver.save(holder, FILE_DIR + "/holder.tres"), OK, "a resource with an @export var config: YAML saves")
	var back: Resource = ResourceLoader.load(FILE_DIR + "/holder.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(back != null and back.config != null and back.config.get_class() == "YAML", "the typed @export field loads as a YAML")
	expect_equal(back.config.get_text(), SAMPLE, "the typed field has the text")
	var again: YAML = YAML.new()
	expect_equal(again.load(path), OK, "load(path) on a new YAML reads the file")
	expect_equal(again.get_text(), SAMPLE, "the new YAML has the text")
	var empty: YAML = YAML.new()
	expect_equal(empty.data, null, "an empty YAML has the empty value")
	expect_equal(empty.get_text(), "", "an empty YAML has no text")
	var copy: YAML = loaded.duplicate()
	expect_equal(copy.get_text(), SAMPLE, "duplicate() keeps the text")
	var save_path := FILE_DIR + "/saved.yaml"
	expect_equal(loaded.save(save_path), OK, "save(path) writes the text")
	expect_equal(FileAccess.get_file_as_string(save_path), SAMPLE, "save() writes the text unchanged")
	var missing: YAML = YAML.new()
	expect(missing.load(FILE_DIR + "/missing.yaml") != OK, "load() of a missing file returns an error")
	expect_equal(missing.get_text(), "", "text stays as it was after a missing file")
	var failing := [
		["a: 1\nb: [1, 2\n", 0],
		["a:\n\t- x\n", 0],
	]
	for entry: Array in failing:
		var broken: YAML = YAML.new()
		broken.set_text(entry[0])
		var label := (entry[0] as String).c_escape()
		expect(not broken.get_error_message().is_empty(), "failing file %s: has an error message" % label)
		if entry[1] > 0:
			expect_equal(broken.get_error_line(), entry[1], "failing file %s: the error line" % label)
		else:
			expect(broken.get_error_line() > 0, "failing file %s: has an error line" % label)
		expect_equal(broken.data, null, "failing file %s: data is the empty value" % label)
		expect_equal(broken.get_text(), entry[0], "failing file %s: the text is kept" % label)
