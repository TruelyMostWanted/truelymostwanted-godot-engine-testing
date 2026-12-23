extends VBoxContainer
## Minimal example of Audio Bus Mute Button: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Bus-Mute-Button


# The bus layout of this project has no bus "Effects": added before the nodes of the menu enter the tree.
func _enter_tree() -> void:
	if AudioServer.get_bus_index(&"Effects") < 0:
		AudioServer.add_bus()
		AudioServer.set_bus_name(AudioServer.bus_count - 1, &"Effects")


func _ready() -> void:
	# 1. One button for all sound: the button in the corner of the scene, without a script

	# 2. A button next to a slider
	$Music/Volume.bus_name = &"Music"
	$Music/Volume.mute_on_zero = true
	$Music/Mute.bus_name = &"Music"

	# 3. React to a click
	$Music/Mute.toggled.connect(_on_music_toggled)

	# 4. A key for it
	var key := InputEventKey.new()
	key.keycode = KEY_M
	var shortcut := Shortcut.new()
	shortcut.events = [key]
	$Music/Mute.shortcut = shortcut

	# 5. Own pictures and touch
	var mute: AudioBusMuteButton = $Music/Mute
	mute.add_theme_icon_override("muted", preload("res://audio-bus-mute-button/ui/note_off.svg"))
	mute.add_theme_icon_override("unmuted", preload("res://audio-bus-mute-button/ui/note_on.svg"))
	mute.custom_minimum_size = Vector2(44, 44)
	mute.expand_icon = true

	# 6. Do not save it
	$Music/Mute.store = false

	print("Music muted: ", mute.button_pressed)
	# With a window the menu stays open to try it.
	if DisplayServer.get_name() == "headless":
		get_tree().quit()


func _on_music_toggled(muted: bool) -> void:
	$Music/Title.text = "Music (off)" if muted else "Music"
