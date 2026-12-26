extends Node
## Measurement of City Maps (REQ-3, REQ-22, REQ-23, REQ-24, REQ-32): the five rows of the concept,
## the first drive and the memory of the squares, as Expected | Measured.
## Run with a window: godot --path unit-test-projects/city-maps res://scenes/measure_gd.tscn
## Liechtenstein is not committed: copy liechtenstein.osm.pbf from download.geofabrik.de to user://.
## The baseline of the last two rows is the same view without a change, measured in the same run.

const VADUZ := "user://liechtenstein.osm.pbf"
const GENERATED := "user://city_maps_measure.osm"
const RUNS := 5
const FRAMES := 300

var _nodes: PackedStringArray = []
var _ways: PackedStringArray = []


func _ready() -> void:
	print("Check | Expected | Measured")
	_write_town()
	var options := OSMOptions.new()
	options.center_latitude = 47.1392
	options.center_longitude = 9.5215
	options.size = Vector2(2000, 2000)
	var has_vaduz := FileAccess.file_exists(VADUZ)
	if has_vaduz:
		print("2 km of Vaduz from .osm.pbf (REQ-22) | at most 0.2 s | %.3f s" % _load_seconds(VADUZ, options))
	else:
		print("2 km of Vaduz from .osm.pbf (REQ-22) | at most 0.2 s | skipped: %s is missing" % VADUZ)
	var size: float = FileAccess.get_file_as_bytes(GENERATED).size() / 1000000.0
	print("2 km from .osm, 50,000 points, %.1f MB (REQ-22) | at most 0.6 s | %.3f s" % [size, _load_seconds(GENERATED, null)])
	var path := VADUZ if has_vaduz else GENERATED
	var before := OS.get_static_memory_usage()
	var town := OSMDeserializer.deserialize_from_file(path, options if has_vaduz else null)
	var used := (OS.get_static_memory_usage() - before) / 1000000.0
	var town_name := "Vaduz" if has_vaduz else "the generated town"
	print("Data of 2 km of %s, %d features (REQ-3, REQ-23) | at most 1 MB | %.2f MB" % [town_name, town.get_feature_count(), used])
	if DisplayServer.get_name() == "headless":
		print("First drive, squares not prepared (REQ-24) | baseline first | needs a window")
		print("Moving the camera (REQ-24) | baseline first | needs a window")
		print("A new color every frame (REQ-32) | baseline first | needs a window")
		print("Squares of the whole town (REQ-24) | a number, the limit follows from it | needs a window")
	else:
		await _measure_frames(town)
	DirAccess.remove_absolute(GENERATED)
	get_tree().quit()


func _load_seconds(path: String, options: OSMOptions) -> float:
	var times: Array[int] = []
	for i in RUNS:
		var start := Time.get_ticks_usec()
		var _town := OSMDeserializer.deserialize_from_file(path, options)
		times.append(Time.get_ticks_usec() - start)
	times.sort()
	@warning_ignore("integer_division")
	return times[RUNS / 2] / 1000000.0


func _measure_frames(town: OpenStreetMap) -> void:
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	var camera := Camera2D.new()
	add_child(camera)
	camera.make_current()
	for i in 10:
		await get_tree().process_frame
	var memory := OS.get_static_memory_usage()
	var buffers := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_BUFFER_MEM_USED)
	var city := OpenStreetMap2D.new()
	city.map = town
	city.pixels_per_meter = 2.0
	add_child(city)
	# The first picture is part of loading. Everything the camera reaches after it is prepared during the drive.
	for i in 30:
		await get_tree().process_frame
	# This drive also prepares the squares of the whole circle, so the baseline and the runs below draw the same.
	var first := await _frame_times(camera, city, true, false)
	var still := await _frame_times(camera, city, false, false)
	print("First drive, squares not prepared (REQ-24) | baseline %s | %s" % [still, first])
	var moving := await _frame_times(camera, city, true, false)
	print("Moving the camera (REQ-24) | baseline %s | %s" % [still, moving])
	var colored := await _frame_times(camera, city, false, true)
	print("A new color every frame (REQ-32) | baseline %s | %s" % [still, colored])
	await _visit_town(camera, city)
	memory = OS.get_static_memory_usage() - memory
	buffers = RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_BUFFER_MEM_USED) - buffers
	print("Squares of the whole town (REQ-24) | a number, the limit follows from it | %.2f MB, on the graphics card %.2f MB" % [memory / 1000000.0, buffers / 1000000.0])


