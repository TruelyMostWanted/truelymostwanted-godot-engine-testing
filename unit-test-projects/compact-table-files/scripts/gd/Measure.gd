extends Node
## Measurement of Compact Table Files: the item log of #917 with 9 fields. Prints Case | Expected | Measured, times are the median of 5 runs.
## Run it alone with an editor or debug build: a release build does not count the memory.
## Not here, because no script can do it: Save of a changed file in the Tables dock, and the added size of the engine.

const LARGE: int = 100000
const SMALL: int = 1000
const RUNS: int = 5
const DIR := "user://compact_table_files_measure"
const NAMES: Array[String] = ["Iron Sword", "Hunting Bow", "Battle Axe", "Oak Shield", "Healing Potion", "Mana Potion", "Leather Boots", "Silver Ring", "Fire Staff", "Steel Helmet"]
const CATEGORIES: Array[String] = ["weapon", "armor", "potion", "jewelry", "quest item"]
const PLACES: Array[String] = ["cave", "forest", "castle", "old mine", "harbor", "desert"]

var _drops: Array[DroppedItem] = []
var _sampling: bool = false
var _highest: int = 0


func _ready() -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	_make_drops()
	_measure_files()
	_measure_binary()
	_measure_parquet()
	_measure_group_sizes()
	for file in DirAccess.get_files_at(DIR):
		DirAccess.remove_absolute(DIR.path_join(file))
	DirAccess.remove_absolute(DIR)
	get_tree().quit()


func _make_drops() -> void:
	var random := RandomNumberGenerator.new()
	random.seed = 917
	for index in LARGE:
		var item := DroppedItem.new()
		item.id = index
		item.item_name = NAMES[random.randi() % NAMES.size()]
		item.price = random.randi_range(1, 5000)
		item.count = random.randi_range(1, 20)
		item.active = random.randi() % 2 == 0
		item.category = CATEGORIES[random.randi() % CATEGORIES.size()]
		item.weight = random.randi_range(1, 400) * 0.25
		item.description = "Found in the %s" % PLACES[random.randi() % PLACES.size()]
		item.level = random.randi_range(1, 60)
		_drops.append(item)


func _print_row(case: String, expected: String, measured: String) -> void:
	print("| %s | %s | %s |" % [case, expected, measured])


func _median_msec(run: Callable) -> float:
	var times: Array[int] = []
	for _run in RUNS:
		var start: int = Time.get_ticks_usec()
		run.call()
		times.append(Time.get_ticks_usec() - start)
	times.sort()
	@warning_ignore("integer_division")
	return times[RUNS / 2] / 1000.0


# The most memory that a call needs on top of what is there. A thread looks all the time, because the peak is inside of a call.
func _peak_mib(run: Callable) -> float:
	var before: int = OS.get_static_memory_usage()
	_highest = before
	_sampling = true
	var thread := Thread.new()
	thread.start(_sample)
	run.call()
	_sampling = false
	thread.wait_to_finish()
	return (_highest - before) / 1048576.0


func _sample() -> void:
	while _sampling:
		_highest = maxi(_highest, OS.get_static_memory_usage())


func _size_mb(path: String) -> float:
	return FileAccess.get_size(path) / 1000000.0


func _write_one_by_one(path: String, count: int, options: ParquetOptions) -> void:
	var writer := ParquetWriter.open(path, options)
	for index in count:
		var item: DroppedItem = _drops[index]
		writer.write_record({ "id": item.id, "item_name": item.item_name, "price": item.price, "count": item.count, "active": item.active, "category": item.category, "weight": item.weight, "description": item.description, "level": item.level })
	writer.close()


func _measure_files() -> void:
	print("Files, %d records" % LARGE)
	CSVSerializer.serialize_to_file(DIR + "/log.csv", _drops)
	ParquetSerializer.serialize_to_file(DIR + "/log.parquet", _drops)
	var csv: float = _size_mb(DIR + "/log.csv")
	var parquet: float = _size_mb(DIR + "/log.parquet")
	_print_row("CSV file", "8.33 MB in #917", "%.2f MB" % csv)
	_print_row("REQ-10: Parquet file, zstd", "at most 2.08 MB", "%.2f MB" % parquet)
	_print_row("REQ-10: Parquet file, part of the CSV file", "at most 25 %", "%.1f %%" % (parquet / csv * 100.0))


