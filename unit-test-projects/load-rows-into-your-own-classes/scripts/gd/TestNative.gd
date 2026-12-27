extends FeatureTest
## Tests of rows loaded into a native C++ class: ShopItemNative from the GDExtension in native/ (build steps: native/README.md).
## Base of scripts/gd/Test.gd, which calls _run_native_tests(); every name has a native prefix so that Test.gd overrides nothing.
## The array is typed at runtime, so that no other check parses a missing class when the extension is not built.

const NATIVE_FORMATS: Array[String] = ["csv", "json", "ini", "xml", "yaml", "toml", "tres"]
const NATIVE_CLASS := &"ShopItemNative"


## Writes the items in the format of the extension: the serializer of the format, or a table saved as .tres.
func _save_items(items: Array, path: String) -> int:
	match path.get_extension():
		"csv": return CSVSerializer.serialize_to_file(path, items)
		"json": return JSONSerializer.serialize_to_file(path, items)
		"ini": return INISerializer.serialize_to_file(path, items)
		"xml": return XMLSerializer.serialize_to_file(path, items)
		"yaml": return YAMLSerializer.serialize_to_file(path, items)
		"toml": return TOMLSerializer.serialize_to_file(path, items)
		"tres": return ResourceSaver.save(DataTable.create_from_array(items), path)
	return ERR_FILE_UNRECOGNIZED


## Reads the file into the typed array with the deserializer of the format.
func _load_items(path: String, target: Array) -> int:
	match path.get_extension():
		"csv": return CSVDeserializer.deserialize_from_file_into(path, target)
		"json": return JSONDeserializer.deserialize_from_file_into(path, target)
		"ini": return INIDeserializer.deserialize_from_file_into(path, target)
		"xml": return XMLDeserializer.deserialize_from_file_into(path, target)
		"yaml": return YAMLDeserializer.deserialize_from_file_into(path, target)
		"toml": return TOMLDeserializer.deserialize_from_file_into(path, target)
		"tres":
			var table := ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) as DataTable
			return table.fill_array(target) if table != null else ERR_FILE_CANT_OPEN
	return ERR_FILE_UNRECOGNIZED


func _open_record_reader(path: String) -> Object:
	match path.get_extension():
		"ini": return INIReader.open(path)
		"xml": return XMLReader.open(path)
		"yaml": return YAMLReader.open(path)
		"toml": return TOMLReader.open(path)
	return null


func _run_native_tests() -> void:
	if not expect(ClassDB.class_exists(NATIVE_CLASS), "ShopItemNative is registered (run native/build.ps1 first)"):
		return
	_native_test_formats()
	_native_test_each_into()
	_native_test_enum_names()
	_native_test_setter()
	_native_test_columns()
	_native_test_empty()
	_native_test_errors()
	_native_test_load_rows()
	_native_test_keys()


func _native_new_array() -> Array:
	return Array([], TYPE_OBJECT, NATIVE_CLASS, null)


func _native_make_items() -> Array:
	var items := _native_new_array()
	for number in [1, 2, 3]:
		var item: Object = ClassDB.instantiate(NATIVE_CLASS)
		item.id = number
		item.item_name = ["Sword", "Plate", "Elixir"][number - 1]
		item.description = "A, \"quoted\" item"
		item.item_level = number * 2
		item.buy_price = 100 + number
		item.sell_price = 50 + number
		item.required_level = number
		item.item_type = number - 1
		item.rarity = number
		item.max_stack_size = 99
		item.tradable = number % 2 == 1
		item.weight = 1.25 * number
		items.append(item)
	return items


