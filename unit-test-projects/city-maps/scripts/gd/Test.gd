extends "res://scripts/gd/TestNative.gd"
## Full API test of City Maps: OpenStreetMap, OpenStreetMap2D, OpenStreetMapStyle, OpenStreetMapStyleRule,
## OSMDeserializer, OSMOptions and the import. Same tests as scripts/cs/Test.cs.
## The town is invented, see tools/make_town.gd. The checks of the picture need a window: headless they print SKIP.

const TOWN := "res://resources/town.osm"
const TOWN_PBF := "res://resources/town.osm.pbf"
const BROKEN := "res://resources/broken.osm"
const NIGHT: OpenStreetMapStyle = preload("res://resources/night_style.tres")
const CREDIT := "© OpenStreetMap contributors, openstreetmap.org/copyright"
const LATITUDE := 47.0
const LONGITUDE := 9.0
# Meters of one unit of make_town.gd (90e-7 degrees north, 132e-7 degrees east) at 47 degrees on the WGS84 ellipsoid.
const NORTH := 90e-7 * 111170.8
const EAST := 132e-7 * 76056.1
# The built-in look: one color per category, in the order of the enum.
const BUILT_IN: Array[String] = ["", "fad473", "ffffff", "c9a27a", "b9b1a3", "c9b7a6", "93806f", "b9b1a3", "8fbfe0", "8fbfe0", "cfe0b0", "9cc487", "e6dfb4", "f3e2ab", "e6e1d5"]

var _failed_count: int = 0
var _finished_count: int = 0
var _changed_count: int = 0


func _run_tests() -> void:
	_test_defaults()
	_test_import()
	_test_read_files()
	_test_features()
	_test_positions()
	_test_options()
	_test_node()
	_test_colors()
	_test_look()
	_test_credit()
	_test_errors()
	await _test_background()
	await _run_native_tests()
	if DisplayServer.get_name() == "headless":
		print("  SKIP  REQ-7, 8, 9, 12, 15, 29 on the screen: they need a window")
	else:
		await _test_picture()


func _options(size := Vector2.ZERO) -> OSMOptions:
	var options := OSMOptions.new()
	options.center_latitude = LATITUDE
	options.center_longitude = LONGITUDE
	options.size = size
	return options


func _town() -> OpenStreetMap:
	return OSMDeserializer.deserialize_from_file(TOWN_PBF, _options())


# Meters on the map of a place of make_town.gd: x to the east, y to the north.
func _meters(x: float, y: float) -> Vector2:
	return Vector2(x * EAST, -y * NORTH)


func _node(map: OpenStreetMap) -> OpenStreetMap2D:
	var city := OpenStreetMap2D.new()
	city.map = map
	add_child(city)
	return city


func _rule(style: OpenStreetMapStyle, value: String) -> OpenStreetMapStyleRule:
	for rule in style.rules:
		if rule.tag_values.has(value):
			return rule
	return null


func _test_defaults() -> void:
	var rule := OpenStreetMapStyleRule.new()
	expect(rule.tag_key == "" and rule.tag_values.is_empty(), "a new rule has no tag")
	expect(rule.color.is_equal_approx(Color(0.7, 0.7, 0.7)), "a new rule is gray")
	expect(rule.outline_color.is_equal_approx(Color(0.4, 0.4, 0.4)), "its edge is dark gray")
	expect(rule.width == 4.0 and rule.outline_width == 0.0 and rule.min_pixels_per_meter == 0.0, "width 4, no edge, always")
	var style := OpenStreetMapStyle.new()
	expect(style.rules.is_empty(), "a new style has no rules")
	expect(style.background_color.is_equal_approx(Color(0.94, 0.93, 0.89)), "the background of a new style")
	var built_in := OpenStreetMapStyle.create_default()
	expect_equal(built_in.rules.size(), 18, "create_default has the 18 rules of the built-in look")
	expect(is_equal_approx(_rule(built_in, "footway").min_pixels_per_meter, 0.6), "REQ-9: footpaths start at 0.6 pixels per meter")
	var options := OSMOptions.new()
	expect(options.center_latitude == 0.0 and options.center_longitude == 0.0, "options have no center")
	expect(options.max_points == 2000000 and options.size == Vector2.ZERO, "options read the whole file, 2,000,000 points")


