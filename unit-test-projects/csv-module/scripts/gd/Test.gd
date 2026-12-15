extends FeatureTest
## Full API test of Csv Module: CSVReader, CSVWriter, CSVSerializer, CSVDeserializer, CSVOptions. Same tests as scripts/cs/Test.cs.

const PATH := "user://csv_module_test.csv"


func _run_tests() -> void:
	_test_data_file_resource()
	_test_data_file_csv_extras()
	_res_cleanup()
	_test_serialize()
	_test_round_trip_typed()
	_test_one_object()
	_test_reader()
	_test_writer()
	_test_options()
	_test_files()
	_test_errors()
	_cleanup()


func _make_item(label: String, power: int, rarity: int) -> CsvmItem:
	var item := CsvmItem.new()
	item.label = label
	item.power = power
	item.rarity = rarity as CsvmItem.Rarity
	return item


func _test_serialize() -> void:
	var records: Array = [{"id": "sword", "power": 3}, {"id": "shield", "power": 5}]
	var text := CSVSerializer.serialize(records)
	expect_equal(text, "id,power\nsword,3\nshield,5\n", "serialize writes the column names, then the rows")
	expect(not text.contains("$type"), "no type marker in the text")
	var back: Variant = CSVDeserializer.deserialize(text)
	expect_equal(back.size(), 2, "deserialize reads two records")
	expect_equal(str(back[1].power), "5", "deserialize without a type reads text")


func _test_round_trip_typed() -> void:
	var items: Array[CsvmItem] = [_make_item("sword", 3, 1), _make_item("", 5, 0)]
	var text := CSVSerializer.serialize(items)
	expect(text.begins_with("label,power,rarity\n"), "the header holds the variable names")
	var back: Array[CsvmItem] = []
	var err := CSVDeserializer.deserialize_into(text, back)
	expect_equal(err, OK, "deserialize_into returns OK")
	expect_equal(back.size(), 2, "two objects are back")
	expect_equal(back[0].label, "sword", "label round trips")
	expect_equal(back[0].rarity, CsvmItem.Rarity.RARE, "the enum round trips")
	expect_equal(back[1].label, "", "an empty value stays empty")


func _test_one_object() -> void:
	var result := CSVSerializer.try_serialize(_make_item("bow", 7, 1))
	expect(result.is_ok(), "try_serialize of one object is ok")
	var item: CsvmItem = CSVDeserializer.deserialize(result.get_value(), CsvmItem)
	expect_equal(item.label, "bow", "one object round trips")
	expect_equal(item.power, 7, "its number round trips")


func _test_reader() -> void:
	var file := FileAccess.open(PATH, FileAccess.WRITE)
	file.store_string("id;note\n1;\"a;b\"\n2;\"two\nlines\"\n")
	file.close()
	var reader := CSVReader.open(PATH)
	expect(reader.is_open(), "open opens the file")
	expect_equal(reader.get_separator(), ";", "the separator is detected")
	expect_equal(reader.get_column_names(), PackedStringArray(["id", "note"]), "column names")
	var first: Dictionary = reader.read_record()
	expect_equal(first.note, "a;b", "a quoted cell keeps the separator")
	var second: Dictionary = reader.read_record()
	expect_equal(second.note, "two\nlines", "a quoted cell keeps the line break")
	expect(reader.read_record() == null, "no record after the last one")
	expect(reader.is_eof(), "the end is reached")
	reader.close()


func _test_writer() -> void:
	var writer := CSVWriter.open(PATH)
	expect_equal(writer.write_record({"id": "a,b", "power": 1}), OK, "write_record returns OK")
	expect_equal(writer.close(), OK, "close returns OK")
	var file := FileAccess.open(PATH, FileAccess.READ)
	expect_equal(file.get_as_text(), "id,power\n\"a,b\",1\n", "a cell with the separator is quoted")
	file.close()


