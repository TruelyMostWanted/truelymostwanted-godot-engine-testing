extends Node2D
## The forest of the wiki guide: 5,000 trees, an army that walks and a player between them. Same as scripts/cs/World.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Sprites

# Only for this example: one key for each step of the guide.
const ACTIONS: Dictionary[StringName, Key] = {
	&"forest_left": KEY_A,
	&"forest_right": KEY_D,
	&"forest_up": KEY_W,
	&"forest_down": KEY_S,
	&"forest_hide_fog": KEY_F,
	&"forest_show_start_area": KEY_G,
	&"forest_poison": KEY_P,
	&"forest_save": KEY_K,
	&"forest_load": KEY_L,
}

var _saved_army: Dictionary


# 5. Place in code
func _ready() -> void:
	_add_actions()

	var oak: int = $Trees.sprite_set.find_entry("oak")
	var positions := PackedVector2Array()
	for i in 5000:
		positions.append(Vector2(randf() * 4000.0, randf() * 4000.0).round())
	$Trees.placed_sprites.add_sprites(positions, oak)

	print("Trees and stones: ", $Trees.placed_sprites.get_sprite_count())
	print("Soldiers: ", $Army.placed_sprites.get_sprite_count())
	if DisplayServer.get_name() == "headless":
		_run_without_window()


# 8. Turn a part of the map off
func hide_fog(position_in_fog: Vector2) -> void:
	$Trees.set_quadrant_enabled($Trees.get_quadrant_at(position_in_fog), false)


func show_start_area() -> void:
	$Trees.set_quadrants_enabled(Rect2i(0, 0, 4, 4), true)


# Only for this example, from here on.
func _physics_process(_delta: float) -> void:
	$Player.velocity = Input.get_vector(&"forest_left", &"forest_right", &"forest_up", &"forest_down") * 120.0
	$Player.move_and_slide()


func _unhandled_key_input(event: InputEvent) -> void:
	if event.is_action_pressed(&"forest_hide_fog"):
		hide_fog($Player.position)
	elif event.is_action_pressed(&"forest_show_start_area"):
		show_start_area()
	elif event.is_action_pressed(&"forest_poison"):
		$Army.poison(0)
	elif event.is_action_pressed(&"forest_save"):
		_saved_army = $Army.save_army()
	elif event.is_action_pressed(&"forest_load") and not _saved_army.is_empty():
		$Army.load_army(_saved_army)


func _add_actions() -> void:
	for action in ACTIONS:
		var key := InputEventKey.new()
		key.physical_keycode = ACTIONS[action]
		InputMap.add_action(action)
		InputMap.action_add_event(action, key)
	print("WASD: walk, F: hide the trees around the player, G: show the start area, P: poison the first soldier")
	print("K: save the army, L: load it, click: a soldier attacks")


func _run_without_window() -> void:
	hide_fog($Player.position)
	print("Quadrants that are off: ", $Trees.disabled_quadrants)
	show_start_area()
	print("Quadrants that are off: ", $Trees.disabled_quadrants)
	$Army.poison(0)
	_saved_army = $Army.save_army()
	for i in 60:
		await get_tree().process_frame
	$Army.load_army(_saved_army)
	print("Soldiers after loading: ", $Army.placed_sprites.get_sprite_count())
	get_tree().quit()
