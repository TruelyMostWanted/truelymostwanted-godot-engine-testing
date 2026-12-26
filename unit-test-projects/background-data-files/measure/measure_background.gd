extends SceneTree
## Measures loading and saving large data files in the background, and paging a large file (#919, numbers of #866).
## Run headless, after an import of the project, with nothing else busy on the machine:
##   godot --headless --path unit-test-projects/background-data-files -s res://measure/measure_background.gd
## The same script runs on the engine before the feature: that run gives the values of BASELINE.
## A value more than 15 % above its expected value is named; only on the machine of the limits (Ryzen 9 9900X) it fails.

const DIR := "user://background_data_files_measure"
const COUNT := 100000
const SMALL_COUNT := 10000
const RUNS := 3
const BUDGET_MSEC := 8
const LONG_BUDGET_MSEC := 30
const MACHINE := "9900X"
## Measured with the engine before the feature on a Ryzen 9 9900X, in milliseconds and MiB. A missing row: "baseline first".
## Engine 270053a25, 2026-12-25, medians: 3 runs on an idle machine, REQ-24 of 5 runs (468 to 586 ms) at about 40 % CPU load.
const BASELINE := {
	"REQ-16": 4.1,
	"REQ-24": 524.0,
	"REQ-32": 79.5,
	"REQ-35 json": 15.6,
	"REQ-35 yaml": 18.2,
	"REQ-35 toml": 21.6,
	"REQ-35 ini": 23.4,
	"REQ-35 xml": 20.9,
}
## REQ-33 and REQ-34, in milliseconds.
const LIMITS := {
	"REQ-33 all rows": 78.5,
	"REQ-33 middle page": 11.9,
	"REQ-33 first page, cold": 209.0,
	"REQ-34 json plain": 24.5,
	"REQ-34 yaml plain": 33.0,
	"REQ-34 csv plain": 98.0,
	"REQ-34 json typed": 123.0,
	"REQ-34 yaml typed": 151.0,
	"REQ-34 csv typed": 234.0,
}

const ItemScript := preload("res://scripts/gd/item.gd")


## Runs after the nodes of a frame: ends the work time of the frame.
class Probe extends Node:
	var on_frame_end: Callable

	func _process(_delta: float) -> void:
		on_frame_end.call()


var _frame_start_usec: int = 0
var _longest_usec: int = 0
var _failed: int = 0


func _initialize() -> void:
	# A game at 60 frames per second: the budget of a load is a part of each frame.
	Engine.max_fps = 60
	# Connected first: runs before the build of a load in the same signal.
	process_frame.connect(func() -> void: _frame_start_usec = Time.get_ticks_usec())
	var probe := Probe.new()
	probe.process_priority = 1000 # After every other node.
	probe.on_frame_end = func() -> void: _longest_usec = maxi(_longest_usec, Time.get_ticks_usec() - _frame_start_usec)
	root.add_child(probe)
	_run.call_deferred()


func _path(name: String, format: String) -> String:
	return "%s/%s.%s" % [DIR, name, format]


func _new_list() -> Array:
	return Array([], TYPE_OBJECT, &"Resource", ItemScript)


func _ms_since(start_usec: int) -> float:
	return (Time.get_ticks_usec() - start_usec) / 1000.0


func _median(values: Array) -> float:
	values.sort()
	return values[values.size() >> 1]


