extends PanelContainer
## Minimal example of Event Boards: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Event-Boards
## This one script is the spawner, the roar and the encounter of the guide. Steps 2 to 5 are settings of the pads in the scene.
## With a window the board stays open: F1 to F4, the MIDI notes 36 to 39, mouse and fingers press the pads.

@export var dragon: NamedEvents
@export var dragon_pad: EventPad
@export var storm: EventPad


func _ready() -> void:
	# Step 1: let somebody listen.
	EventServer.add_listener(&"dragon/appears", _on_dragon_appears)
	EventServer.add_listener(&"message/shown", _on_message_shown)

	# The listeners of the pads in the steps 3 and 4.
	EventServer.add_listener(&"storm/started", _on_storm_started)
	EventServer.add_listener(&"storm/ended", _on_storm_ended)
	EventServer.add_listener(&"music/changed", _on_music_changed)

	# Step 5: pads hear MIDI after the game has opened it, as in the guide Soundboards.
	if DisplayServer.get_name() != "headless":
		OS.open_midi_inputs()

	# Step 6: the roar asks which pad it was, another listener hears only one pad.
	EventServer.add_listener(&"dragon/appears", _roar)
	EventServer.add_listener(&"dragon/appears", _on_dragon_pad_pressed, dragon_pad)

	# Step 7: send the same events without a pad.
	$Timer.timeout.connect(dragon.emit)

	# Step 8: press and switch from a script. With a window the board starts as in the guide.
	if DisplayServer.get_name() == "headless":
		$Timer.timeout.emit()
		load_storm(true)
		print("Storm is lit: ", storm.button_pressed)
		for pad: EventPad in $Board.get_children():
			pad.press()
		get_tree().quit()


# Step 1
func _on_dragon_appears(_sender: Object, _event: StringName, payload: int) -> void:
	for i in payload:
		print("Dragon ", i + 1, " appears")


func _on_message_shown(_sender: Object, _event: StringName, payload: String) -> void:
	print("Message: ", payload)


# Step 3
func _on_storm_started(_sender: Object, _event: StringName, _payload: Variant) -> void:
	print("The storm starts")


func _on_storm_ended(_sender: Object, _event: StringName, _payload: Variant) -> void:
	print("The storm ends")


# Step 4
func _on_music_changed(_sender: Object, _event: StringName, payload: String) -> void:
	print("Music: ", payload)


# Step 6
func _roar(sender: Object, _event: StringName, _payload: int) -> void:
	var pad := sender as Pad
	var volume: float = pad.get_press_velocity() if pad else 1.0
	print("Roar with volume ", volume)


func _on_dragon_pad_pressed(_sender: Object, _event: StringName, _payload: int) -> void:
	print("It was the pad Dragon")


# Step 8
func load_storm(is_on: bool) -> void:
	storm.set_pressed_no_signal(is_on)
