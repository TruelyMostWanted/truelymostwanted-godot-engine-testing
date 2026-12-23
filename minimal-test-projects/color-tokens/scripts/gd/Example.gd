extends Node2D
## Minimal example of Color Tokens: the map of the wiki guide. One click in the list Look turns map, trees, river and
## menu light, dark or to high contrast. Without a window it shows every look and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Color-Tokens
## 1. Create the colors: resources/color_tokens.tres. 5. Let the menu follow: resources/game_theme.tres on the menu.

const GameSettings := preload("res://color-tokens/scripts/gd/game_settings.gd")
const FILE := "user://color-tokens-example/game_gd.ini"
const GUIDE := "https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Color-Tokens"
const MAP_SIZE := Vector2(640, 348)
const MILL := Vector2(329, 91)
const TREE_COUNT := 5000
const FORESTS: Array[Vector2] = [
	Vector2(73, 110),
	Vector2(106, 88),
	Vector2(139, 117),
	Vector2(95, 135),
	Vector2(490, 95),
	Vector2(520, 66),
	Vector2(549, 110),
	Vector2(604, 95),
	Vector2(479, 135),
	Vector2(198, 304),
	Vector2(220, 275),
	Vector2(253, 293),
	Vector2(531, 275),
	Vector2(560, 253),
]

var game: SettingsServer
var road_curve := Curve2D.new()

@onready var road: Node2D = $Road
@onready var trees: MultiMeshInstance2D = $Trees
@onready var look: OptionButton = %Look
@onready var status: Label = %Status


func _ready() -> void:
	# 7. Save the choice (a game lists the script in settings/general/custom_servers, here the example registers it).
	game = GameSettings.new()
	game.file_path = FILE
	SettingsServerManager.register_server(game)
	game.saved.connect(func() -> void: status.text = "Saved")

	# 2. Draw with a name
	road_curve.add_point(Vector2(56, MAP_SIZE.y), Vector2.ZERO, Vector2(50, -90))
	road_curve.add_point(MILL, Vector2(-90, 75), Vector2(70, -45))
	road_curve.add_point(Vector2(MAP_SIZE.x, 37), Vector2(-130, 0))
	road.draw.connect(_draw_road) # A node of its own, because the road lies over the river.
	ColorTokenServer.tokens_changed.connect(queue_redraw)
	ColorTokenServer.tokens_changed.connect(road.queue_redraw)

	# 3. Color trees, a river and the background
	plant_trees()
	ColorTokenServer.tokens_changed.connect(update_colors)
	update_colors()

	# 4. Let the player choose
	look.selected = game.get_value(&"look")
	look.item_selected.connect(_on_item_selected)

	%Count.text = "%d trees, 1 river" % TREE_COUNT
	%Marker.text_changed.connect($MillName.set_text)
	%Back.pressed.connect(get_tree().quit)
	%Help.pressed.connect(OS.shell_open.bind(GUIDE))
	%Save.pressed.connect(game.save)

	if DisplayServer.get_name() == "headless":
		show_all_looks()


func _exit_tree() -> void:
	if game.has_unsaved_changes():
		game.save()
	game.free()


# 2. Draw with a name
func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, MAP_SIZE), ColorTokenServer.get_color(&"paper"))
	var grid_color := Color(ColorTokenServer.get_color(&"ink"), 0.12)
	for x in range(45, int(MAP_SIZE.x), 90):
		draw_line(Vector2(x, 0), Vector2(x, MAP_SIZE.y), grid_color, 2.0)
	for y in range(35, int(MAP_SIZE.y), 90):
		draw_line(Vector2(0, y), Vector2(MAP_SIZE.x, y), grid_color, 2.0)


func _draw_road() -> void:
	var ink := ColorTokenServer.get_color(&"ink")
	for start in range(0, int(road_curve.get_baked_length()), 20):
		road.draw_line(road_curve.sample_baked(start), road_curve.sample_baked(start + 12), ink, 5.0)
	road.draw_circle(MILL, 14.0, ink)
	road.draw_circle(MILL, 9.0, ColorTokenServer.get_color(&"paper"))


# 3. Color trees, a river and the background
func update_colors() -> void:
	var color := ColorTokenServer.get_color(&"ok")
	for i in trees.multimesh.instance_count:
		trees.multimesh.set_instance_color(i, color)
	RenderingServer.set_default_clear_color(ColorTokenServer.get_color(&"background"))
	status.add_theme_color_override("font_color", color)
	%Count.add_theme_color_override("font_color", ColorTokenServer.get_color(&"text_muted"))


# 7. Save the choice: the setting instead of ColorTokenServer.mode
func _on_item_selected(index: int) -> void:
	game.set_value(&"look", index)


func plant_trees() -> void:
	var random := RandomNumberGenerator.new()
	random.seed = 938 # The same map at every start.
	trees.multimesh.instance_count = TREE_COUNT
	for i in TREE_COUNT:
		var offset := Vector2.from_angle(random.randf() * TAU) * sqrt(random.randf()) * 9.0
		trees.multimesh.set_instance_transform_2d(i, Transform2D(0.0, FORESTS[i % FORESTS.size()] + offset))


func show_all_looks() -> void:
	var choice: int = game.get_value(&"look")
	for index in look.item_count:
		_on_item_selected(index)
		# The colors are new at once, everything on the screen at the end of the frame.
		await get_tree().process_frame
		await get_tree().process_frame
		var menu_text: Color = look.get_theme_color("font_color")
		print("%s: paper #%s, trees #%s, menu text #%s" % [look.get_item_text(index), ColorTokenServer.get_color(&"paper").to_html(false), ColorTokenServer.get_color(&"ok").to_html(false), menu_text.to_html(false)])
	game.set_value(&"look", choice)
	get_tree().quit()