func _test_options() -> void:
	var options := CSVOptions.new()
	options.separator = ";"
	options.line_ending = CSVOptions.LINE_ENDING_CRLF
	var text := CSVSerializer.serialize([{"a": 1, "b": 2}], options)
	expect_equal(text, "a;b\r\n1;2\r\n", "separator and line ending are used")
	var plain := CSVOptions.new()
	expect_equal(plain.header, true, "header is on by default")
	expect_equal(plain.separator, "", "the separator is empty (detected) by default")


func _test_files() -> void:
	var records: Array = [{"id": "x", "power": 1}]
	expect_equal(CSVSerializer.serialize_to_file(PATH, records), OK, "serialize_to_file returns OK")
	expect(FileAccess.file_exists(PATH), "the file exists")
	var back: Variant = CSVDeserializer.deserialize_from_file(PATH)
	expect_equal(back[0].id, "x", "deserialize_from_file reads the record")


func _test_errors() -> void:
	var target: Array[CsvmItem] = []
	var result := CSVDeserializer.try_deserialize_from_file_into("user://csv_module_missing.csv", target)
	expect(not result.is_ok(), "a missing file is an error result")
	expect_equal(result.get_error(), ERR_FILE_NOT_FOUND, "the error is FILE_NOT_FOUND")
	expect(result.get_value() == null, "an error carries no value")
	var clash := CSVSerializer.try_serialize([{"index": 1}])
	expect(not clash.is_ok(), "a variable named like a generated column is refused")
	expect_equal(clash.get_error_variable(), "index", "the error names the variable")


func _cleanup() -> void:
	DirAccess.remove_absolute(ProjectSettings.globalize_path(PATH))