func _native_write_text(path: String, text: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


func _native_test_formats() -> void:
	var items := _native_make_items()
	for format in NATIVE_FORMATS:
		var path := "user://native_rows." + format
		expect_equal(_save_items(items, path), OK, "%s: save" % format)
		var loaded := _native_new_array()
		expect_equal(_load_items(path, loaded), OK, "%s: load" % format)
		expect_equal(loaded.size(), 3, "%s: row count" % format)
		for i in loaded.size():
			for property in ["id", "item_name", "description", "item_level", "buy_price", "sell_price", "required_level", "item_type", "rarity", "max_stack_size", "tradable", "weight"]:
				expect_equal(loaded[i].get(property), items[i].get(property), "%s: %s of row %d" % [format, property, i])
		DirAccess.remove_absolute(path)


func _native_test_each_into() -> void:
	var items := _native_make_items()
	var layout := DataLayout.create_from_array(items)
	for format: String in NATIVE_FORMATS:
		if format == "tres":
			continue # A resource is loaded whole, no reader opens it.
		var path := "user://native_rows_each." + format
		expect_equal(_save_items(items, path), OK, "%s: each: save" % format)
		var flyweight: Object = ClassDB.instantiate(NATIVE_CLASS)
		var names: Array[String] = []
		var same_object := true
		if format in ["ini", "xml", "yaml", "toml"]:
			# One record after the other from the reader of the format into the same object.
			var record_reader := _open_record_reader(path)
			expect(record_reader.is_open(), "%s: each: open" % format)
			while not record_reader.is_eof():
				var record = record_reader.read_record()
				if record == null:
					break
				expect_equal(DataMapper.from_values_into(record, flyweight), OK, "%s: each: record into the class" % format)
				names.append(flyweight.item_name)
			expect_equal(names, ["Sword", "Plate", "Elixir"] as Array[String], "%s: each: names" % format)
			expect(record_reader.is_eof(), "%s: each: at the end" % format)
		else:
			var reader := DataTableReader.new()
			expect_equal(reader.open(path, layout), OK, "%s: each: open" % format)
			var same_box := [true]
			reader.read_each_into(flyweight, func(item: Object) -> bool:
				same_box[0] = same_box[0] and item == flyweight
				names.append(item.item_name)
				return false)
			same_object = same_box[0]
			expect_equal(names, ["Sword", "Plate", "Elixir"] as Array[String], "%s: each: names" % format)
			expect(same_object, "%s: each: one object for every row" % format)
			expect(reader.is_eof(), "%s: each: at the end" % format)
		DirAccess.remove_absolute(path)


func _native_test_enum_names() -> void:
	var path := "user://native_rows_enums.csv"
	_native_write_text(path, "id,item_type,rarity\n1,ARMOR,rare\n2,potion,Epic\n3,2,3\n")
	var loaded := _native_new_array()
	expect_equal(CSVDeserializer.deserialize_from_file_into(path, loaded), OK, "enums: load")
	expect_equal(loaded[0].item_type, ClassDB.class_get_integer_constant(NATIVE_CLASS, "ARMOR"), "enum by name in capitals")
	expect_equal(loaded[0].rarity, ClassDB.class_get_integer_constant(NATIVE_CLASS, "RARE"), "enum by name in lower case")
	expect_equal(loaded[1].item_type, ClassDB.class_get_integer_constant(NATIVE_CLASS, "POTION"), "enum by name in lower case, second row")
	expect_equal(loaded[1].rarity, ClassDB.class_get_integer_constant(NATIVE_CLASS, "EPIC"), "enum by name in capitalized case")
	expect_equal(loaded[2].item_type, 2, "enum by number")
	DirAccess.remove_absolute(path)


func _native_test_setter() -> void:
	var path := "user://native_rows_setter.csv"
	_native_write_text(path, "item_level\n5\n500\n")
	var loaded := _native_new_array()
	expect_equal(CSVDeserializer.deserialize_from_file_into(path, loaded), OK, "setter: load")
	expect_equal(loaded[0].item_level, 5, "the C++ setter keeps a value in range")
	expect_equal(loaded[1].item_level, 99, "the C++ setter limits the value")
	DirAccess.remove_absolute(path)


func _native_test_columns() -> void:
	var path := "user://native_rows_columns.csv"
	_native_write_text(path, "id,item_name,color\n7,Axe,red\n")
	var loaded := _native_new_array()
	var result := CSVDeserializer.try_deserialize_from_file_into(path, loaded)
	expect(result.is_ok(), "columns: load")
	expect_equal(loaded[0].id, 7, "columns: id")
	expect_equal(loaded[0].weight, 0.5, "a missing column keeps the C++ default")
	expect_equal(result.get_warnings().size(), 11, "one extra and ten missing columns are warnings")
	DirAccess.remove_absolute(path)


func _native_test_empty() -> void:
	var path := "user://native_rows_empty.csv"
	_native_write_text(path, "")
	var loaded := _native_make_items()
	expect_equal(CSVDeserializer.deserialize_from_file_into(path, loaded), OK, "an empty file: load")
	expect_equal(loaded.size(), 0, "an empty file gives no rows")
	_native_write_text(path, "id,item_name\n")
	loaded = _native_make_items()
	expect_equal(CSVDeserializer.deserialize_from_file_into(path, loaded), OK, "a file with only a header: load")
	expect_equal(loaded.size(), 0, "a file with only a header gives no rows")
	DirAccess.remove_absolute(path)


func _native_test_keys() -> void:
	var items := _native_make_items()
	var index := DataTableArrayIndex.create(items, &"id")
	expect_equal(index.get_by_key(2).item_name, "Plate", "get_by_key with an int")
	expect_equal(index.get_by_key("3").item_name, "Elixir", "get_by_key with text")
	expect_equal(index.get_by_key(9), null, "get_by_key of a missing key")


func _native_test_errors() -> void:
	var path := "user://native_rows_errors.csv"
	# Expected errors: each deserialize_from_file_into() below prints an ERROR and leaves the target as it is.
	var loaded := _native_make_items()
	expect(CSVDeserializer.deserialize_from_file_into("user://native_rows_missing.csv", loaded) != OK, "missing file is an error")
	expect_equal(loaded.size(), 3, "target stays after a missing file")
	_native_write_text(path, "id,item_name
abc,Sword
")
	loaded = _native_new_array()
	expect(CSVDeserializer.deserialize_from_file_into(path, loaded) != OK or loaded[0].id == 0, "a text in an int column is an error or 0")
	var unknown := Array([], TYPE_OBJECT, &"NoSuchClass", null)
	expect(CSVDeserializer.deserialize_from_file_into(path, unknown) != OK, "an unknown class is an error")
	DirAccess.remove_absolute(path)


# The C++ helper ShopItemNative.load_rows() calls CSVDeserializer::deserialize_from_file_into() through godot-cpp.
func _native_test_load_rows() -> void:
	var path := "user://native_rows_helper.csv"
	_native_write_text(path, "id,item_name
5,Bow
")
	var rows: Array = ClassDB.class_call_static(NATIVE_CLASS, &"load_rows", path)
	expect_equal(rows.size(), 1, "load_rows from C++: row count")
	expect_equal(rows[0].item_name, "Bow", "load_rows from C++: item_name")
	DirAccess.remove_absolute(path)
