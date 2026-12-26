extends FeatureTest
## Checks of Compact Table Files: BinaryLayout.order, BinaryRecordReader, BinaryRecordWriter, and the Parquet classes.
## Every message starts with its requirement of #1035. Same checks as scripts/cs/Test.cs. The numbers come from Measure.gd.

const PARQUET := "user://compact_table_files.parquet"
const BINARY := "user://compact_table_files.bin"
const MAX_FRAMES := 2000

# Parquet files of another writer. "level" holds 3 and 7. The engine cannot read "tags": its compression, encoding, type or nesting.
const LZ4_FILE := "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502193c4806736368656d611504001504250218056c6576656c0015042502180474616773001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c150419150019180474616773150a1604164e164e26080000164e160400006900000050415231"
const DELTA_FILE := "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502193c4806736368656d611504001504250218056c6576656c0015042502180474616773001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c150419150a1918047461677315001604164e164e26080000164e160400006900000050415231"
const FLOAT_FILE := "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502193c4806736368656d611504001504250218056c6576656c0015082502180474616773001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c15081915001918047461677315001604164e164e26080000164e160400006900000050415231"
const NESTED_FILE := "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502194c4806736368656d611504001504250218056c6576656c003502180474616773150200150c25041807656c656d656e74001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c150c1915001928047461677307656c656d656e7415001604164e164e26080000164e160400007f00000050415231"


func _run_tests() -> void:
	_test_binary_orders()
	_test_overwrite()
	_test_refused_values()
	_test_parquet_round_trip()
	_test_parquet_table()
	_test_missing_values()
	_test_nested_value()
	_test_broken_files()
	_test_unreadable_columns()
	await _test_background()
	DirAccess.remove_absolute(PARQUET)
	DirAccess.remove_absolute(BINARY)


func _make_drop(id: int, item_name: String, level: int, price: int) -> DroppedItem:
	var item := DroppedItem.new()
	item.id = id
	item.item_name = item_name
	item.level = level
	item.price = price
	item.active = level > 1
	item.category = "Größe"
	item.weight = price * 0.25
	item.description = "Found in a cave"
	return item


func _make_drops() -> Array[DroppedItem]:
	return [_make_drop(1, "Sword", 3, 10), _make_drop(2, "Bow", 7, 15), _make_drop(3, "Axe", 1, 12)]


func _to_text(drops: Array[DroppedItem]) -> String:
	var lines := PackedStringArray()
	for item in drops:
		lines.append("%d %s %d %d %s %s %.2f %s %d" % [item.id, item.item_name, item.price, item.count, item.active, item.category, item.weight, item.description, item.level])
	return "\n".join(lines)


# Two records per block, so that three records need two blocks.
func _make_layout(order: BinaryLayout.StorageOrder) -> BinaryLayout:
	var layout := BinaryLayout.create_from_class(DroppedItem)
	layout.order = order
	layout.records_per_block = 2
	return layout


func _write_bytes(path: String, bytes: PackedByteArray) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_buffer(bytes)
	file.close()


func _test_binary_orders() -> void:
	var sizes: Array[int] = []
	for order: BinaryLayout.StorageOrder in [BinaryLayout.ORDER_RECORDS, BinaryLayout.ORDER_FIELDS]:
		var layout := _make_layout(order)
		var label: String = "order %d" % order
		expect_equal(BinaryRecordSerializer.serialize_to_file(BINARY, _make_drops(), layout), OK, "REQ-1, %s: written" % label)
		sizes.append(FileAccess.get_file_as_bytes(BINARY).size())
		var back: Array[DroppedItem] = []
		expect_equal(BinaryRecordDeserializer.deserialize_from_file_into(BINARY, back, layout), OK, "REQ-1, %s: read" % label)
		expect_equal(_to_text(back), _to_text(_make_drops()), "REQ-1, %s: the same records" % label)

		var reader := BinaryRecordReader.open(BINARY, layout)
		expect_equal(reader.read_field_values("level"), PackedInt64Array([3, 7, 1]), "REQ-3, %s: one field" % label)
		expect_equal(reader.read_field_values("level", 1, 2), PackedInt64Array([7, 1]), "REQ-3, %s: a part over two blocks" % label)
		expect_equal(reader.read_field_values("item_name", 1, 1), PackedStringArray(["Bow"]), "REQ-3, %s: a part of a text field" % label)
		expect_equal(reader.seek_record(2), OK, "REQ-5, %s: jump forward" % label)
		expect_equal(reader.read_record().item_name, "Axe", "REQ-5, %s: the last record" % label)
		expect_equal(reader.seek_record(0), OK, "REQ-5, %s: jump back" % label)
		expect_equal(reader.read_record().item_name, "Sword", "REQ-5, %s: the first record" % label)
		reader.close()
	expect_equal(sizes[1], sizes[0], "REQ-1: both files have the same size")