## Line by line: the writer of the file must not raise the peak memory before the first load.
func _write_items(path: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_line("[")
	for id: int in COUNT:
		var end := "," if id < COUNT - 1 else ""
		file.store_line("{\"id\":%d,\"name\":\"Item %d\",\"price\":%d}%s" % [id, id, id % 100, end])
	file.store_line("]")
	file.close()


func _row(name: String, expected: Variant, measured: float, unit: String = "ms") -> void:
	var expected_text := "baseline first"
	if expected != null:
		expected_text = "%.1f %s" % [expected, unit]
	print("| %s | %s | %.1f %s |" % [name, expected_text, measured, unit])
	if expected == null or measured <= expected * 1.1:
		return
	if measured <= expected * 1.15:
		print("  ACCEPTED  %s is up to 15 %% above its expected value" % name)
	elif OS.get_processor_name().contains(MACHINE):
		_failed += 1
		printerr("  FAIL  %s is more than 15 %% above its expected value" % name)
	else:
		print("  ABOVE  %s, the values are those of a %s" % [name, MACHINE])


func _wait(request: LoadRequest) -> void:
	while request.is_running():
		await process_frame
	if not request.is_finished():
		_failed += 1
		printerr("  FAIL  the request of %s did not finish" % request.get_name())


## One background load of the large file. Returns [wall time, longest frame] in milliseconds.
func _load_in_background(items: Array, budget_msec: int) -> Array[float]:
	await process_frame
	_longest_usec = 0
	var start := Time.get_ticks_usec()
	var request := JSONDeserializer.request_deserialize_from_file_into(_path("items", "json"), items)
	if budget_msec != BUDGET_MSEC:
		request.set(&"frame_budget_msec", budget_msec)
	await _wait(request)
	var wall := _ms_since(start)
	await process_frame # The last frame of the load has ended.
	if items.size() != COUNT:
		_failed += 1
		printerr("  FAIL  %d of %d records loaded" % [items.size(), COUNT])
	return [wall, _longest_usec / 1000.0]


func _measure_load() -> Array:
	var walls: Array = []
	var frames: Array = []
	var items := _new_list()
	var before := OS.get_static_memory_usage()
	for run: int in RUNS:
		items = _new_list()
		var result: Array[float] = await _load_in_background(items, BUDGET_MSEC)
		if run == 0: # Only the first load of the process has a peak of its own.
			_row("REQ-32: peak memory while 100,000 records load (desktop)", BASELINE.get("REQ-32"), (OS.get_static_memory_peak_usage() - before) / 1048576.0, "MiB")
		walls.append(result[0])
		frames.append(result[1])
	var longest := _median(frames)
	_row("REQ-15: longest frame at the default budget of 8 ms", float(BUDGET_MSEC), longest)
	_row("REQ-16: longest frame while 100,000 records load", BASELINE.get("REQ-16"), longest)

	if not &"frame_budget_msec" in LoadRequest.new():
		print("| REQ-17: load with %d ms per frame | faster than %.1f ms | no frame_budget_msec in this engine |" % [LONG_BUDGET_MSEC, _median(walls)])
		return items
	var long_walls: Array = []
	for run: int in RUNS:
		var result: Array[float] = await _load_in_background(_new_list(), LONG_BUDGET_MSEC)
		long_walls.append(result[0])
	var default_wall := _median(walls)
	var long_wall := _median(long_walls)
	print("| REQ-17: load with %d ms per frame | faster than %.1f ms | %.1f ms |" % [LONG_BUDGET_MSEC, default_wall, long_wall])
	if long_wall >= default_wall:
		_failed += 1
		printerr("  FAIL  REQ-17: more time per frame did not finish the load sooner")
	return items


## The pause is the longest frame of the save: the engine before the feature copies the values one frame after the call,
## the feature inside the call.
func _measure_save(items: Array) -> void:
	var pauses: Array = []
	for run: int in RUNS:
		await process_frame
		_longest_usec = 0
		var request := JSONSerializer.request_serialize_to_file(_path("saved", "json"), items)
		await _wait(request)
		await process_frame # The last frame of the save has ended.
		pauses.append(_longest_usec / 1000.0)
	_row("REQ-24: pause at the start of a save of 100,000 records", BASELINE.get("REQ-24"), _median(pauses))


func _measure_paging() -> void:
	var first: Array = []
	var all: Array = []
	var middle: Array = []
	for run: int in RUNS:
		var view := DataTableView.new()
		var start := Time.get_ticks_usec()
		view.open(_path("items", "json"))
		while view.is_loading() and view.get_table().get_row_count() == 0:
			await process_frame
		first.append(_ms_since(start))
		while view.is_loading():
			await process_frame
		all.append(_ms_since(start))
		if view.get_row_count() != COUNT:
			_failed += 1
			printerr("  FAIL  REQ-33: %d of %d rows counted" % [view.get_row_count(), COUNT])
		start = Time.get_ticks_usec()
		view.page = view.get_page_count() >> 1
		middle.append(_ms_since(start))
		view.close()
	_row("REQ-33: paging 100,000 JSON records, all rows", LIMITS["REQ-33 all rows"], _median(all))
	_row("REQ-33: paging 100,000 JSON records, middle page", LIMITS["REQ-33 middle page"], _median(middle))
	_row("REQ-33: paging 100,000 JSON records, first page, cold", LIMITS["REQ-33 first page, cold"], first[0])


func _write_file(format: String, name: String, value: Variant) -> void:
	var error: int = ClassDB.class_call_static(format.to_upper() + "Serializer", &"serialize_to_file", _path(name, format), value)
	if error != OK:
		_failed += 1
		printerr("  FAIL  %s is not written: %s" % [_path(name, format), error_string(error)])


## The median time of a direct load of [param name] in milliseconds, into a typed list with [param typed].
func _direct_load_ms(format: String, name: String, typed: bool) -> float:
	var deserializer := format.to_upper() + "Deserializer"
	var times: Array = []
	for run: int in RUNS:
		var items := _new_list()
		var records: Variant = items
		var start := Time.get_ticks_usec()
		if typed:
			ClassDB.class_call_static(deserializer, &"deserialize_from_file_into", _path(name, format), items)
		else:
			records = ClassDB.class_call_static(deserializer, &"deserialize_from_file", _path(name, format), null)
		times.append(_ms_since(start))
		if not records is Array or records.size() != SMALL_COUNT:
			_failed += 1
			printerr("  FAIL  %s did not load %d records" % [_path(name, format), SMALL_COUNT])
	return _median(times)


func _measure_direct_loads() -> void:
	var records: Array = range(SMALL_COUNT).map(func(id: int) -> Dictionary: return {"id": id, "name": "Item %d" % id, "price": id % 100})
	for format: String in ["json", "yaml", "csv"]:
		_write_file(format, "small", records)
		for typed: bool in [false, true]:
			var kind := "typed" if typed else "plain"
			_row("REQ-34: %s, 10,000 records, %s" % [format, kind], LIMITS["REQ-34 %s %s" % [format, kind]], _direct_load_ms(format, "small", typed))

	var nested: Array = range(SMALL_COUNT).map(func(id: int) -> Dictionary:
		return {"id": id, "name": "Item %d" % id, "stats": {"power": id % 7, "sizes": [1, 2, 3]}, "tags": ["a", "b"]})
	for format: String in ["json", "yaml", "toml", "ini", "xml"]:
		_write_file(format, "nested", nested)
		_row("REQ-35: %s, 10,000 nested records" % format, BASELINE.get("REQ-35 " + format), _direct_load_ms(format, "nested", false))


func _run() -> void:
	# Headless a frame sleeps about 7 ms by default: too coarse for the times here.
	OS.low_processor_usage_mode_sleep_usec = 100
	DirAccess.make_dir_recursive_absolute(DIR)
	_write_items(_path("items", "json"))
	print("Engine: %s, processor: %s" % [Engine.get_version_info().string, OS.get_processor_name()])
	print("| Measurement | Expected | Measured |")
	print("|---|---|---|")
	var items: Array = await _measure_load()
	print("| REQ-32: peak memory while 100,000 records load (web) | baseline first | not measured: needs a web export |")
	await _measure_save(items)
	Engine.max_fps = 0
	await _measure_paging()
	_measure_direct_loads()
	for file: String in DirAccess.get_files_at(DIR):
		DirAccess.remove_absolute(DIR + "/" + file)
	DirAccess.remove_absolute(DIR)
	quit(0 if _failed == 0 else 1)