func _test_import() -> void:
	var from_osm: OpenStreetMap = load(TOWN)
	var from_pbf: OpenStreetMap = load(TOWN_PBF)
	expect(from_osm != null and from_pbf != null, "the import makes a map of .osm and of .osm.pbf")
	expect_equal(from_pbf.get_feature_count(), from_osm.get_feature_count(), "both imports have the same features")
	expect_equal(from_pbf.find_features("building").size(), 200, "the imported town has its houses")


func _test_read_files() -> void:
	# REQ-17: files of the player lie in user://, and nothing is loaded from the internet.
	DirAccess.copy_absolute(TOWN, "user://town.osm")
	DirAccess.copy_absolute(TOWN_PBF, "user://town.osm.pbf")
	var from_osm := OSMDeserializer.deserialize_from_file("user://town.osm", _options())
	var from_pbf := OSMDeserializer.deserialize_from_file("user://town.osm.pbf", _options())
	expect(from_osm != null and from_pbf != null, "REQ-2, REQ-17: the running game reads both files from user://")
	expect_equal(from_pbf.get_feature_count(), from_osm.get_feature_count(), "REQ-2: both files have the same features")
	expect_equal(from_osm.find_features("highway").size(), 40, "REQ-2: 40 streets from .osm")
	expect_equal(from_pbf.find_features("highway").size(), 40, "REQ-2: 40 streets from .osm.pbf")
	var result := OSMDeserializer.try_deserialize_from_file("user://town.osm.pbf")
	expect(result.is_ok() and result.get_value() is OpenStreetMap, "try_deserialize_from_file gives the map")
	expect(result.get_warnings().is_empty(), "nothing is missing in the town")
	DirAccess.remove_absolute("user://town.osm")
	DirAccess.remove_absolute("user://town.osm.pbf")


func _test_features() -> void:
	var town := _town()
	expect_equal(town.find_features("building").size(), 200, "REQ-13: every house")
	var schools := town.find_features("amenity", "school")
	expect_equal(schools.size(), 2, "REQ-13: two schools, a place and an area")
	expect_equal(town.get_feature_type(schools[0]), OpenStreetMap.FEATURE_TYPE_POINT, "REQ-13: the first school is a place")
	expect_equal(town.get_feature_type(schools[1]), OpenStreetMap.FEATURE_TYPE_AREA, "REQ-13: the second one is an area")
	expect_equal(town.get_feature_tags(schools[0]).get("name"), "Hill School", "REQ-13: its name")
	expect_equal(town.get_feature_id(schools[0]), "node/402", "the id of a place")
	expect_equal(town.get_feature_id(schools[1]), "way/10041", "the id of an area")
	expect_equal(town.get_feature_points(schools[0]).size(), 1, "REQ-13: a place has one point")
	expect_equal(town.get_feature_points(schools[1]).size(), 4, "REQ-13: the border does not repeat its first point")
	expect(town.get_feature_center(schools[0]).distance_to(_meters(210, 150)) < 2.0, "REQ-13: the center of a place")
	var tags := town.get_feature_tags(schools[0])
	tags["name"] = "Changed"
	expect_equal(town.get_feature_tags(schools[0]).get("name"), "Hill School", "the tags are a copy")
	var main_street := town.find_features("highway", "primary")[0]
	expect_equal(town.get_feature_type(main_street), OpenStreetMap.FEATURE_TYPE_LINE, "REQ-13: a street is a line")
	expect_equal(town.get_feature_points(main_street).size(), 20, "REQ-13: all points of a street")
	expect_equal(town.get_feature_tags(main_street).get("name"), "Main Street", "REQ-13: the name of a street")
	var lake := town.find_features("natural", "water")[0]
	var holes: Array[PackedVector2Array] = town.get_feature_holes(lake)
	expect_equal(town.get_feature_id(lake), "relation/20001", "the lake is a relation")
	expect(holes.size() == 1 and holes[0].size() == 8, "the lake has one island")
	var center := town.get_feature_center(lake)
	expect(Geometry2D.is_point_in_polygon(center, town.get_feature_points(lake)) and not Geometry2D.is_point_in_polygon(center, holes[0]), "the center of the lake is in its water")
	expect(town.get_feature_holes(main_street).is_empty(), "a line has no holes")
	expect(town.find_features("shop", "butcher").is_empty() and town.find_features("Building").is_empty(), "unknown and other case find nothing")
	var bounds := town.get_bounds()
	expect(absf(bounds.size.x - 1500.0 * EAST) < 15.0 and absf(bounds.size.y - 1140.0 * NORTH) < 12.0, "the bounds of the whole town")
	expect_equal(town.attribution, CREDIT, "REQ-16: a script gets the text of the credit")
	var own := OpenStreetMap.new()
	expect(own.attribution == "" and own.get_feature_count() == 0 and own.get_bounds() == Rect2(), "a new map is empty")
	own.attribution = "My island"
	expect_equal(own.attribution, "My island", "the credit of an own map")


