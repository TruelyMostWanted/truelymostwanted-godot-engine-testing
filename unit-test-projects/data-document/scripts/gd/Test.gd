extends FeatureTest
## Cases U10, U11 and L1 of the data document (#872): file bytes on disk and loaders against the API result.
## Mode, undo and docks are editor state and not tested here. Same tests as scripts/cs/Test.cs.

const DIR := "user://data_document_checks"
const LARGE_ROWS := 20000


func _run_tests() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	_test_several_files_bytes()
	_test_crlf_and_bom()
	_test_loaders_csv_json()
	_test_large_file()
	_cleanup()


func _write_bytes(path: String, bytes: PackedByteArray) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()


func _records(count: int) -> Array:
	var records: Array = []
	for index in count:
		records.append({"id": index + 1, "name": "row%d" % (index + 1), "score": 0.5 * index})
	return records


# U10: several data files written one after the other; every file holds exactly the bytes of the API text.
func _test_several_files_bytes() -> void:
	var records := _records(3)
	var json_path := DIR + "/a.json"
	var yaml_path := DIR + "/b.yaml"
	var toml_path := DIR + "/records.toml"
	expect_equal(JSONSerializer.serialize_to_file(json_path, records), OK, "U10: write the JSON file")
	expect_equal(YAMLSerializer.serialize_to_file(yaml_path, records), OK, "U10: write the YAML file")
	expect_equal(TOMLSerializer.serialize_to_file(toml_path, records), OK, "U10: write the TOML file")
	expect_equal(FileAccess.get_file_as_bytes(json_path), JSONSerializer.serialize(records).to_utf8_buffer(), "U10: the JSON bytes equal the serialize() text")
	expect_equal(FileAccess.get_file_as_bytes(yaml_path), YAMLSerializer.serialize(records).to_utf8_buffer(), "U10: the YAML bytes equal the serialize() text")
	expect_equal(FileAccess.get_file_as_bytes(toml_path), TOMLSerializer.serialize(records).to_utf8_buffer(), "U10: the TOML bytes equal the serialize() text (the file is named records: the entry name is the file name)")


# U11: CRLF and a BOM in the file; the loaders read the records and reading never changes the bytes.
func _test_crlf_and_bom() -> void:
	var crlf_path := DIR + "/crlf.csv"
	var crlf_bytes := "id,name\r\n1,bow\r\n2,axe\r\n".to_utf8_buffer()
	_write_bytes(crlf_path, crlf_bytes)
	var rows: Array = CSVDeserializer.deserialize_from_file(crlf_path)
	expect_equal(rows.size(), 2, "U11: a CRLF CSV gives 2 records")
	if rows.size() == 2:
		expect_equal(str(rows[1].get("name")), "axe", "U11: no carriage return stays in the last value")
	expect_equal(FileAccess.get_file_as_bytes(crlf_path), crlf_bytes, "U11: reading leaves the CRLF bytes unchanged")

	var bom_path := DIR + "/bom.json"
	var bom_bytes := PackedByteArray([0xEF, 0xBB, 0xBF])
	bom_bytes.append_array("[\r\n{\"id\": 1},\r\n{\"id\": 2}\r\n]".to_utf8_buffer())
	_write_bytes(bom_path, bom_bytes)
	var records: Variant = JSONDeserializer.deserialize_from_file(bom_path)
	expect(records is Array and records.size() == 2, "U11: a JSON file with BOM and CRLF loads 2 records")
	expect_equal(FileAccess.get_file_as_bytes(bom_path), bom_bytes, "U11: reading leaves the BOM bytes unchanged")

	var text_path := DIR + "/text.json"
	var value := {"text": "line1\r\nline2"}
	expect_equal(JSONSerializer.serialize_to_file(text_path, value), OK, "U11: write a value with CRLF inside")
	expect_equal(JSONDeserializer.deserialize_from_file(text_path).text, "line1\r\nline2", "U11: the CRLF inside a value survives")


# L1: CSV and JSON in the test project folder; the file and the loaders give the same records.
func _test_loaders_csv_json() -> void:
	var csv_path := DIR + "/small.csv"
	_write_bytes(csv_path, "id,name,score\n1,bow,2.5\n2,axe,4\n3,staff,1\n".to_utf8_buffer())
	var csv_rows: Array = CSVDeserializer.deserialize_from_file(csv_path)
	expect_equal(csv_rows.size(), 3, "L1: the CSV loader reads 3 rows")
	var reader := CSVReader.open(csv_path)
	var streamed: Array = reader.read_records(10)
	reader.close()
	expect_equal(streamed.size(), 3, "L1: the CSV reader streams 3 rows")
	expect_equal(str(streamed[2].get("name")), str(csv_rows[2].get("name")), "L1: reader and deserializer agree")

	var json_path := DIR + "/small.json"
	var records := _records(5)
	JSONSerializer.serialize_to_file(json_path, records)
	var back: Array = JSONDeserializer.deserialize_from_file(json_path)
	expect_equal(back.size(), 5, "L1: the JSON loader reads 5 records")
	expect_equal(int(back[4].id), 5, "L1: the last id")
	expect_equal(back[4].name, "row5", "L1: the last name")


func _test_large_file() -> void:
	var path := DIR + "/large.json"
	var records := _records(LARGE_ROWS)
	expect_equal(JSONSerializer.serialize_to_file(path, records), OK, "L1: write a large JSON file")
	expect(FileAccess.get_file_as_bytes(path).size() > 500000, "L1: the file is large")
	var back: Array = JSONDeserializer.deserialize_from_file(path)
	expect_equal(back.size(), LARGE_ROWS, "L1: the loader reads every record of the large file")
	expect_equal(back[LARGE_ROWS - 1].name, "row%d" % LARGE_ROWS, "L1: the last record of the large file")
	var reader := JSONReader.open(path)
	var count := 0
	var last: Dictionary = {}
	while not reader.is_eof():
		var record: Variant = reader.read_record()
		if record == null:
			break
		last = record
		count += 1
	reader.close()
	expect_equal(count, LARGE_ROWS, "L1: the reader streams every record of the large file")
	expect_equal(int(last.get("id")), LARGE_ROWS, "L1: the streamed last id")


func _cleanup() -> void:
	var dir := DirAccess.open(DIR)
	for file in dir.get_files():
		dir.remove(file)
	DirAccess.remove_absolute(DIR)
