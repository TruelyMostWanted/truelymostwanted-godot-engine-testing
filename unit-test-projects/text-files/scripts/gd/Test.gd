extends FeatureTest
## Full API test of Text Files: the TextFile class, Godot's JSON (no TextFile since #879), the extension rule, UTF-8 and byte order mark of .md files, the extension rule and script-class round trips through the JSON module.
## Same tests as scripts/cs/Test.cs.

const ROOT := "user://text-files/gd/"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(ROOT)
	_test_class_tree()
	_test_text_file()
	_test_data_file_text()
	_test_extension_rule()
	_test_invalid_utf8()
	_test_byte_order_mark()
	_test_script_class_round_trip()
	_test_int_and_float()
	_cleanup()


func _test_class_tree() -> void:
	var json: JSON = JSON.new()
	expect(not ClassDB.is_parent_class(json.get_class(), "TextFile"), "JSON is Godot's class again and no TextFile")
	expect(json is Resource, "JSON is a Resource")
	var plain: TextFile = TextFile.new()
	expect(plain is TextFile, "TextFile is a TextFile")


func _test_text_file() -> void:
	var path: String = ROOT + "tf_test.txt"
	var text_file: TextFile = TextFile.new()
	text_file.set_text("hello")
	expect(text_file.has_text(), "has_text() after set_text()")
	expect_equal(text_file.get_text(), "hello", "get_text() returns the set text")
	expect_equal(text_file.save(path), OK, "TextFile save() to .txt")
	var loaded: TextFile = TextFile.new()
	expect_equal(loaded.load(path), OK, "TextFile load() of the .txt")
	expect_equal(loaded.get_text(), "hello", "load() reads the saved text")


func _test_data_file_text() -> void:
	var j: JSON = JSON.new()
	j.data = {"a": 1}
	var text := JSON.stringify(j.data, "\t")
	var parsed: Dictionary = JSON.parse_string(text)
	expect_equal(parsed["a"], 1, "the text of JSON.stringify() parses back")
	var path: String = ROOT + "tf_data.json"
	expect_equal(ResourceSaver.save(j, path), OK, "ResourceSaver.save() of JSON to .json")
	expect_equal(FileAccess.get_file_as_string(path).strip_edges(), "{\n\t\"a\": 1\n}", "a saved .json is indented with tabs")
	var empty: JSON = JSON.new()
	expect_equal(ResourceSaver.save(empty, ROOT + "tf_null.json"), OK, "ResourceSaver.save() of a JSON without data")
	expect_equal(FileAccess.get_file_as_string(ROOT + "tf_null.json").strip_edges(), "null", "a JSON without data saves null")
	var loaded := load(path) as JSON
	expect(loaded != null and not ClassDB.is_parent_class(loaded.get_class(), "TextFile"), "load() of a .json gives a JSON and no TextFile")
	expect_equal(loaded.data["a"], 1.0, "the loaded data is read")
	var again: JSON = JSON.new()
	expect_equal(again.parse("{\"a\": ", true), ERR_PARSE_ERROR, "parse() of broken text returns an error")
	expect_equal(again.parse("{\"b\": 2}", true), OK, "a later good parse() returns OK")
	expect_equal(again.get_parsed_text(), "{\"b\": 2}", "get_parsed_text() returns the kept text")


func _test_extension_rule() -> void:
	var t: TextFile = TextFile.new()
	t.set_text("x")
	# The console error of this check is expected: ResourceSaver refuses the .tres extension for a text file class.
	expect_equal(ResourceSaver.save(t, ROOT + "tf_test.tres"), ERR_FILE_UNRECOGNIZED, "ResourceSaver.save() of TextFile to .tres fails")


func _write_bytes(path: String, bytes: PackedByteArray) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()


func _test_invalid_utf8() -> void:
	# Console errors of this check are expected: the refused load and the two refused saves are reported.
	var path: String = ROOT + "tf_latin1.md"
	var other: String = ROOT + "tf_latin1_other.md"
	var bytes := PackedByteArray([0x43, 0x61, 0x66, 0xE9, 0x0A])  # "Caf" + 0xE9 (latin-1 e-acute) + newline
	_write_bytes(path, bytes)
	var file: TextFile = TextFile.new()
	expect(file.load(path) != OK, "TextFile.load() of a .md that is not UTF-8 gives an error")
	expect(not file.get_error_message().is_empty(), "the error message is set")
	expect_equal(file.save(path), ERR_FILE_CANT_WRITE, "save() to the same path is refused")
	expect_equal(FileAccess.get_file_as_bytes(path), bytes, "the bytes stay after the refused save")
	file.set_text("new")
	expect_equal(file.save(path), ERR_FILE_CANT_WRITE, "save() after set_text() is refused too")
	expect_equal(FileAccess.get_file_as_bytes(path), bytes, "the bytes stay after the refused save with a text")
	expect_equal(file.save(other), OK, "save() to another path works")
	expect_equal(FileAccess.get_file_as_string(other), "new", "the other path holds the text")
	_write_bytes(path, "Cafe\n".to_utf8_buffer())
	expect_equal(file.load(path), OK, "load() of the file after it is UTF-8")
	expect_equal(file.save(path), OK, "save() works after load() read the file")
	DirAccess.remove_absolute(path)
	DirAccess.remove_absolute(other)


func _test_byte_order_mark() -> void:
	var path: String = ROOT + "tf_bom.md"
	var bom := PackedByteArray([0xEF, 0xBB, 0xBF])
	var bytes := bom + "# Title\n".to_utf8_buffer()
	_write_bytes(path, bytes)
	var file: TextFile = TextFile.new()
	expect_equal(file.load(path), OK, "load() of a .md with a byte order mark")
	expect_equal(file.get_text(), "# Title\n", "get_text() does not show the byte order mark")
	expect_equal(file.save(path), OK, "save() of the .md")
	expect_equal(FileAccess.get_file_as_bytes(path), bytes, "the byte order mark is kept on save")
	DirAccess.remove_absolute(path)


func _test_script_class_round_trip() -> void:
	var item: TextFilesItem = TextFilesItem.new()
	item.item_name = "sword"
	item.count = 3
	item.weight = 2.0
	var text: String = JSONSerializer.serialize(item, null)
	var copy: TextFilesItem = JSONDeserializer.deserialize(text, &"TextFilesItem") as TextFilesItem
	expect(copy is TextFilesItem, "deserialize() with the type hint gives a TextFilesItem")
	expect_equal(copy.item_name, "sword", "round trip keeps item_name")
	expect_equal(copy.count, 3, "round trip keeps count")
	expect_equal(copy.weight, 2.0, "round trip keeps weight")
	expect_equal(typeof(copy.count), TYPE_INT, "count stays an int")
	expect_equal(typeof(copy.weight), TYPE_FLOAT, "weight stays a float")


func _test_int_and_float() -> void:
	var n: Variant = JSON.parse_string("{\"n\": 3}")["n"]
	expect_equal(typeof(n), TYPE_FLOAT, "parse_string() without a type hint gives a float")


func _cleanup() -> void:
	for name in ["tf_test.txt", "tf_data.json", "tf_null.json"]:
		DirAccess.remove_absolute(ROOT + name)