func _test_positions() -> void:
	var town := _town()
	expect(town.get_position(LATITUDE, LONGITUDE).length() < 0.1, "REQ-10: the center is (0, 0)")
	var school := town.get_position(LATITUDE + 150 * 90e-7, LONGITUDE + 210 * 132e-7)
	expect(school.distance_to(_meters(210, 150)) < 2.0, "REQ-10: north is up, east is right, in meters")
	for place: Vector2 in [Vector2.ZERO, Vector2(1000, -500), Vector2(-70000, 70000), Vector2(70000, -70000)]:
		var back := town.get_position(town.get_latitude(place), town.get_longitude(place))
		expect(back.distance_to(place) <= 0.1, "REQ-10: %s to degrees and back" % place)
	var position := town.get_position(47.5, 9.7)
	expect(absf(town.get_latitude(position) - 47.5) < 9e-7 and absf(town.get_longitude(position) - 9.7) < 1.3e-6, "REQ-10: degrees to meters and back")


func _test_options() -> void:
	var part := OSMDeserializer.deserialize_from_file(TOWN_PBF, _options(Vector2(200, 200)))
	var houses := part.find_features("building").size()
	expect(houses > 0 and houses < 200, "a size keeps the part around the center")
	expect(part.get_bounds().size.x < 1500.0 * EAST, "its bounds are smaller")


func _test_node() -> void:
	var town := _town()
	var city := _node(null)
	expect(city.map == null and city.style == null and city.pixels_per_meter == 1.0 and city.attribution_visible, "a new node")
	city.map = town
	city.position = Vector2(100, 50)
	city.pixels_per_meter = 8.0
	var school := town.get_position(LATITUDE + 150 * 90e-7, LONGITUDE + 210 * 132e-7)
	expect(city.map_to_global(school).distance_to(Vector2(100, 50) + school * 8.0) < 0.01, "REQ-12: 8 pixels for a meter")
	expect(city.global_to_map(city.map_to_global(school)).distance_to(school) < 0.01, "REQ-12: and back")
	city.map = null
	expect(city.map_to_global(Vector2(1, 0)).distance_to(Vector2(108, 50)) < 0.01, "map_to_global works without a map")
	city.free()