func _test_overwrite() -> void:
	for order: BinaryLayout.StorageOrder in [BinaryLayout.ORDER_RECORDS, BinaryLayout.ORDER_FIELDS]:
		var layout := _make_layout(order)
		var label: String = "order %d" % order
		BinaryRecordSerializer.serialize_to_file(BINARY, _make_drops(), layout)
		var before := FileAccess.get_file_as_bytes(BINARY)
		var writer := BinaryRecordWriter.open_existing(BINARY, layout)
		expect_equal(writer.overwrite_value(1, "price", 20), OK, "REQ-27, %s: one value" % label)
		expect(not FileAccess.file_exists(BINARY + ".tmp"), "REQ-27, %s: no second file" % label)
		expect_equal(writer.close(), OK, "REQ-27, %s: closed" % label)
		var after := FileAccess.get_file_as_bytes(BINARY)
		expect_equal(after.size(), before.size(), "REQ-27, %s: the same size" % label)
		var changed: int = 0
		for index in before.size():
			if after[index] != before[index]:
				changed += 1
		expect_equal(changed, 1, "REQ-27, %s: only the low byte of 15 and 20 differs" % label)
		var reader := BinaryRecordReader.open(BINARY, layout)
		expect_equal(reader.read_field_values("price"), PackedInt64Array([10, 20, 12]), "REQ-27, %s: the new price" % label)
		reader.close()


func _test_refused_values() -> void:
	for order: BinaryLayout.StorageOrder in [BinaryLayout.ORDER_RECORDS, BinaryLayout.ORDER_FIELDS]:
		var layout := _make_layout(order)
		var label: String = "order %d" % order
		BinaryRecordSerializer.serialize_to_file(BINARY, _make_drops(), layout)
		var before := FileAccess.get_file_as_bytes(BINARY)
		var writer := BinaryRecordWriter.open_existing(BINARY, layout)
		# overwrite_value() prints each error.
		Engine.print_error_messages = false
		var wrong_type := writer.overwrite_value(1, "price", "a lot")
		var too_long := writer.overwrite_value(1, "item_name", "x".repeat(33))
		var too_long_message := writer.get_result().get_error_message()
		var outside := writer.overwrite_value(3, "price", 20)
		Engine.print_error_messages = true
		writer.close()
		expect_equal(wrong_type, ERR_INVALID_DATA, "REQ-28, %s: a text for a number" % label)
		expect_equal(too_long, ERR_INVALID_DATA, "REQ-28, %s: a text of 33 bytes for 32" % label)
		expect(too_long_message.contains("\"item_name\" in record 1: the text has 33 bytes, the field has 32"), "REQ-28, %s: the message names the text" % label)
		expect_equal(outside, ERR_PARAMETER_RANGE_ERROR, "REQ-28, %s: a record after the last one" % label)
		expect_equal(FileAccess.get_file_as_bytes(BINARY), before, "REQ-28, %s: no byte changed" % label)

		var cut := before.slice(0, -3)
		_write_bytes(BINARY, cut)
		writer = BinaryRecordWriter.open_existing(BINARY, layout)
		expect(not writer.is_open(), "REQ-28, %s: a file of the wrong size does not open" % label)
		expect_equal(writer.get_result().get_error(), ERR_FILE_CORRUPT, "REQ-28, %s: the wrong size is the reason" % label)
		expect_equal(FileAccess.get_file_as_bytes(BINARY), cut, "REQ-28, %s: the cut file stays" % label)