# Stops at every part of the town until its squares are there: at least one is prepared per frame.
func _visit_town(camera: Camera2D, city: OpenStreetMap2D) -> void:
	var area := Rect2(city.map.get_bounds().position * city.pixels_per_meter, city.map.get_bounds().size * city.pixels_per_meter)
	var y := area.position.y
	while y <= area.end.y:
		var x := area.position.x
		while x <= area.end.x:
			camera.position = Vector2(x, y)
			for i in 40:
				await get_tree().process_frame
			x += 500.0
		y += 500.0


# Median and worst frame of FRAMES frames. A jerk shows in the worst one.
func _frame_times(camera: Camera2D, city: OpenStreetMap2D, move: bool, recolor: bool) -> String:
	camera.position = Vector2.ZERO
	await get_tree().process_frame
	await get_tree().process_frame
	var times: Array[int] = []
	var last := Time.get_ticks_usec()
	for i in FRAMES:
		if move:
			camera.position = Vector2.from_angle(TAU * i / FRAMES) * 1000.0 - Vector2(1000, 0)
		if recolor:
			city.set_color_override(OpenStreetMap2D.COLOR_CATEGORY_BUILDINGS, Color.from_hsv(float(i) / FRAMES, 0.4, 0.8))
		await get_tree().process_frame
		var now := Time.get_ticks_usec()
		times.append(now - last)
		last = now
	city.clear_color_override(OpenStreetMap2D.COLOR_CATEGORY_BUILDINGS)
	times.sort()
	@warning_ignore("integer_division")
	return "median %.2f ms, worst %.2f ms" % [times[FRAMES / 2] / 1000.0, times[FRAMES - 1] / 1000.0]


# A town of 2 km for the measurement: 400 streets and 5,000 houses, 50,000 points, as .osm like an export.
func _write_town() -> void:
	for street in 400:
		var corners: Array = []
		for i in 12:
			var along := -990.0 + i * 180.0
			var across := -990.0 + (street % 200) * 9.9
			corners.append(Vector2(along, across) if street < 200 else Vector2(across, along))
		_add_way(corners, '  <tag k="highway" v="residential"/>\n', false)
	for house in 5000:
		@warning_ignore("integer_division")
		var at := Vector2(-990.0 + (house % 71) * 28.0, -990.0 + (house / 71) * 28.0)
		var corners: Array = []
		for offset: Vector2 in [Vector2(0, 0), Vector2(8, 0), Vector2(16, 0), Vector2(16, 6), Vector2(16, 12), Vector2(8, 12), Vector2(4, 10), Vector2(0, 12), Vector2(0, 6)]:
			corners.append(at + offset)
		_add_way(corners, '  <tag k="building" v="yes"/>\n', true)
	var file := FileAccess.open(GENERATED, FileAccess.WRITE)
	file.store_string('<?xml version="1.0" encoding="UTF-8"?>\n<osm version="0.6">\n%s\n%s\n</osm>\n' % ["\n".join(_nodes), "\n".join(_ways)])
	file.close()


func _add_way(corners: Array, tag: String, closed: bool) -> void:
	var text := ' <way id="%d" version="1">\n' % (100000 + _ways.size())
	var first := _nodes.size() + 1
	for corner: Vector2 in corners:
		var id := _nodes.size() + 1
		_nodes.append(' <node id="%d" version="1" timestamp="2026-01-01T00:00:00Z" lat="%.7f" lon="%.7f"/>' % [id, 47.0 + corner.y * 90e-7, 9.0 + corner.x * 132e-7])
		text += '  <nd ref="%d"/>\n' % id
	if closed:
		text += '  <nd ref="%d"/>\n' % first
	_ways.append(text + tag + ' </way>')
