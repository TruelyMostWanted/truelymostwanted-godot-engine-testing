extends FeatureTest
## Test of Data File Inspector. The view is editor UI without an API of its own; this tests what it shows and promises,
## from the data: the counts of the summary, the parse status, the schema issues, the types of the tree and that data
## (and the CSV header) stay stored, editable properties. Same tests as scripts/cs/Test.cs.

const UNITS := "res://resources/units.csv"
const UNITS_SCHEMA := "res://resources/units_schema.tres"
const BROKEN := "res://resources/broken.json"


func _run_tests() -> void:
	_test_summaries()
	_test_parse_status()
	_test_schema_status()
	_test_tree_types()
	_test_stored_properties()
	_test_per_format()


func _stored(object: Object) -> PackedStringArray:
	var names := PackedStringArray()
	for property: Dictionary in object.get_property_list():
		if property.usage & PROPERTY_USAGE_STORAGE and property.usage & PROPERTY_USAGE_EDITOR:
			names.append(property.name)
	return names


func _test_summaries() -> void:
	var units := CSV.new()
	units.load(UNITS)
	expect_equal(units.get_row_count(), 4, "CSV: 4 rows")
	expect_equal(units.get_column_count(), 4, "CSV: 4 columns")
	var settings := load("res://resources/settings.ini") as INI
	expect_equal(settings.get_sections().size(), 2, "INI: 2 sections")
	var keys: int = settings.get_section_keys("video").size() + settings.get_section_keys("audio").size()
	expect_equal(keys, 6, "INI: 6 keys")
	var level := load("res://resources/level.xml") as XML
	expect_equal(level.get_root().name, "level", "XML: root element <level>")
	expect_equal(level.get_root().get_children().size(), 3, "XML: 3 child nodes")
	var enemies := load("res://resources/enemies.json") as JSON
	expect_equal(enemies.data.size(), 2, "JSON: Dictionary, 2 keys")
	expect(enemies != null and not ClassDB.is_parent_class(enemies.get_class(), "TextFile"), "JSON: load() gives Godot's JSON, no TextFile (#879)")
	var server := load("res://resources/server.toml") as TOML
	expect_equal(server.data.size(), 3, "TOML: Dictionary, 3 keys")


func _test_parse_status() -> void:
	var json := JSON.new()
	expect_equal(json.parse(FileAccess.get_file_as_string(BROKEN)), ERR_PARSE_ERROR, "broken.json does not parse")
	expect_equal(json.get_error_line() + 1, 4, "the parse error of broken.json is on line 4 (get_error_line() counts from 0)")
	expect(json.data == null, "broken.json has no data, so the tree stays empty")


func _test_schema_status() -> void:
	## #879: DataTableSchema and DataTableValidation are gone; the layout types the columns and validate() returns a DataResult.
	var records: Array = CSVDeserializer.deserialize_from_file(UNITS)
	var units := DataTable.create_from_records(records)
	units.layout = load(UNITS_SCHEMA) as DataLayout
	units.key_column = &"name"
	var result: DataResult = units.validate()
	expect(result.is_ok(), "units.csv: the key column name has no empty or repeated key")
	var enemies := load("res://resources/enemies.json") as JSON
	var slime: Dictionary = enemies.data["enemies"][0]
	expect_equal(typeof(slime["hp"]), TYPE_FLOAT, "a JSON number is a float (Slime 12.0)")

func _test_tree_types() -> void:
	var settings := load("res://resources/settings.ini") as INI
	expect_equal(typeof(settings.get_value("video", "width")), TYPE_INT, "INI: width is an int")
	expect_equal(typeof(settings.get_value("video", "vsync")), TYPE_BOOL, "INI: vsync is a bool")
	expect_equal(typeof(settings.get_value("audio", "music")), TYPE_FLOAT, "INI: music is a float")
	expect_equal(typeof(settings.get_value("audio", "device")), TYPE_STRING, "INI: device is a String")
	var server := load("res://resources/server.toml") as TOML
	expect_equal(typeof(server.data["maps"]), TYPE_ARRAY, "TOML: [[maps]] is an Array")
	var level := load("res://resources/level.xml") as XML
	expect_equal(level.get_root().get_attributes().size(), 2, "XML: <level> has 2 attributes (@name, @time)")


