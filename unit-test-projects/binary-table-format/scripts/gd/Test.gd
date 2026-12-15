extends FeatureTest
## Full API test of the binary table format (.gdtable): ResourceSaver and load() of .gdtable files, the header and DataTableReader. Same tests as scripts/cs/Test.cs.
## Bytes come from a file in user:// (the table is saved, the bytes are read back) and go back in the same way.


func _run_tests() -> void:
	_test_round_trip()
	_test_header()
	_test_version()
	_test_streamed_rows()
	_test_reader()
	_test_reader_errors()
	_test_reader_csv()
	_test_reader_free()
	_test_resource_loader()


func _make_items() -> DataTable:
	var table := DataTable.new()
	table.table_name = "Items"
	table.add_column(&"id", TYPE_INT)
	table.add_column(&"name", TYPE_STRING)
	table.add_column(&"hp", TYPE_INT)
	table.add_row({"id": 1, "name": "Archer", "hp": 40})
	table.add_row({"id": 2, "name": "Knight"})
	table.add_row({"id": 3, "name": "Mage", "hp": 30})
	return table


## The .gdtable bytes of a table: saved to user://, read back, deleted.
func _save_bytes(table: DataTable) -> PackedByteArray:
	var path := "user://binary_bytes.gdtable"
	ResourceSaver.save(table, path)
	var bytes := FileAccess.get_file_as_bytes(path)
	DirAccess.remove_absolute(path)
	return bytes


## A table from .gdtable bytes: written to user://, loaded without the cache, deleted.
func _load_bytes(bytes: PackedByteArray) -> DataTable:
	var path := "user://binary_from_bytes.gdtable"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()
	var table := ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) as DataTable
	DirAccess.remove_absolute(path)
	return table


func _test_round_trip() -> void:
	var table := _load_bytes(_save_bytes(_make_items()))
	expect_equal(table.get_row_count(), 3, "binary round trip: row count")
	expect_equal(table.get_cell(0, table.find_column("name")), "Archer", "binary round trip: string cell")
	expect_equal(typeof(table.get_cell(0, table.find_column("name"))), TYPE_STRING, "binary round trip: string type")
	expect_equal(table.get_cell(0, table.find_column("hp")), 40, "binary round trip: int cell")
	expect_equal(typeof(table.get_cell(0, table.find_column("hp"))), TYPE_INT, "binary round trip: int type")
	expect_equal(table.has_cell(1, table.find_column("hp")), false, "binary round trip: absent cell")
	expect_equal(table.table_name, "Items", "binary round trip: table name")
	var path := "user://binary_round_trip.gdtable"
	ResourceSaver.save(_make_items(), path)
	expect_equal(ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE).get_cell(2, 2), 30, "file round trip")
	DirAccess.remove_absolute(path)


func _test_header() -> void:
	var bytes := _save_bytes(_make_items())
	expect_equal(bytes.slice(0, 4).get_string_from_ascii(), "GDTB", "header magic")
	expect_equal(bytes.decode_u16(4), 1, "header major version is 1")
	expect_equal(bytes.decode_u16(6), 1, "header minor version is 1 (row headers, #552)")
	expect_equal(DataTable.FORMAT_BINARY, 6, "format binary value is 6")


func _test_version() -> void:
	var newer_major := _save_bytes(_make_items())
	newer_major.encode_u16(4, 2)
	# Expected error: a higher major version is refused.
	expect(_load_bytes(newer_major) == null, "higher major version gives null")
	var newer_minor := _save_bytes(_make_items())
	newer_minor.encode_u16(6, 5)
	expect_equal(_load_bytes(newer_minor).get_row_count(), 3, "higher minor version is read")


func _test_streamed_rows() -> void:
	var bytes := _save_bytes(_make_items())
	bytes.encode_u32(16, 0xFFFFFFFF)
	expect_equal(_load_bytes(bytes).get_row_count(), 3, "streamed row count (0xFFFFFFFF) reads to the end")
	var path := "user://binary_streamed.gdtable"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()
	var reader := DataTableReader.new()
	reader.open(path)
	expect_equal(reader.get_row_count(), -1, "streamed file: row count is unknown")
	reader.close()
	DirAccess.remove_absolute(path)


