extends Node2D
## Minimal example of City Maps: the parcel van of the wiki guide, its snippets in order, in the invented town.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/City-Maps
## With a window: arrows drive, M schools, C credits, O open a map, N night, F flood, Z zoom, Esc close or cancel.

const NIGHT: OpenStreetMapStyle = preload("res://city-maps/maps/night_style.tres")

var request: LoadRequest

@onready var city: OpenStreetMap2D = $City


# Step 4: start at a real place. The calls after it run the steps below.
func _ready() -> void:
	var town_hall := city.map.get_position(47.0, 9.0)
	$Van.global_position = city.map_to_global(town_hall)
	print_place_of_van()
	mark_schools()
	follow_dark_mode()
	make_houses_solid(city.global_to_map($Van.global_position), 200.0)
	_start_game()


func print_place_of_van() -> void:
	var place := city.global_to_map($Van.global_position)
	print("%.4f, %.4f" % [city.map.get_latitude(place), city.map.get_longitude(place)])


# Step 5: find schools, shops and streets.
func mark_schools() -> void:
	for index in city.map.find_features("amenity", "school"):
		var label := Label.new()
		label.text = city.map.get_feature_tags(index).get("name", "School")
		add_child(label)
		label.global_position = city.map_to_global(city.map.get_feature_center(index))


# Step 6: change single colors.
func show_flood() -> void:
	city.set_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER, Color.SADDLE_BROWN)
	city.set_color_override(OpenStreetMap2D.COLOR_CATEGORY_RIVERS, Color.SADDLE_BROWN)


func end_flood() -> void:
	city.clear_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER)
	city.clear_color_override(OpenStreetMap2D.COLOR_CATEGORY_RIVERS)


# Step 8: change the colors at night. ColorTokenServer is reached by name, so the script also runs in an engine without it.
func follow_dark_mode() -> void:
	if Engine.has_singleton(&"ColorTokenServer"):
		Engine.get_singleton(&"ColorTokenServer").connect(&"tokens_changed", update_look)
	update_look()


func update_look() -> void:
	var dark: bool = Engine.has_singleton(&"ColorTokenServer") and Engine.get_singleton(&"ColorTokenServer").call(&"is_dark")
	city.style = NIGHT if dark else null


# Step 9: make houses solid.
func make_houses_solid(around: Vector2, distance: float) -> void:
	var walls := StaticBody2D.new()
	city.add_child(walls)
	var to_pixels := Transform2D.IDENTITY.scaled(Vector2.ONE * city.pixels_per_meter)
	for index in city.map.find_features("building"):
		if city.map.get_feature_center(index).distance_to(around) < distance:
			var shape := CollisionPolygon2D.new()
			shape.polygon = to_pixels * city.map.get_feature_points(index)
			walls.add_child(shape)


# Step 10: add a minimap.
func _process(_delta: float) -> void:
	var small: OpenStreetMap2D = $CanvasLayer/Minimap/SmallCity
	var place := city.global_to_map($Van.global_position)
	small.position = $CanvasLayer/Minimap.size / 2.0 - place * small.pixels_per_meter


# Step 11: open a map of the player.
func open_map(path: String) -> void:
	var options := OSMOptions.new()
	options.center_latitude = 47.0
	options.center_longitude = 9.0
	options.size = Vector2(2000, 2000)
	var town := OpenStreetMap.new()
	request = OSMDeserializer.request_deserialize_from_file_into(path, town, options)
	request.changed.connect(func(): $CanvasLayer/Bar.value = request.get_ratio() * 100.0)
	request.finished.connect(func(): city.map = town)
	request.failed.connect(func(_error): $CanvasLayer/Message.text = request.get_result().get_error_message())


# The game around the snippets: the parcel, the pins, the panels of the MOCKUP and the keys.

var _parcel_pin: Node2D
var _town_pin: Node2D


func _start_game() -> void:
	get_window().title = tr("Parcels for the town")
	var house := city.map.find_features("addr:housenumber", "120")[0]
	var address := city.map.get_feature_tags(house)
	$CanvasLayer/Parcel/Text.text = tr("Parcel %d of %d: %s %s") % [3, 8, address["addr:street"], address["addr:housenumber"]]
	_parcel_pin = _add_pin(self, city.map_to_global(city.map.get_feature_center(house)), "")
	_town_pin = _add_pin(self, city.map_to_global(Vector2.ZERO), tr("Town hall"))
	_town_pin.hide()
	for label in find_children("*", "Label", false, false):
		_style_label(label)
	# The minimap and the school map follow the look of the town, also in dark mode.
	if Engine.has_singleton(&"ColorTokenServer"):
		Engine.get_singleton(&"ColorTokenServer").connect(&"tokens_changed", _sync_looks)

	var screen_city: OpenStreetMap2D = $CanvasLayer/Screen/Map/ScreenCity
	screen_city.position = $CanvasLayer/Screen/Map.size / 2.0
	for index in city.map.find_features("amenity", "school"):
		var at := city.map.get_feature_center(index) * screen_city.pixels_per_meter
		_add_pin(screen_city, at, city.map.get_feature_tags(index).get("name", "School"))
	_sync_looks()

	$CanvasLayer/Wrong/Box/Ok.pressed.connect(_show_panel.bind(""))
	$CanvasLayer/FileDialog.file_selected.connect(_open_file)
	if DisplayServer.get_name() == "headless":
		await _run_headless()
		get_tree().quit()


