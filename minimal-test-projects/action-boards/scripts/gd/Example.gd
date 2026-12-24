extends PanelContainer
## Minimal example of Action Boards: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Action-Boards
## This one script is the arena, the board and the bell of the guide. Steps 2 to 5 are settings of the pads in the scene.
## With a window the board stays open: F1 to F5, the MIDI notes 36 to 40, mouse and fingers press the pads.

@export var actions: Dictionary[String, NamedCalls]
@export var next_wave: CallablePad
@export var fog: CallablePad


func _ready() -> void:
	# Step 1: give your functions a name.
	CallableServer.register_callable(&"arena/heal_all", heal_all)
	CallableServer.register_callable(&"arena/start_wave", start_wave)

	# The functions of the pads in the steps 3 and 4, and of the pad with the gold.
	CallableServer.register_callable(&"shop/add_gold", add_gold)
	CallableServer.register_callable(&"weather/set_fog", set_fog)
	CallableServer.register_callable(&"weather/set", set_weather)

	# Step 5: pads hear MIDI after the game has opened it, as in the guide Soundboards.
	if DisplayServer.get_name() != "headless":
		OS.open_midi_inputs()

	# Step 6: this function also gets the pad. It has its own name here, so that "Next wave" stays as in step 1.
	CallableServer.register_callable(&"arena/start_big_wave", start_big_wave)

	# Step 7: build a board in a script, one pad per file.
	for title in actions:
		var pad := CallablePad.new()
		pad.text = title
		pad.color = Color.from_hsv(randf(), 0.7, 0.9)
		pad.calls = actions[title]
		$Board.add_child(pad)

	# Step 8: press and switch from a script. With a window the board starts as in the guide.
	if DisplayServer.get_name() == "headless":
		_on_bell_rang()
		load_fog(true)
		print("Fog is lit: ", fog.button_pressed)
		for pad: CallablePad in $Board.get_children():
			pad.press()
		get_tree().quit()


# Step 1
func heal_all() -> void:
	get_tree().call_group(&"players", &"heal")


func start_wave(enemies: int) -> void:
	print("Wave with ", enemies, " enemies")


func add_gold(amount: int) -> void:
	print("Gold: ", amount)


# Step 3
func set_fog(is_on: bool) -> void:
	print("Fog: ", is_on)


# Step 4
func set_weather(weather: String) -> void:
	print("Weather: ", weather)


# Step 6
func start_big_wave(enemies: int, source: Object) -> void:
	var pad := source as Pad
	if pad:
		enemies = ceili(enemies * pad.get_press_velocity())
	print("Wave with ", enemies, " enemies")


# Step 8
func _on_bell_rang() -> void:
	next_wave.press()


func load_fog(is_on: bool) -> void:
	fog.set_pressed_no_signal(is_on)