func _test_reader() -> void:
	var path := "user://binary_reader.gdtable"
	ResourceSaver.save(_make_items(), path)
	var reader := DataTableReader.new()
	expect_equal(reader.is_open(), false, "reader starts closed")
	expect_equal(reader.open(path), OK, "open a binary file")
	expect_equal(reader.is_open(), true, "reader is open")
	var columns := reader.get_columns()
	expect_equal(columns.size(), 3, "column count")
	expect_equal(str(columns[0].name), "id", "column 1 name")
	expect_equal(columns[1].value_type, TYPE_STRING, "column 2 type")
	expect_equal(reader.get_row_count(), 3, "row count of a rows file")
	expect_equal(reader.get_row_index(), 0, "row index at the start")
	var first := reader.read_row()
	expect_equal(first["id"], 1, "first row id")
	expect_equal(reader.get_row_index(), 1, "row index after one row")
	var second := reader.read_row()
	expect_equal(second.has("hp"), false, "absent cell is not in the row")
	var rest := DataTable.new()
	expect_equal(reader.read_rows(rest, 5), ERR_FILE_EOF, "read_rows at the end of the file")
	expect_equal(rest.get_row_count(), 1, "read_rows stops at the end")
	expect_equal(reader.is_eof(), true, "eof after the last row")
	expect_equal(reader.read_row().is_empty(), true, "read_row at the end is empty")
	expect_equal(reader.read_object(BinaryTableItem.new()), ERR_FILE_EOF, "read_object at the end")
	expect_equal(reader.seek_row(0), OK, "seek back to row 0")
	var item := BinaryTableItem.new()
	expect_equal(reader.read_object(item), OK, "read_object sets the properties")
	expect_equal(item.id, 1, "read_object: id")
	expect_equal(item.name, "Archer", "read_object: name")
	expect_equal(item.hp, 40, "read_object: hp")
	expect_equal(reader.seek_row(2), OK, "seek forward to row 2")
	expect_equal(reader.read_row()["id"], 3, "row 2 after seek forward")
	# Expected error: seeking after the end fails.
	expect(reader.seek_row(10) != OK, "seek after the end fails")
	reader.close()
	expect_equal(reader.is_open(), false, "reader is closed")
	expect_equal(reader.get_row_count(), 0, "row count is 0 when closed")
	DirAccess.remove_absolute(path)


func _test_reader_errors() -> void:
	var path := "user://binary_bad.gdtable"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("not a table")
	file.close()
	var reader := DataTableReader.new()
	# Expected error: the file is not a table.
	expect_equal(reader.open(path), ERR_CANT_OPEN, "bad file opens with ERR_CANT_OPEN")
	expect_equal(reader.is_open(), false, "bad file leaves the reader closed")
	DirAccess.remove_absolute(path)


func _test_reader_csv() -> void:
	# The infer_types option is gone: the reader types a CSV cell by its text without a layout.
	var path := "user://binary_items.csv"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("id,name,hp\n1,Archer,40\n2,Knight,\n3,Mage,30\n")
	file.close()
	var reader := DataTableReader.new()
	reader.open(path)
	expect_equal(reader.get_row_count(), -1, "csv row count is unknown")
	var row := reader.read_row()
	expect_equal(row["id"], 1, "csv int cell value")
	expect_equal(typeof(row["id"]), TYPE_INT, "csv int cell is typed by the reader")
	reader.close()
	DirAccess.remove_absolute(path)


func _test_reader_free() -> void:
	var path := "user://binary_free.gdtable"
	ResourceSaver.save(_make_items(), path)
	var reader := DataTableReader.new()
	reader.open(path)
	reader.read_row()
	reader = null
	expect_equal(DirAccess.remove_absolute(path), OK, "file deleted after the reader is freed mid-file")


func _test_resource_loader() -> void:
	var path := "user://binary_resource.gdtable"
	expect_equal(ResourceSaver.save(_make_items(), path), OK, "ResourceSaver writes a .gdtable file")
	expect_equal(ResourceLoader.get_resource_type(path), "DataTable", "the loader types a .gdtable file as DataTable")
	var loaded = load(path)
	expect(loaded is DataTable, "load() of a .gdtable file gives a DataTable")
	expect_equal(loaded.get_row_count(), 3, "loaded table: row count")
	expect_equal(loaded.get_cell(0, loaded.find_column("name")), "Archer", "loaded table: string cell")
	expect_equal(loaded.has_cell(1, loaded.find_column("hp")), false, "loaded table: absent cell")
	expect_equal(loaded.table_name, "Items", "loaded table: table name")
	DirAccess.remove_absolute(path)
	if FileAccess.file_exists(path + ".uid"):
		DirAccess.remove_absolute(path + ".uid")