func _test_parquet_round_trip() -> void:
	expect_equal(ParquetSerializer.serialize_to_file(PARQUET, _make_drops()), OK, "REQ-6: a list of objects is written")
	var back: Array[DroppedItem] = []
	expect_equal(ParquetDeserializer.deserialize_from_file_into(PARQUET, back), OK, "REQ-6: a list of objects is read")
	expect_equal(_to_text(back), _to_text(_make_drops()), "REQ-6: the same objects")

	var records: Array = [
		{ "item_name": "Sword", "level": 3, "weight": 2.5, "rare": true },
		{ "item_name": "Größe", "level": -7, "weight": 0.1, "rare": false },
	]
	var read_records: Variant = ParquetDeserializer.deserialize(ParquetSerializer.serialize(records))
	expect_equal(read_records, records, "REQ-6: the same records")
	expect_equal(typeof(read_records[1].level), TYPE_INT, "REQ-6: a whole number stays an int")
	expect_equal(typeof(read_records[0].weight), TYPE_FLOAT, "REQ-6: a float stays a float")
	expect_equal(typeof(read_records[0].rare), TYPE_BOOL, "REQ-6: a bool stays a bool")

	# Two groups for three records.
	var options := ParquetOptions.new()
	options.records_per_group = 2
	ParquetSerializer.serialize_to_file(PARQUET, _make_drops(), options)
	var reader := ParquetReader.open(PARQUET)
	expect_equal(reader.seek_record(2), OK, "REQ-5: jump into the second group")
	expect_equal(reader.read_record().item_name, "Axe", "REQ-5: the last record")
	expect_equal(reader.seek_record(1), OK, "REQ-5: jump back")
	expect_equal(reader.read_record().item_name, "Bow", "REQ-5: a record of the first group")
	reader.close()


func _test_parquet_table() -> void:
	var table := DataTable.new()
	table.add_column("item_name", TYPE_STRING)
	table.add_column("level", TYPE_INT)
	table.add_column("weight", TYPE_FLOAT)
	table.add_row({ "item_name": "Sword", "level": 3, "weight": 2.5 })
	table.add_row({ "item_name": "Bow", "weight": 1.0 })
	var back := DataTable.new()
	expect_equal(ParquetDeserializer.deserialize_into(ParquetSerializer.serialize(table), back), OK, "REQ-6: a table is read")
	expect_equal(back.get_column_types(), table.get_column_types(), "REQ-6: the columns and types of the table")
	expect_equal(back.get_row_count(), 2, "REQ-6: the rows of the table")
	expect_equal(back.get_cell(0, 1), 3, "REQ-6: a number of the table")
	expect_equal(back.get_cell(1, 0), "Bow", "REQ-6: a text of the table")
	expect(not back.has_cell(1, 1), "REQ-12: an absent cell stays absent")


func _test_missing_values() -> void:
	var records: Array = [{ "item_name": "Sword", "level": 3 }, { "item_name": "Bow" }, { "item_name": "Axe", "level": 7 }]
	expect_equal(ParquetSerializer.serialize_to_file(PARQUET, records), OK, "REQ-12: records with a missing value are written")
	expect_equal(ParquetDeserializer.deserialize_from_file(PARQUET), records, "REQ-12: the name is not in the record")
	var back: Array[DroppedItem] = []
	ParquetDeserializer.deserialize_from_file_into(PARQUET, back)
	expect_equal(back[1].level, 1, "REQ-12: the object keeps the default of its class")
	expect_equal(back[2].level, 7, "REQ-12: the value after it")
	var reader := ParquetReader.open(PARQUET)
	expect_equal(reader.read_column_values("level"), PackedInt64Array([3, 0, 7]), "REQ-12: one column has 0 there")
	expect_equal(reader.get_missing_records("level"), PackedInt64Array([1]), "REQ-12: the number of the missing record")
	reader.close()


func _test_nested_value() -> void:
	var before := FileAccess.get_file_as_bytes(PARQUET)
	var records: Array = [{ "item_name": "Sword" }, { "item_name": "Bow", "effects": [{ "damage": 5 }] }]
	var result := ParquetSerializer.try_serialize_to_file(PARQUET, records)
	expect_equal(result.get_error(), ERR_INVALID_DATA, "REQ-17: a list of objects does not fit")
	expect_equal(result.get_error_variable(), "effects", "REQ-17: the result names the variable")
	expect(result.get_error_message().contains("\"effects\" in record 2 is a list of objects"), "REQ-17: the message names variable and record")
	expect(result.get_error_message().contains("leave it out, or use JSON or SQLite"), "REQ-17: the message names the way out")
	expect_equal(FileAccess.get_file_as_bytes(PARQUET), before, "REQ-17: the old file stays")