# Without a window: the flood comes and goes, a map of the player is read, then the example ends.
func _run_headless() -> void:
	print("Houses with walls: ", city.get_child(-1).get_child_count())
	show_flood()
	print("Water has its own color: ", city.has_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER))
	end_flood()
	DirAccess.copy_absolute("res://city-maps/maps/town.osm.pbf", "user://town.osm.pbf")
	_open_file("user://town.osm.pbf")
	await request.finished
	print("Features of the opened map: ", city.map.get_feature_count())
	print("Credit: ", city.map.attribution)


func _open_file(path: String) -> void:
	open_map(path)
	_show_panel("Loading")
	$CanvasLayer/Loading/Title.text = tr("Reading %s") % path.get_file()
	$CanvasLayer/Bar.value = 0.0
	request.finished.connect(_on_map_opened)
	request.failed.connect(_on_map_failed.bind(path))


func _on_map_opened() -> void:
	$CanvasLayer/Minimap/SmallCity.map = city.map
	$CanvasLayer/Screen/Map/ScreenCity.map = city.map
	_show_panel("")


func _on_map_failed(_error: Error, path: String) -> void:
	if path.get_extension() not in ["osm", "pbf"]:
		$CanvasLayer/Message.text = tr("Choose a file that ends in .osm or .osm.pbf.")
	_show_panel("Wrong")


# Shows one panel over the game, or none with "". The maps below hide, and their credit with them.
func _show_panel(panel: String) -> void:
	for name_of_panel in ["Screen", "Loading", "Wrong", "Credits"]:
		get_node("CanvasLayer/" + name_of_panel).visible = name_of_panel == panel
	$CanvasLayer/Bar.visible = panel == "Loading"
	$CanvasLayer/Message.visible = panel == "Wrong"
	$CanvasLayer/Minimap.visible = panel == ""
	$CanvasLayer/Parcel.visible = panel == ""
	city.visible = panel == ""
	# The credits page names the source, so the map does not have to.
	city.attribution_visible = panel != "Credits"


func _show_credits() -> void:
	$CanvasLayer/Credits/Lines/Source.text = city.map.attribution.replace(", ", "\n")
	_show_panel("Credits")


func _sync_looks() -> void:
	$CanvasLayer/Minimap/SmallCity.style = city.style
	$CanvasLayer/Screen/Map/ScreenCity.style = city.style


func _physics_process(delta: float) -> void:
	var van: CharacterBody2D = $Van
	van.rotation += Input.get_axis(&"ui_left", &"ui_right") * 2.5 * delta
	van.velocity = Vector2.UP.rotated(van.rotation) * Input.get_axis(&"ui_down", &"ui_up") * 80.0
	van.move_and_slide()
	$CanvasLayer/Minimap/VanMark.rotation = van.rotation


func _unhandled_key_input(event: InputEvent) -> void:
	if not event.is_pressed() or event.is_echo():
		return
	match (event as InputEventKey).keycode:
		KEY_M:
			_show_panel("Screen")
		KEY_C:
			_show_credits()
		KEY_O:
			$CanvasLayer/FileDialog.popup_centered()
		KEY_N:
			city.style = null if city.style == NIGHT else NIGHT
			_sync_looks()
		KEY_F:
			if city.has_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER):
				end_flood()
			else:
				show_flood()
		KEY_Z:
			_zoom()
		KEY_ESCAPE:
			if request != null and request.is_running():
				request.cancel()
			_show_panel("")


# The same town, farther away: the pins keep their size on the screen.
func _zoom() -> void:
	var camera: Camera2D = $Van/Camera2D
	camera.zoom = Vector2.ONE * (0.12 if camera.zoom.x == 1.0 else 1.0)
	_parcel_pin.scale = Vector2.ONE / camera.zoom
	_town_pin.scale = Vector2.ONE / camera.zoom
	_town_pin.visible = camera.zoom.x < 1.0


func _add_pin(parent: Node, at: Vector2, text: String) -> Node2D:
	var drop := PackedVector2Array([Vector2.ZERO])
	for step in 13:
		drop.append(Vector2(0, -18) + Vector2.from_angle(deg_to_rad(150.0 + step * 20.0)) * 10.0)
	var dot := PackedVector2Array()
	for step in 12:
		dot.append(Vector2(0, -18) + Vector2.from_angle(deg_to_rad(step * 30.0)) * 4.0)
	var pin := Polygon2D.new()
	pin.polygon = drop
	pin.color = Color("d8433b")
	pin.position = at
	var hole := Polygon2D.new()
	hole.polygon = dot
	pin.add_child(hole)
	var label := Label.new()
	label.text = text
	label.position = Vector2(12, -30)
	_style_label(label)
	pin.add_child(label)
	parent.add_child(pin)
	return pin


# Dark letters with a white edge, readable on every map.
func _style_label(label: Label) -> void:
	label.add_theme_color_override(&"font_color", Color("1f2430"))
	label.add_theme_color_override(&"font_outline_color", Color.WHITE)
	label.add_theme_constant_override(&"outline_size", 4)