func _test_stored_properties() -> void:
	for format_class: String in ["CSV", "JSON", "TOML", "INI", "XML"]:
		var instance: Object = ClassDB.instantiate(format_class)
		expect(_stored(instance).has("data"), "%s.data is stored and in the editor (Raw Properties)" % format_class)
	expect(_stored(CSV.new()).has("header"), "CSV.header is stored and in the editor")
	var csv := CSV.new()
	csv.data = [PackedStringArray(["a", "b"])]
	csv.header = PackedStringArray(["x", "y"])
	expect_equal(csv.get_cell(0, 1), "b", "data stays scriptable")
	expect_equal(csv.find_column("y"), 1, "header stays scriptable")


const INI_TEXT := "version=2\n\n[player]\nname=\"knight\"\nhp=100\n\n[audio]\nvolume=0.8\n"
const XML_TEXT := "<units version=\"1\"><unit id=\"knight\" hp=\"100\"/><unit id=\"archer\" hp=\"80\"/></units>\n"
const TOML_TEXT := "title = \"Game\"\n\n[server]\nport = 8080\n\n[[unit]]\nname = \"knight\"\n\n[[unit]]\nname = \"archer\"\n"
const CSV_TEXT := "name,hp\nknight,100\narcher,80\n"


func _test_per_format() -> void:
	_test_ini()
	_test_xml()
	_test_toml()
	_test_csv()
	_test_text_document()


func _test_ini() -> void:
	var ini := INI.new()
	expect(ini.parse(INI_TEXT) == OK, "INI parses")
	var sections: Dictionary = ini.data
	expect(sections.size() == 3, "INI: 3 sections (one without a name)")
	expect(sections.has(""), "INI: keys without a section are in section \"\"")
	expect(ini.get_value("", "version") == 2, "INI: version without a section")
	expect(typeof(ini.get_value("player", "hp")) == TYPE_INT, "INI: hp is an int")
	expect(typeof(ini.get_value("audio", "volume")) == TYPE_FLOAT, "INI: volume is a float")


func _test_xml() -> void:
	var xml := XML.new()
	expect(xml.parse(XML_TEXT) == OK, "XML parses")
	var root: Dictionary = xml.data
	expect(root["name"] == "units", "XML: root element units")
	expect(root["children"].size() == 2, "XML: 2 child nodes")
	expect(root["children"][1]["attributes"]["id"] == "archer", "XML: attribute id of the second unit")


func _test_toml() -> void:
	var toml := TOML.new()
	expect(toml.parse(TOML_TEXT) == OK, "TOML parses")
	var root: Dictionary = toml.data
	expect(root["server"] is Dictionary, "TOML: [server] is a table")
	expect(root["unit"] is Array, "TOML: [[unit]] is an array")
	expect(root["unit"].size() == 2, "TOML: 2 units")
	expect(root["unit"][1] is Dictionary, "TOML: each unit is a table")
	expect(root["title"] == "Game", "TOML: title is a key")


func _test_csv() -> void:
	var csv := CSV.new()
	expect(csv.parse(CSV_TEXT) == OK, "CSV parses")
	expect(csv.header == PackedStringArray(["name", "hp"]), "CSV: header stays stored")
	expect(csv.get_row_count() == 2, "CSV: 2 rows")
	expect(csv.get_column_count() == 2, "CSV: 2 columns")


func _test_text_document() -> void:
	var texts := {
		"CSV": CSV_TEXT,
		"INI": INI_TEXT,
		"XML": XML_TEXT,
		"TOML": TOML_TEXT,
	}
	for cls in texts:
		var format = ClassDB.instantiate(cls)
		expect(format is TextDataFile, cls + " is a TextDataFile")
		expect(format.parse(texts[cls], true) == OK, cls + " parses with kept text")
		expect(format.get_parsed_text() == texts[cls], cls + " keeps the parsed text")
		expect(not format.encode_to_text().is_empty(), cls + " encodes its data")
		expect(not format.get_recognized_extensions().is_empty(), cls + " has file extensions")

	var broken := {
		"INI": "[broken\n",
		"XML": "<a>",
		"TOML": "[a\n",
	}
	for cls in broken:
		var format = ClassDB.instantiate(cls)
		expect(format.parse(broken[cls]) != OK, cls + " reports a parse error")
		expect(not format.get_error_message().is_empty(), cls + " has an error message")
		expect(format.get_error_line() > 0, cls + " has an error line")
