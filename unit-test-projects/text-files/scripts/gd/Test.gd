extends FeatureTest
## Full API test of Text Files: the TextFile class, Godot's JSON as a text file, the extension rule and script-class round trips through the JSON module.
## Same tests as scripts/cs/Test.cs.

const ROOT := "user://text-files/gd/"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(ROOT)
	_test_class_tree()
	_test_text_file()
	_test_data_file_text()
	_test_extension_rule()
	_test_script_class_round_trip()
	_test_int_and_float()
	_cleanup()


func _test_class_tree() -> void:
	var json: JSON = JSON.new()
	expect(json is TextFile, "JSON is a TextFile")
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
	expect(j.has_text(), "has_text() of a data file after set_data() without parse")
	expect(j.get_text() != "", "get_text() of a data file after set_data() is not empty")
	var parsed: Dictionary = JSON.parse_string(j.get_text())
	expect_equal(parsed["a"], 1, "the text of set_data() parses back")


func _test_extension_rule() -> void:
	var j: JSON = JSON.new()
	j.data = {"a": 1}
	# The console error of this check is expected: ResourceSaver refuses the .tres extension for a text file class.
	expect_equal(ResourceSaver.save(j, ROOT + "tf_test.tres"), ERR_FILE_UNRECOGNIZED, "ResourceSaver.save() of JSON to .tres fails")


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
	DirAccess.remove_absolute(ROOT + "tf_test.txt")
