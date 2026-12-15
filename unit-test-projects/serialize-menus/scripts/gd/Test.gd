extends FeatureTest
## Cases S4 and D1 of the Serialize and Deserialize menus (#869): the file on disk equals the API result, the filled array equals the file.
## The menus themselves are editor UI and not tested here. Same tests as scripts/cs/Test.cs.

const DIR := "user://serialize_menus_checks"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	for format in _formats():
		_test_format(format)
	_test_nested_dictionary()
	_test_ini_dictionary_with_list()
	_test_binary_layout_target()
	_test_sqlite_target()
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


func _test_ini_dictionary_with_list() -> void:
	var value := {"weapons": [{"id": 1, "name": "bow"}, {"id": 2, "name": "axe"}]}
	var path := DIR + "/nested.ini"
	expect_equal(INISerializer.serialize_to_file(path, value), OK, "INI Dictionary with a list: write")
	expect_equal(_read(path), INISerializer.serialize(value), "INI Dictionary with a list: the file equals the serialize() result")
	var back: Variant = INIDeserializer.deserialize_from_file(path, null)
	expect(back is Dictionary and back.has("weapons"), "INI Dictionary with a list: the key comes back")
	if back is Dictionary and back.has("weapons"):
		expect_equal(back.weapons.size(), 2, "INI Dictionary with a list: the list comes back")
		expect_equal(back.weapons[1].name, "axe", "INI Dictionary with a list: the inner value")


func _binary_layout() -> BinaryLayout:
	var layout := BinaryLayout.create_from_class(MenuRecord)
	layout.set_text_size("label", 16)
	return layout


func _dictionary_layout() -> BinaryLayout:
	var layout := BinaryLayout.new()
	layout.add_field("id", BinaryLayout.FIELD_INT32)
	layout.add_field("label", BinaryLayout.FIELD_TEXT, 16)
	layout.add_field("price", BinaryLayout.FIELD_FLOAT64)
	return layout


# S13: Binary Layout as the Serialize As target (the dialog calls these functions with the picked layout).
func _test_binary_layout_target() -> void:
	var layout := _binary_layout()
	var items: Array[MenuRecord] = MenuRecord.new().make_items()
	var path := DIR + "/records.bin"
	expect_equal(BinaryRecordSerializer.serialize_to_file(path, items, layout), OK, "Binary Layout: write the array of 3 records")
	var bytes := FileAccess.get_file_as_bytes(path)
	expect_equal(bytes.size(), 3 * layout.get_record_size(), "Binary Layout: 3 records of the layout size")
	expect_equal(BinaryRecordSerializer.serialize(items, layout), bytes, "Binary Layout: the file equals the serialize() result")
	var back: Array[MenuRecord] = MenuRecord.new().make_typed_array()
	expect_equal(BinaryRecordDeserializer.deserialize_from_file_into(path, back, layout), OK, "Binary Layout: read the file into a typed array")
	expect_equal(back.size(), 3, "Binary Layout: all 3 records come back")
	if back.size() == 3:
		expect_equal([back[0].id, back[1].id, back[2].id], [1, 2, 3], "Binary Layout: the ids")
		expect_equal(back[2].label, "item3", "Binary Layout: the label")
		expect(is_equal_approx(back[1].price, 3.0), "Binary Layout: the price")
	var one := {"id": 7, "label": "dict", "price": 2.5}
	var dict_layout := _dictionary_layout()
	var dict_result := BinaryRecordSerializer.try_serialize(one, dict_layout)
	expect(dict_result.is_ok(), "Binary Layout: a Dictionary is written (%s)" % dict_result.get_error_message())
	var node := MenuNode.new()
	node.id = 9
	var node_layout := BinaryLayout.create_from_class(MenuNode)
	node_layout.set_text_size("label", 16)
	var node_result := BinaryRecordSerializer.try_serialize(node, node_layout)
	expect(node_result.is_ok(), "Binary Layout: a node is written (%s)" % node_result.get_error_message())
	node.free()
	var single := MenuRecord.new()
	single.id = 5
	var single_result := BinaryRecordSerializer.try_serialize(single, layout)
	expect(single_result.is_ok(), "Binary Layout: a Resource is written (%s)" % single_result.get_error_message())
	var none_result := BinaryRecordSerializer.try_serialize(items, null)
	expect(not none_result.is_ok(), "Binary Layout: no layout is an error, not a write")


# Q1, Q6, Q7: SQLite as the Serialize As target (Create New Table).
func _test_sqlite_target() -> void:
	var db_path := DIR + "/menus.db"
	var db := SQLiteDatabase.new()
	expect_equal(db.open(db_path), OK, "SQLite: open a new database")
	var options := SQLiteOptions.new()
	options.key = "id"
	var items: Array[MenuRecord] = MenuRecord.new().make_items()
	expect_equal(SQLiteSerializer.serialize_to_table(db, "records", items, options), OK, "SQLite: Create New Table from Array[MenuRecord]")
	expect_equal(db.get_row_count("records"), 3, "SQLite: one row per record")
	var names: PackedStringArray = []
	for column: SQLiteColumn in db.get_columns("records"):
		names.append(column.name)
	expect_equal(names, PackedStringArray(["id", "label", "price"]), "SQLite: the columns come from the class")
	var back: Array[MenuRecord] = MenuRecord.new().make_typed_array()
	expect_equal(SQLiteDeserializer.deserialize_table_into(db, "records", back, options), OK, "SQLite: read the table back")
	expect_equal(back.size(), 3, "SQLite: 3 records come back")
	if back.size() == 3:
		expect_equal(back[2].label, "item3", "SQLite: the label")
	# Q6: Resource, Dictionary and node.
	var single := MenuRecord.new()
	single.id = 5
	expect_equal(SQLiteSerializer.serialize_to_table(db, "one_resource", single, options), OK, "SQLite: a Resource is a one-row table")
	expect_equal(db.get_row_count("one_resource"), 1, "SQLite: the Resource row")
	var dictionary := [{"id": 1, "label": "a", "price": 1.5}, {"id": 2, "label": "b", "price": 2.5}]
	expect_equal(SQLiteSerializer.serialize_to_table(db, "from_dictionaries", dictionary, options), OK, "SQLite: an Array of Dictionaries")
	expect_equal(db.get_row_count("from_dictionaries"), 2, "SQLite: one row per Dictionary")
	var node := MenuNode.new()
	expect_equal(SQLiteSerializer.serialize_to_table(db, "one_node", node, options), OK, "SQLite: a node is a one-row table")
	expect_equal(db.get_row_count("one_node"), 1, "SQLite: the node row")
	node.free()
	# Q7: a read-only database gives an error and no partial rows.
	db.close()
	expect_equal(db.open(db_path, SQLiteDatabase.OPEN_MODE_READ_ONLY), OK, "SQLite: open read-only")
	expect_equal(SQLiteSerializer.try_serialize_to_table(db, "late", items, options).get_error(), ERR_FILE_CANT_WRITE, "SQLite: a read-only database is an error")
	db.close()
	expect_equal(db.open(db_path), OK, "SQLite: reopen for writing")
	expect(not db.get_table_names().has("late"), "SQLite: the failed write left no table")
	expect_equal(db.get_row_count("records"), 3, "SQLite: the failed write left the rows alone")
	db.close()


func _cleanup() -> void:
	var dir := DirAccess.open(DIR)
	for file in dir.get_files():
		dir.remove(file)
	DirAccess.remove_absolute(DIR)
