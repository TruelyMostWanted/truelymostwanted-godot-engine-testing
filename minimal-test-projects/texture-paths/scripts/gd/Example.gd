extends Node2D
## Minimal example of Texture Paths: the factory of the wiki guide, steps 1 to 3. The first box is moved by Belt.gd. The valley (step 4) is Valley.gd.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Texture-Paths

var band: TexturePath2D
var starts: Dictionary[PathFollow2D, float] = {}


func _enter_tree() -> void:
	# 1. Draw the belt. Belt.gd needs it in its _ready().
	band = add_band($Belt)
	band.name = "Band"


func _ready() -> void:
	# Run after the band has scrolled, or the boxes are one frame behind.
	process_priority = 1

	# 2. Let the belt run. Belt.gd moves the first box, this script the other four.
	band.autoscroll = 64.0
	for box: PathFollow2D in $Belt.find_children("Box?", "PathFollow2D", false):
		starts[box] = box.progress
	$Switch.toggled.connect(_on_switch_toggled)

	# 3. Make it thinner and change its color: the node Chute/Band has a "Width Curve" and a "Gradient".
	if DisplayServer.get_name() == "headless":
		await get_tree().create_timer(0.2).timeout
		print("The band has the points of the path: ", band.points == $Belt.curve.get_baked_points())
		print("The belt runs: ", band.scroll_offset > 0.0)
		print("The box moves with the belt: ", is_equal_approx($Belt/Box.progress, $Belt.start + band.scroll_offset))
		get_tree().quit()


func _process(_delta: float) -> void:
	for box in starts:
		box.progress = starts[box] + band.scroll_offset


func _on_switch_toggled(runs: bool) -> void:
	band.autoscroll = 64.0 if runs else 0.0


func add_band(belt: Path2D) -> TexturePath2D:
	var new_band := TexturePath2D.new()
	new_band.texture = preload("res://texture-paths/textures/belt.png")
	new_band.texture_mode = Line2D.LINE_TEXTURE_TILE
	new_band.width = 64.0
	belt.add_child(new_band)
	return new_band