func _test_colors() -> void:
	var town := _town()
	var city := _node(town)
	var other := _node(town)
	expect_equal(int(OpenStreetMap2D.COLOR_CATEGORY_MAX), 15, "15 color categories")
	expect(city.get_category_color(OpenStreetMap2D.COLOR_CATEGORY_BACKGROUND).is_equal_approx(Color(0.94, 0.93, 0.89)), "the built-in background")
	var categories: Array = [OpenStreetMap2D.COLOR_CATEGORY_MAIN_ROADS, OpenStreetMap2D.COLOR_CATEGORY_SIDE_STREETS, OpenStreetMap2D.COLOR_CATEGORY_PATHS,
		OpenStreetMap2D.COLOR_CATEGORY_ROAD_OUTLINES, OpenStreetMap2D.COLOR_CATEGORY_BUILDINGS, OpenStreetMap2D.COLOR_CATEGORY_BUILDING_OUTLINES,
		OpenStreetMap2D.COLOR_CATEGORY_RAILS, OpenStreetMap2D.COLOR_CATEGORY_WATER, OpenStreetMap2D.COLOR_CATEGORY_RIVERS, OpenStreetMap2D.COLOR_CATEGORY_GRASS,
		OpenStreetMap2D.COLOR_CATEGORY_FOREST, OpenStreetMap2D.COLOR_CATEGORY_FARMLAND, OpenStreetMap2D.COLOR_CATEGORY_SAND, OpenStreetMap2D.COLOR_CATEGORY_BUILT_UP_AREA]
	for i in categories.size():
		expect_equal(int(categories[i]), i + 1, "the value of category %d" % (i + 1))
		expect(city.get_category_color(categories[i]).is_equal_approx(Color(BUILT_IN[i + 1])), "the built-in color of category %d" % (i + 1))
	# REQ-29: a script sets a color and takes it back.
	var water := OpenStreetMap2D.COLOR_CATEGORY_WATER
	expect(not city.has_color_override(water), "REQ-29: no override at first")
	city.set_color_override(water, Color.TEAL)
	expect(city.has_color_override(water) and city.get_category_color(water).is_equal_approx(Color.TEAL), "REQ-29: the override counts")
	expect(city.get("color_overrides/water") == Color.TEAL, "REQ-29: it is a property")
	expect(other.get_category_color(water).is_equal_approx(Color("8fbfe0")), "REQ-29: the other map keeps its color")
	city.clear_color_override(water)
	expect(not city.has_color_override(water) and city.get_category_color(water).is_equal_approx(Color("8fbfe0")), "REQ-29: taken back")
	expect(city.get("color_overrides/water") == null, "REQ-29: off is null")
	city.set("color_overrides/main_roads", Color.RED)
	expect(city.has_color_override(OpenStreetMap2D.COLOR_CATEGORY_MAIN_ROADS), "set() of the property overrides")
	city.set("color_overrides/main_roads", null)
	expect(not city.has_color_override(OpenStreetMap2D.COLOR_CATEGORY_MAIN_ROADS), "set() of null takes it back")
	city.free()
	other.free()


func _test_look() -> void:
	var town := _town()
	var city := _node(town)
	var other := _node(town)
	# REQ-7: one style for two maps, other colors and widths, a hidden kind.
	var style := OpenStreetMapStyle.create_default()
	city.style = style
	other.style = style
	var main_roads := OpenStreetMap2D.COLOR_CATEGORY_MAIN_ROADS
	_rule(style, "primary").color = Color.RED
	_rule(style, "primary").width = 14.0
	expect(city.get_category_color(main_roads).is_equal_approx(Color.RED) and other.get_category_color(main_roads).is_equal_approx(Color.RED), "REQ-7: both maps share the style")
	expect_equal(_rule(style, "primary").width, 14.0, "REQ-7: the width of a kind")
	var rules := style.rules
	rules.erase(_rule(style, "water"))
	rules.erase(_rule(style, "reservoir"))
	style.rules = rules
	expect(city.get_category_color(OpenStreetMap2D.COLOR_CATEGORY_WATER) == Color.TRANSPARENT, "REQ-7: a kind without a rule is hidden")
	style.background_color = Color.MIDNIGHT_BLUE
	expect(city.get_category_color(OpenStreetMap2D.COLOR_CATEGORY_BACKGROUND).is_equal_approx(Color.MIDNIGHT_BLUE), "REQ-7: the background")
	# REQ-8: the look changes while the game runs.
	city.style = NIGHT
	expect(city.get_category_color(main_roads).is_equal_approx(_rule(NIGHT, "primary").color), "REQ-8: the night look")
	expect(not city.get_category_color(main_roads).is_equal_approx(Color("fad473")), "REQ-8: it differs from the day")
	city.style = null
	expect(city.get_category_color(main_roads).is_equal_approx(Color("fad473")), "REQ-8: back to the built-in look")
	city.free()
	other.free()


func _test_credit() -> void:
	var town := _town()
	var city := _node(town)
	var other := _node(town)
	expect(city.attribution_visible, "REQ-15: the credit is on without any setting")
	city.attribution_visible = false
	city.style = NIGHT
	city.map = _town()
	expect(not city.attribution_visible and other.attribution_visible, "REQ-16: only I hide it, and only at this node")
	expect_equal(city.map.attribution, CREDIT, "REQ-16: the text for a credits page")
	city.free()
	other.free()