# ---- #879: the resource CSV: text, read-only data, typed export, failing files
const FILE_DIR := "user://csv_file_resource"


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
	const SAMPLE := "id,name\n1,Axe\n2,Bow\n"
	var path := _res_write("config.csv", SAMPLE)
	var loaded: CSV = load(path)
	expect(loaded != null and loaded.get_class() == "CSV", "load() of a .csv file gives a CSV")
	expect_equal(loaded.get_text(), SAMPLE, "the text is kept with its comments")
	expect_equal(loaded.text, SAMPLE, "text is a property")
	expect_equal(loaded.get_error_line(), 0, "a valid file has no error line")
	expect(ClassDB.is_parent_class("CSV", "TextFile"), "CSV is a TextFile")
	var data: Array = loaded.data
	expect_equal(data.size(), 2, "CSV: one Dictionary per line, the header is not a line")
	expect_equal(data[1]["name"], "Bow", "CSV: column name to String")
	expect_equal(typeof(data[1]["id"]), TYPE_STRING, "CSV: every cell is a String")
	expect(data[0].is_read_only(), "data is read-only at every level: a line")
	var before: Variant = loaded.data
	loaded.set("data", [])
	expect_equal(loaded.data, before, "data has no setter: assigning it changes nothing")
	var other_path := _res_write("other.xml", "<a/>")
	expect(load(other_path) as CSV == null, "a field of type CSV refuses a xml file: load() as CSV is null")
	var holder: Resource = load("res://scripts/gd/CsvHolder.gd").new()
	holder.config = loaded
	expect_equal(ResourceSaver.save(holder, FILE_DIR + "/holder.tres"), OK, "a resource with an @export var config: CSV saves")
	var back: Resource = ResourceLoader.load(FILE_DIR + "/holder.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(back != null and back.config != null and back.config.get_class() == "CSV", "the typed @export field loads as a CSV")
	expect_equal(back.config.get_text(), SAMPLE, "the typed field has the text")
	var again: CSV = CSV.new()
	expect_equal(again.load(path), OK, "load(path) on a new CSV reads the file")
	expect_equal(again.get_text(), SAMPLE, "the new CSV has the text")
	var empty: CSV = CSV.new()
	expect_equal(empty.data, [], "an empty CSV has the empty value")
	expect_equal(empty.get_text(), "", "an empty CSV has no text")
	var copy: CSV = loaded.duplicate()
	expect_equal(copy.get_text(), SAMPLE, "duplicate() keeps the text")
	var save_path := FILE_DIR + "/saved.csv"
	expect_equal(loaded.save(save_path), OK, "save(path) writes the text")
	expect_equal(FileAccess.get_file_as_string(save_path), SAMPLE, "save() writes the text unchanged")
	var missing: CSV = CSV.new()
	expect(missing.load(FILE_DIR + "/missing.csv") != OK, "load() of a missing file returns an error")
	expect_equal(missing.get_text(), "", "text stays as it was after a missing file")
	var failing := [
		["a,,c\n1,2,3\n", 1],
		["a,a\n1,2\n", 1],
		["a,b\n1,2,3\n", 2],
	]
	for entry: Array in failing:
		var broken: CSV = CSV.new()
		broken.set_text(entry[0])
		var label := (entry[0] as String).c_escape()
		expect(not broken.get_error_message().is_empty(), "failing file %s: has an error message" % label)
		if entry[1] > 0:
			expect_equal(broken.get_error_line(), entry[1], "failing file %s: the error line" % label)
		else:
			expect(broken.get_error_line() > 0, "failing file %s: has an error line" % label)
		expect_equal(broken.data, [], "failing file %s: data is the empty value" % label)
		expect_equal(broken.get_text(), entry[0], "failing file %s: the text is kept" % label)


func _test_data_file_csv_extras() -> void:
	# A header with names that differ only by case: both are keys of data.
	var two_names := "Name,name\n1,2\n"
	var csv := CSV.new()
	csv.set_text(two_names)
	expect_equal(csv.get_error_line(), 0, "the header Name,name loads")
	expect_equal(csv.data[0].keys(), ["Name", "name"], "the header Name,name gives two keys")
	var plain: Array = CSVDeserializer.deserialize(two_names)
	expect_equal(plain[0].keys(), ["Name", "name"], "CSVDeserializer.deserialize(text) gives both keys")
	expect_equal(plain[0]["name"], "2", "the key name is the second column")
	var by_class := CSVDeserializer.try_deserialize("Label,label,power\nx,y,1\n", CsvmItem)
	expect_equal(by_class.get_error(), ERR_DUPLICATE_SYMBOL, "with a class, Label,label is ERR_DUPLICATE_SYMBOL")
	expect_equal(by_class.get_error_line(), 1, "with a class, the error is on line 1")
	var options := CSVOptions.new()
	options.layout = DataLayout.create_from_class(CsvmItem)
	var by_layout := CSVDeserializer.try_deserialize("Label,label,power\nx,y,1\n", null, options)
	expect_equal(by_layout.get_error(), ERR_DUPLICATE_SYMBOL, "with a layout, Label,label is ERR_DUPLICATE_SYMBOL")
	expect_equal(by_layout.get_error_line(), 1, "with a layout, the error is on line 1")

	# A .tsv has a tab as separator; commas in the header are part of the names.
	var tsv_path := _res_write("commas.tsv", "a,b\tc\n1,2\t3\n")
	var tsv := CSV.new()
	expect_equal(tsv.load(tsv_path), OK, "a .tsv with commas in the header loads")
	expect_equal(tsv.data[0].keys(), ["a,b", "c"], "the header of a .tsv splits at the tab only")
	expect_equal(tsv.data[0]["a,b"], "1,2", "a cell of a .tsv keeps its comma")
	var typed: CSV = load(tsv_path)
	expect(typed != null and typed.get_class() == "CSV", "load() of a .tsv gives a CSV")
	var semicolon := CSV.new()
	semicolon.set_text("a;b\n1;2\n")
	expect_equal(semicolon.data[0].keys(), ["a", "b"], "a .csv with a semicolon separator is detected")
