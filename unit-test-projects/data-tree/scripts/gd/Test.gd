extends FeatureTest
## Case P1 of the Tree dock (#876): nested JSON, INI, XML, YAML and TOML files read by the format reader equal the API result.
## The dock is editor UI and not tested here. Same tests as scripts/cs/Test.cs.

const DIR := "user://data_tree_checks"

const JSON_TEXT := "[{\"id\": 1, \"name\": \"bow\", \"stats\": {\"damage\": 5, \"range\": 10}}, {\"id\": 2, \"name\": \"axe\", \"stats\": {\"damage\": 8, \"range\": 1}}]"
const YAML_TEXT := "- id: 1\n  name: bow\n  stats:\n    damage: 5\n    range: 10\n- id: 2\n  name: axe\n  stats:\n    damage: 8\n    range: 1\n"
const TOML_TEXT := "[[records]]\nid = 1\nname = \"bow\"\n[records.stats]\ndamage = 5\nrange = 10\n\n[[records]]\nid = 2\nname = \"axe\"\n[records.stats]\ndamage = 8\nrange = 1\n"
const INI_TEXT := "[0]\nid=1\nname=bow\n\n[0/stats]\ndamage=5\nrange=10\n\n[1]\nid=2\nname=axe\n\n[1/stats]\ndamage=8\nrange=1\n"
const XML_TEXT := "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<records>\n\t<record id=\"1\" name=\"bow\">\n\t\t<stats damage=\"5\" range=\"10\"/>\n\t</record>\n\t<record id=\"2\" name=\"axe\">\n\t\t<stats damage=\"8\" range=\"1\"/>\n\t</record>\n</records>\n"


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	_test_file("json", JSON_TEXT, func(path: String) -> Object: return JSONReader.open(path), func(path: String) -> Variant: return JSONDeserializer.deserialize_from_file(path))
	_test_file("yaml", YAML_TEXT, func(path: String) -> Object: return YAMLReader.open(path), func(path: String) -> Variant: return YAMLDeserializer.deserialize_from_file(path))
	_test_file("toml", TOML_TEXT, func(path: String) -> Object: return TOMLReader.open(path), func(path: String) -> Variant: return TOMLDeserializer.deserialize_from_file(path, null))
	_test_file("xml", XML_TEXT, func(path: String) -> Object: return XMLReader.open(path), func(path: String) -> Variant: return XMLDeserializer.deserialize_from_file(path, null))
	_test_file("ini", INI_TEXT, func(path: String) -> Object: return INIReader.open(path), func(path: String) -> Variant: return INIDeserializer.deserialize_from_file(path, null))
	_test_yaml_as_text_file()
	_cleanup()


func _write(path: String, text: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


func _read_all(reader: Object) -> Array:
	var records: Array = reader.read_records(100)
	reader.close()
	return records


func _test_file(ext: String, text: String, open_reader: Callable, deserialize: Callable) -> void:
	var path := "%s/nested.%s" % [DIR, ext]
	_write(path, text)
	var records := _read_all(open_reader.call(path))
	expect_equal(records.size(), 2, "%s: the reader gives 2 records" % ext)
	if records.size() != 2:
		return
	var stats: Variant = records[0].get("stats")
	expect(stats is Dictionary, "%s: the nested table is a Dictionary" % ext)
	if stats is Dictionary:
		expect_equal(str(stats.get("damage")), "5", "%s: the nested value damage" % ext)
		expect_equal(str(records[1].stats.get("range")), "1", "%s: the nested value range of record 2" % ext)
	expect_equal(str(records[1].get("name")), "axe", "%s: the second name" % ext)
	var api: Variant = deserialize.call(path)
	var api_records: Array = api if api is Array else api.get("records", [])
	expect_equal(JSON.stringify(records), JSON.stringify(api_records), "%s: the reader records equal the deserializer result" % ext)


func _test_yaml_as_text_file() -> void:
	var path := DIR + "/nested.yaml"
	var file := TextFile.new()
	expect_equal(file.load(path), OK, "yaml: TextFile.load reads the file")
	expect_equal(file.get_text(), YAML_TEXT, "yaml: the TextFile holds the file text")


func _cleanup() -> void:
	var dir := DirAccess.open(DIR)
	for file in dir.get_files():
		dir.remove(file)
	DirAccess.remove_absolute(DIR)