func _test_errors() -> void:
	var file := FileAccess.open("user://no_map.osm", FileAccess.WRITE)
	file.store_string("This is a text file.\n")
	file.close()
	var cases: Array = [
		["user://missing.osm", null, ERR_FILE_NOT_FOUND, "REQ-18: a missing file"],
		["user://no_map.osm", null, ERR_FILE_UNRECOGNIZED, "REQ-18: a wrong file"],
		[BROKEN, null, ERR_FILE_CORRUPT, "REQ-18: a damaged file"],
	]
	var nowhere := _options(Vector2(100, 100))
	nowhere.center_latitude = 10.0
	cases.append([TOWN_PBF, nowhere, ERR_DOES_NOT_EXIST, "nothing at the center"])
	var wrong := _options()
	wrong.center_latitude = 200.0
	cases.append([TOWN_PBF, wrong, ERR_INVALID_PARAMETER, "a latitude of 200"])
	var small := _options()
	small.max_points = 10
	cases.append([TOWN_PBF, small, ERR_OUT_OF_MEMORY, "REQ-20: a map that is too large"])
	for case: Array in cases:
		var result := OSMDeserializer.try_deserialize_from_file(case[0], case[1])
		expect_equal(result.get_error(), case[2], case[3])
		expect(not result.is_ok() and result.get_value() == null, "%s gives no map" % case[3])
		if case[2] == ERR_OUT_OF_MEMORY:
			expect(result.get_error_message().contains("size"), "REQ-20: the error says to set size")
	DirAccess.remove_absolute("user://no_map.osm")


func _on_failed(_error: int) -> void:
	_failed_count += 1


func _on_finished() -> void:
	_finished_count += 1


func _on_changed() -> void:
	_changed_count += 1


func _wait(request: LoadRequest) -> void:
	_failed_count = 0
	_finished_count = 0
	_changed_count = 0
	request.failed.connect(_on_failed)
	request.finished.connect(_on_finished)
	while request.is_running():
		await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame


func _test_background() -> void:
	# REQ-21: progress, the finished map, cancel.
	var target := OpenStreetMap.new()
	var request := OSMDeserializer.request_deserialize_from_file_into(TOWN, target, _options())
	expect(request.is_running(), "REQ-21: the request runs")
	var ratios: Array[float] = []
	# The lambda holds the request and the request holds the connection: taken off again, or both stay until the end.
	var on_progress := func() -> void: ratios.append(request.get_ratio())
	request.changed.connect(on_progress)
	target.changed.connect(_on_changed)
	await _wait(request)
	request.changed.disconnect(on_progress)
	expect_equal(request.get_state(), LoadRequest.STATE_FINISHED, "REQ-21: it finishes")
	expect_equal(_finished_count, 1, "REQ-21: finished comes once")
	expect(_changed_count > 0, "the map emits changed")
	var sorted := ratios.duplicate()
	sorted.sort()
	expect(not ratios.is_empty() and ratios == sorted and request.get_ratio() == 1.0, "REQ-21: the progress grows to 1.0")
	expect_equal(target.find_features("building").size(), 200, "REQ-21: the target holds the town")
	# REQ-18, REQ-20: one error, the old map stays.
	var count := target.get_feature_count()
	var small := _options()
	small.max_points = 10
	for case: Array in [[BROKEN, null, ERR_FILE_CORRUPT, "REQ-18"], [TOWN_PBF, small, ERR_OUT_OF_MEMORY, "REQ-20"]]:
		request = OSMDeserializer.request_deserialize_from_file_into(case[0], target, case[1])
		await _wait(request)
		expect_equal(request.get_state(), LoadRequest.STATE_FAILED, "%s: the request fails" % case[3])
		expect_equal(_failed_count, 1, "%s: one error" % case[3])
		expect_equal(request.get_result().get_error(), case[2], "%s: the reason" % case[3])
		expect(_changed_count == 0 and target.get_feature_count() == count, "%s: the old map stays" % case[3])
	var empty := OpenStreetMap.new()
	request = OSMDeserializer.request_deserialize_from_file_into(TOWN, empty, _options())
	request.cancel()
	await _wait(request)
	expect_equal(request.get_state(), LoadRequest.STATE_CANCELED, "REQ-21: canceled")
	expect(_finished_count == 0 and empty.get_feature_count() == 0, "REQ-21: a canceled request fills nothing")