func _test_broken_files() -> void:
	var good := ParquetSerializer.serialize(_make_drops())
	var wrong_page := good.duplicate()
	for index in range(4, 12):
		wrong_page[index] = 0xff
	var cases: Array = [
		["a cut file", good.slice(0, -20), ERR_FILE_CORRUPT, "the end of the file is missing"],
		["wrong bytes in a page", wrong_page, ERR_FILE_CORRUPT, "the page at 4 has a broken header"],
		["a text file", "item_name,level".to_utf8_buffer(), ERR_FILE_UNRECOGNIZED, "it is no Parquet file"],
	]
	var target := _make_drops()
	for case: Array in cases:
		_write_bytes(PARQUET, case[1])
		var result := ParquetDeserializer.try_deserialize_from_file_into(PARQUET, target)
		expect_equal(result.get_error(), case[2], "REQ-15, %s: the error" % case[0])
		expect(result.get_error_message().contains(PARQUET), "REQ-15, %s: the message names the file" % case[0])
		expect(result.get_error_message().contains(case[3]), "REQ-15, %s: the message has the reason" % case[0])
	DirAccess.remove_absolute(PARQUET)
	expect_equal(ParquetReader.open(PARQUET).get_result().get_error(), ERR_FILE_NOT_FOUND, "REQ-15: a file that is not there")
	expect_equal(_to_text(target), _to_text(_make_drops()), "REQ-15: the list stays as it was")


func _test_unreadable_columns() -> void:
	var only_level := ParquetOptions.new()
	only_level.columns = ["level"]
	var reasons: Dictionary[String, String] = {
		"uses the compression LZ4": LZ4_FILE,
		"uses the encoding DELTA_BINARY_PACKED": DELTA_FILE,
		"holds values of the type FLOAT": FLOAT_FILE,
		"holds nested values": NESTED_FILE,
	}
	for reason in reasons:
		_write_bytes(PARQUET, reasons[reason].hex_decode())
		var reader := ParquetReader.open(PARQUET)
		expect(reader.is_open(), "REQ-16, %s: the file opens" % reason)
		expect_equal(reader.read_record(), null, "REQ-16, %s: no record" % reason)
		expect_equal(reader.get_result().get_error(), ERR_UNAVAILABLE, "REQ-16, %s: the error" % reason)
		expect(reader.get_result().get_error_message().contains("column \"tags\" " + reason), "REQ-16, %s: the message names the column" % reason)
		reader.close()
		reader = ParquetReader.open(PARQUET, only_level)
		expect_equal(reader.read_records(10), [{ "level": 3 }, { "level": 7 }], "REQ-16, %s: the other column can be read" % reason)
		reader.close()


func _wait(request: LoadRequest) -> void:
	var frames: int = 0
	while request.is_running() and frames < MAX_FRAMES:
		await get_tree().process_frame
		frames += 1


func _test_background() -> void:
	var drops: Array[DroppedItem] = []
	for index in 5000:
		drops.append(_make_drop(index, "Sword", index % 60, index))
	var options := ParquetOptions.new()
	options.records_per_group = 500
	# The function must not hold the request, or both stay in memory.
	var changes: Array[int] = [0]
	var request := ParquetSerializer.request_serialize_to_file(PARQUET, drops, options)
	request.changed.connect(func() -> void: changes[0] += 1)
	expect(request.is_running(), "REQ-14: saving runs in the background")
	await _wait(request)
	expect_equal(request.get_state(), LoadRequest.STATE_FINISHED, "REQ-14: saving finishes")
	expect(changes[0] > 0, "REQ-14: saving reports progress")
	expect_equal(request.get_ratio(), 1.0, "REQ-14: the progress ends at 1")

	var back: Array[DroppedItem] = []
	request = ParquetDeserializer.request_deserialize_from_file_into(PARQUET, back)
	await _wait(request)
	expect_equal(request.get_state(), LoadRequest.STATE_FINISHED, "REQ-14: loading finishes")
	expect_equal(_to_text(back), _to_text(drops), "REQ-14: the same objects")

	var before := FileAccess.get_file_as_bytes(PARQUET)
	request = ParquetSerializer.request_serialize_to_file(PARQUET, _make_drops())
	request.cancel()
	await _wait(request)
	expect_equal(request.get_state(), LoadRequest.STATE_CANCELED, "REQ-14: a canceled save")
	expect_equal(FileAccess.get_file_as_bytes(PARQUET), before, "REQ-14: the old file stays")

	request = ParquetDeserializer.request_deserialize_from_file_into("user://not_there.parquet", back)
	await _wait(request)
	expect_equal(request.get_state(), LoadRequest.STATE_FAILED, "REQ-15: a missing file fails in the background")
	expect_equal(request.get_result().get_error(), ERR_FILE_NOT_FOUND, "REQ-15: the reason")
	expect_equal(back.size(), 5000, "REQ-15: the list stays as it was")
