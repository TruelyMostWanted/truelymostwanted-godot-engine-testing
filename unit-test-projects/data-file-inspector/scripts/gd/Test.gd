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
	expect_equal(units.data.size(), 4, "CSV: 4 rows")
	expect_equal(units.data[0].size(), 4, "CSV: 4 columns")
	var settings := load("res://resources/settings.ini") as INI
	expect_equal(settings.data.size(), 2, "INI: 2 sections")
	var keys: int = settings.data["video"].size() + settings.data["audio"].size()
	expect_equal(keys, 6, "INI: 6 keys")
	var level := load("res://resources/level.xml") as XML
	expect_equal(level.data["name"], "level", "XML: root element <level>")
	expect_equal(level.data["children"].size(), 3, "XML: 3 child nodes")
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
	# Expected WARNING in the console: "1 cells do not convert". The row ghost has ranged = maybe on purpose and the column is a bool.
	units.layout = load(UNITS_SCHEMA) as DataLayout
	var ranged := units.find_column("ranged")
	expect_equal(units.get_cell(3, ranged), null, "ghost: the cell ranged = maybe does not convert, it is absent")
	units.key_column = &"name"
	var result: DataResult = units.validate()
	expect(result.is_ok(), "units.csv: the key column name has no empty or repeated key")
	var enemies := load("res://resources/enemies.json") as JSON
	var slime: Dictionary = enemies.data["enemies"][0]
	expect_equal(typeof(slime["hp"]), TYPE_FLOAT, "a JSON number is a float (Slime 12.0)")

func _test_tree_types() -> void:
	var settings := load("res://resources/settings.ini") as INI
	expect_equal(typeof(settings.data["video"]["width"]), TYPE_STRING, "INI: every value is a String, width too")
	expect_equal(settings.data["video"]["width"].to_int(), 1280, "INI: width reads as 1280 with to_int()")
	expect_equal(settings.data["video"]["vsync"], "true", "INI: vsync is the text true")
	expect_equal(settings.data["audio"]["music"].to_float(), 0.8, "INI: music reads as 0.8 with to_float()")
	expect_equal(typeof(settings.data["audio"]["device"]), TYPE_STRING, "INI: device is a String")
	var server := load("res://resources/server.toml") as TOML
	expect_equal(typeof(server.data["maps"]), TYPE_ARRAY, "TOML: [[maps]] is an Array")
	expect_equal(typeof(server.data["server"]["limits"]["tick_rate"]), TYPE_FLOAT, "TOML: tick_rate is a float")
	var level := load("res://resources/level.xml") as XML
	expect_equal(level.data["attributes"].size(), 2, "XML: <level> has 2 attributes (name, time)")


func _test_stored_properties() -> void:
	for format_class: String in ["CSV", "TOML", "INI", "XML", "YAML"]:
		var instance: Object = ClassDB.instantiate(format_class)
		expect(_stored(instance).is_empty() or not _stored(instance).has("data"), "%s.data is not stored and not in the editor" % format_class)
		var text_usage := 0
		for property: Dictionary in instance.get_property_list():
			if property.name == "text":
				text_usage = property.usage
		expect(text_usage & PROPERTY_USAGE_STORAGE != 0, "%s.text is stored" % format_class)
		expect(text_usage & PROPERTY_USAGE_EDITOR == 0, "%s.text is hidden in the Inspector" % format_class)
	var json: Object = ClassDB.instantiate("JSON")
	expect(_stored(json).has("data"), "JSON.data is stored and in the editor (Raw Properties), Godot's class")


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
	ini.text = INI_TEXT
	expect_equal(ini.get_error_line(), 0, "INI parses, no error line")
	var root: Dictionary = ini.data
	expect_equal(root.size(), 3, "INI: 3 keys at the top: version and the two sections")
	expect_equal(root["version"], "2", "INI: a key before the first section is at the top, as text")
	expect_equal(typeof(root["player"]["hp"]), TYPE_STRING, "INI: hp is a String")
	expect_equal(root["audio"]["volume"], "0.8", "INI: volume is the text 0.8")


func _test_xml() -> void:
	var xml := XML.new()
	xml.text = XML_TEXT
	expect_equal(xml.get_error_line(), 0, "XML parses, no error line")
	var root: Dictionary = xml.data
	expect(root["name"] == "units", "XML: root element units")
	expect(root["children"].size() == 2, "XML: 2 child nodes")
	expect(root["children"][1]["attributes"]["id"] == "archer", "XML: attribute id of the second unit")


func _test_toml() -> void:
	var toml := TOML.new()
	toml.text = TOML_TEXT
	expect_equal(toml.get_error_line(), 0, "TOML parses, no error line")
	var root: Dictionary = toml.data
	expect(root["server"] is Dictionary, "TOML: [server] is a table")
	expect(root["unit"] is Array, "TOML: [[unit]] is an array")
	expect(root["unit"].size() == 2, "TOML: 2 units")
	expect(root["unit"][1] is Dictionary, "TOML: each unit is a table")
	expect(root["title"] == "Game", "TOML: title is a key")


func _test_csv() -> void:
	var csv := CSV.new()
	csv.text = CSV_TEXT
	expect_equal(csv.get_error_line(), 0, "CSV parses, no error line")
	expect_equal(csv.data[0].keys(), ["name", "hp"], "CSV: the keys of a line are the header")
	expect(csv.data.size() == 2, "CSV: 2 rows")
	expect(csv.data[1]["hp"] == "80", "CSV: a cell is a String")


func _test_text_document() -> void:
	var texts := {
		"CSV": CSV_TEXT,
		"INI": INI_TEXT,
		"XML": XML_TEXT,
		"TOML": TOML_TEXT,
	}
	for cls in texts:
		var format: TextFile = ClassDB.instantiate(cls)
		expect(ClassDB.is_parent_class(cls, "TextFile"), cls + " is a TextFile")
		format.set_text(texts[cls])
		expect(format.get_text() == texts[cls], cls + " keeps the text")
		expect_equal(format.get("text"), texts[cls], cls + " has the text as property")
		expect(format.get("data") != null and not format.get("data").is_empty(), cls + " has data")

	var broken := {
		"INI": "[broken\n",
		"XML": "<a>",
		"TOML": "[a\n",
	}
	for cls in broken:
		var format: TextFile = ClassDB.instantiate(cls)
		format.set_text(broken[cls])
		expect(not format.get_error_message().is_empty(), cls + " has an error message")
		expect(format.get_error_line() > 0, cls + " has an error line")
		expect(format.get("data").is_empty(), cls + " has no data after an error")