func _render(viewport: SubViewport) -> Image:
	for i in 5:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	return viewport.get_texture().get_image()


# The color of the picture at a place of the map, with the camera on this place.
func _pixel(viewport: SubViewport, camera: Camera2D, city: OpenStreetMap2D, place: Vector2) -> Color:
	camera.position = city.map_to_global(place)
	var image: Image = await _render(viewport)
	return image.get_pixelv(viewport.size / 2)


func _near(a: Color, b: Color) -> bool:
	return absf(a.r - b.r) < 0.02 and absf(a.g - b.g) < 0.02 and absf(a.b - b.b) < 0.02


# True if the lower right corner differs with and without the credit.
func _credit_seen(viewport: SubViewport, city: OpenStreetMap2D) -> bool:
	var corner := Rect2i(viewport.size - Vector2i(120, 16), Vector2i(120, 16))
	city.attribution_visible = true
	var with_credit: Image = (await _render(viewport)).get_region(corner)
	city.attribution_visible = false
	var without: Image = (await _render(viewport)).get_region(corner)
	city.attribution_visible = true
	return with_credit.get_data() != without.get_data()


func _test_picture() -> void:
	var viewport := SubViewport.new()
	viewport.size = Vector2i(320, 200)
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(viewport)
	var city := OpenStreetMap2D.new()
	city.map = _town()
	city.pixels_per_meter = 4.0
	viewport.add_child(city)
	var camera := Camera2D.new()
	viewport.add_child(camera)
	camera.make_current()
	var street := _meters(30, 0)
	var beside := _meters(30, -6)
	expect(_near(await _pixel(viewport, camera, city, street), Color("fad473")), "REQ-12: the street lies where its position says")
	city.style = NIGHT
	expect(_near(await _pixel(viewport, camera, city, street), _rule(NIGHT, "primary").color), "REQ-8: the night look is drawn")
	var style := OpenStreetMapStyle.create_default()
	city.style = style
	expect(not _near(await _pixel(viewport, camera, city, beside), Color("fad473")), "REQ-7: beside the street of 9 m")
	_rule(style, "primary").width = 14.0
	expect(_near(await _pixel(viewport, camera, city, beside), Color("fad473")), "REQ-7: the wider street is drawn")
	var water := _meters(680, 0)
	city.set_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER, Color.RED)
	expect(_near(await _pixel(viewport, camera, city, water), Color.RED), "REQ-29: the override is drawn")
	city.clear_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER)
	expect(_near(await _pixel(viewport, camera, city, water), Color("8fbfe0")), "REQ-29: and taken back")
	# REQ-9: a footpath from 1 pixel per meter.
	var footway := OpenStreetMapStyleRule.new()
	footway.tag_key = "highway"
	footway.tag_values = ["footway"]
	footway.color = Color.RED
	footway.width = 8.0
	footway.min_pixels_per_meter = 1.0
	var only_paths := OpenStreetMapStyle.new()
	only_paths.rules = [footway]
	city.style = only_paths
	city.pixels_per_meter = 1.0
	var path := _meters(30, -420)
	camera.zoom = Vector2(4, 4)
	expect(_near(await _pixel(viewport, camera, city, path), Color.RED), "REQ-9: the path is drawn when the map is large")
	camera.zoom = Vector2(0.5, 0.5)
	expect(not _near(await _pixel(viewport, camera, city, path), Color.RED), "REQ-9: the path is gone when it is small")
	# REQ-15: the credit lies above everything, in a small window and after the camera moved.
	camera.zoom = Vector2.ONE
	city.style = null
	var cover_layer := CanvasLayer.new()
	cover_layer.layer = 100
	var cover := ColorRect.new()
	cover.color = Color.BLUE
	cover.size = Vector2(320, 200)
	cover_layer.add_child(cover)
	viewport.add_child(cover_layer)
	expect(await _credit_seen(viewport, city), "REQ-15: the credit is in the lower right corner")
	camera.position += Vector2(400, 250)
	expect(await _credit_seen(viewport, city), "REQ-15: and after the camera moved")
	viewport.size = Vector2i(160, 100)
	expect(await _credit_seen(viewport, city), "REQ-15: and in a small window")
	viewport.queue_free()
