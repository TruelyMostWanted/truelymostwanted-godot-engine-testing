extends FeatureTest
## Cases S4 and D1 of the Serialize and Deserialize menus (#869): the file on disk equals the API result, the filled array equals the file.
## The menus themselves are editor UI and not tested here. Same tests as scripts/cs/Test.cs.

const DIR := "user://serialize_menus_checks"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	for format in _formats():
		_test_format(format)
	_test_nested_dictionary()
	_cleanup()


func _formats() -> Array[Dictionary]:
	return [
		{"name": "JSON", "ext": "json",
			"write": func(path: String, value: Variant) -> Error: return JSONSerializer.serialize_to_file(path, value),
			"text": func(value: Variant) -> String: return JSONSerializer.serialize(value),
			"read_into": func(path: String, target: Variant) -> Error: return JSONDeserializer.deserialize_from_file_into(path, target),
			"preview": func(path: String, count: int) -> Array: return _preview(JSONReader.open(path), count)},
		{"name": "YAML", "ext": "yaml",
			"write": func(path: String, value: Variant) -> Error: return YAMLSerializer.serialize_to_file(path, value),
			"text": func(value: Variant) -> String: return YAMLSerializer.serialize(value),
			"read_into": func(path: String, target: Variant) -> Error: return YAMLDeserializer.deserialize_from_file_into(path, target),
			"preview": func(path: String, count: int) -> Array: return _preview(YAMLReader.open(path), count)},
		{"name": "TOML", "ext": "toml",
			"write": func(path: String, value: Variant) -> Error: return TOMLSerializer.serialize_to_file(path, value),
			"text": func(value: Variant) -> String: return TOMLSerializer.serialize(value),
			"read_into": func(path: String, target: Variant) -> Error: return TOMLDeserializer.deserialize_from_file_into(path, target),
			"preview": func(path: String, count: int) -> Array: return _preview(TOMLReader.open(path), count)},
		{"name": "XML", "ext": "xml",
			"write": func(path: String, value: Variant) -> Error: return XMLSerializer.serialize_to_file(path, value),
			"text": func(value: Variant) -> String: return XMLSerializer.serialize(value),
			"read_into": func(path: String, target: Variant) -> Error: return XMLDeserializer.deserialize_from_file_into(path, target),
			"preview": func(path: String, count: int) -> Array: return _preview(XMLReader.open(path), count)},
		{"name": "INI", "ext": "ini",
			"write": func(path: String, value: Variant) -> Error: return INISerializer.serialize_to_file(path, value),
			"text": func(value: Variant) -> String: return INISerializer.serialize(value),
			"read_into": func(path: String, target: Variant) -> Error: return INIDeserializer.deserialize_from_file_into(path, target),
			"preview": func(path: String, count: int) -> Array: return _preview(INIReader.open(path), count)},
		{"name": "CSV", "ext": "csv",
			"write": func(path: String, value: Variant) -> Error: return CSVSerializer.serialize_to_file(path, value),
			"text": func(value: Variant) -> String: return CSVSerializer.serialize(value),
			"read_into": func(path: String, target: Variant) -> Error: return CSVDeserializer.deserialize_from_file_into(path, target),
			"preview": func(path: String, count: int) -> Array: return _preview(CSVReader.open(path), count)},
	]


func _preview(reader: Object, count: int) -> Array:
	var records: Array = reader.read_records(count)
	reader.close()
	return records


func _read(path: String) -> String:
	return FileAccess.get_file_as_string(path)


func _test_format(format: Dictionary) -> void:
	var name: String = format.name
	var path := "%s/records.%s" % [DIR, format.ext]
	var items: Array[MenuRecord] = MenuRecord.new().make_items()
	# S4: the file on disk equals the API result (the file is named records: the entry name is the file name).
	expect_equal(format.write.call(path, items), OK, "%s: write the array of 3 records" % name)
	var text := _read(path)
	expect(not text.is_empty(), "%s: the file is not empty" % name)
	expect_equal(text, format.text.call(items), "%s: the file equals the serialize() result" % name)
	expect(not text.contains("$type"), "%s: no type marker is written" % name)
	# D1: the filled array equals the file.
	var back: Array[MenuRecord] = MenuRecord.new().make_typed_array()
	expect_equal(format.read_into.call(path, back), OK, "%s: read the file into a typed array" % name)
	expect_equal(back.size(), 3, "%s: all 3 records come back" % name)
	if back.size() == 3:
		expect_equal([back[0].id, back[1].id, back[2].id], [1, 2, 3], "%s: the ids" % name)
		expect_equal(back[2].label, "item3", "%s: the label" % name)
		expect(is_equal_approx(back[1].price, 3.0), "%s: the price" % name)
	var preview: Array = format.preview.call(path, 3)
	expect_equal(preview.size(), 3, "%s: the preview reads the first 3 records" % name)
	if preview.size() == 3 and back.size() == 3:
		expect_equal(str(preview[0].get("id")), str(back[0].id), "%s: the preview record 1 equals the filled array" % name)
		expect_equal(str(preview[2].get("label")), back[2].label, "%s: the preview record 3 equals the filled array" % name)
	expect_equal(format.preview.call(path, 2).size(), 2, "%s: a preview of 2 stops after 2 records" % name)


func _test_nested_dictionary() -> void:
	var value := {"weapons": [{"id": 1, "name": "bow"}, {"id": 2, "name": "axe"}]}
	var path := DIR + "/nested.json"
	expect_equal(JSONSerializer.serialize_to_file(path, value), OK, "nested Dictionary: JSON write")
	expect_equal(_read(path), JSONSerializer.serialize(value), "nested Dictionary: the file equals the serialize() result")
	var back: Variant = JSONDeserializer.deserialize_from_file(path)
	expect_equal(back.weapons.size(), 2, "nested Dictionary: the list comes back")
	expect_equal(back.weapons[1].name, "axe", "nested Dictionary: the inner value")


func _cleanup() -> void:
	var dir := DirAccess.open(DIR)
	for file in dir.get_files():
		dir.remove(file)
	DirAccess.remove_absolute(DIR)