func _measure_binary() -> void:
	print("Binary files, %d records" % LARGE)
	for order: BinaryLayout.StorageOrder in [BinaryLayout.ORDER_RECORDS, BinaryLayout.ORDER_FIELDS]:
		var path := DIR + "/log_%d.bin" % order
		var label: String = "field order" if order == BinaryLayout.ORDER_FIELDS else "record order"
		var layout := BinaryLayout.create_from_class(DroppedItem)
		layout.order = order
		BinaryRecordSerializer.serialize_to_file(path, _drops, layout)
		var one_field: float = _median_msec(func() -> void: BinaryRecordReader.open(path, layout).read_field_values("level"))
		var target: Array[DroppedItem] = []
		var all_records: float = _median_msec(func() -> void: BinaryRecordDeserializer.deserialize_from_file_into(path, target, layout))
		var one_value: float = _median_msec(func() -> void:
			var writer := BinaryRecordWriter.open_existing(path, layout)
			writer.overwrite_value(50000, "price", 20)
			writer.close())
		var whole_file: float = _median_msec(func() -> void: BinaryRecordSerializer.serialize_to_file(path, _drops, layout))
		var is_goal: bool = order == BinaryLayout.ORDER_FIELDS
		_print_row("REQ-4: one number field, %s" % label, "at most 22 ms" if is_goal else "baseline first", "%.2f ms" % one_field)
		_print_row("REQ-4: all records, %s" % label, "baseline first", "%.2f ms" % all_records)
		_print_row("REQ-4: all records / one field, %s" % label, "at least 10" if is_goal else "baseline first", "%.1f" % (all_records / one_field))
		_print_row("REQ-27: one value overwritten, %s" % label, "baseline first", "%.2f ms" % one_value)
		_print_row("REQ-27: the whole file written, %s" % label, "baseline first", "%.2f ms" % whole_file)


func _measure_parquet() -> void:
	print("Parquet file, %d records" % LARGE)
	var path := DIR + "/log.parquet"
	var target: Array[DroppedItem] = []
	var one_column := ParquetOptions.new()
	one_column.columns = ["level"]
	_print_row("REQ-11: all records", "baseline first", "%.2f ms" % _median_msec(func() -> void: ParquetDeserializer.deserialize_from_file_into(path, target)))
	_print_row("REQ-11: all records, only the column level", "baseline first", "%.2f ms" % _median_msec(func() -> void: ParquetDeserializer.deserialize_from_file_into(path, target, one_column)))
	_print_row("REQ-11: one column alone", "baseline first", "%.2f ms" % _median_msec(func() -> void: ParquetReader.open(path).read_column_values("level")))
	target.clear()
	_print_row("REQ-13: memory, written one by one", "baseline first", "%.2f MiB" % _peak_mib(_write_one_by_one.bind(path, LARGE, null)))
	_print_row("REQ-13: memory, read one by one", "baseline first", "%.2f MiB" % _peak_mib(func() -> void:
		var reader := ParquetReader.open(path)
		while not reader.is_eof():
			reader.read_record()))


# REQ-32: 3 group sizes, 2 tables, 4 numbers each.
func _measure_group_sizes() -> void:
	print("REQ-32: group sizes, zstd")
	for count: int in [SMALL, LARGE]:
		for group_size: int in [500, 5000, 65536]:
			var path := DIR + "/groups.parquet"
			var label: String = "%d records, groups of %d" % [count, group_size]
			var options := ParquetOptions.new()
			options.records_per_group = group_size
			var memory: float = _peak_mib(_write_one_by_one.bind(path, count, options))
			var target: Array[DroppedItem] = []
			var all_records: float = _median_msec(func() -> void: ParquetDeserializer.deserialize_from_file_into(path, target))
			@warning_ignore("integer_division")
			var middle: int = count / 2
			var one_record: float = _median_msec(func() -> void:
				var reader := ParquetReader.open(path)
				reader.seek_record(middle)
				reader.read_record())
			_print_row("%s: file size" % label, "baseline first", "%.3f MB" % _size_mb(path))
			_print_row("%s: all records loaded" % label, "baseline first", "%.2f ms" % all_records)
			_print_row("%s: one record in the middle" % label, "baseline first", "%.2f ms" % one_record)
			_print_row("%s: memory while writing" % label, "baseline first", "%.2f MiB" % memory)
