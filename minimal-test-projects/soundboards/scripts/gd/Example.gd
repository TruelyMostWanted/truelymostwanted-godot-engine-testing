extends PanelContainer
## Minimal example of Soundboards: the snippets of the wiki guide, in order. A board with a drum kit, rain and a pad of its own.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Soundboards
## Steps 1 to 3 are drums.tres and the pads of the scene (keys K, S and R), step 9 is LightPad.gd.
## The sounds are made by a script, the MIT license of this repository holds for them too.

# 1. Name the sounds
@export var bank: SoundBank
@export var kick: Pad

# 6. Share the settings in a file. drum_look.tres gives both drums one color and MIDI channel 10, which is 9 here.
var rain: PadConfig = load("res://soundboards/resources/rain.tres")


func _ready() -> void:
	# 4. Play it with MIDI. Kick is note 36, snare 38, rain 39, light 40.
	if not OS.has_feature("mobile"):
		OS.open_midi_inputs()

	# 5. Switch loops on and off
	$Board/Silence.pressed.connect(_on_silence_pressed)

	# 6. Share the settings in a file
	$Board/Night.pressed.connect(_on_night_started)

	build_board()
	play_without_pad()
	make_pads_round()

	# With a window the board stays open to play on it. Headless it shows each step and quits.
	if DisplayServer.get_name() != "headless":
		return
	print("Sounds: ", bank.sounds.keys())
	$Board/Rain.press()
	print("Rain plays: ", $Board/Rain.is_playing())
	_on_silence_pressed()
	print("Rain plays after silence: ", $Board/Rain.is_playing())
	_on_night_started()
	print("Color of the rain at night: ", $Board/Rain.pad_config.color)
	print("Pads and buttons on the board: ", $Board.get_child_count())
	print("Drum without a pad: ", AudioMixerServer.get_voice_count(&"sfx"))
	$Board/LightPad.press()
	print("Light: ", $Board/LightPad.light.energy)
	get_tree().quit()


# 4. Play it with MIDI
func _input(event: InputEvent) -> void:
	if event is InputEventMIDI and event.message == MIDI_MESSAGE_NOTE_ON:
		print("Note ", event.pitch, ", channel ", event.channel)


# 5. Switch loops on and off
func _on_silence_pressed() -> void:
	get_tree().call_group(&"pads", &"stop")


# 6. Share the settings in a file
func _on_night_started() -> void:
	rain.color = Color.MIDNIGHT_BLUE


# 7. Build a board from the bank
func build_board() -> void:
	for sound_name in bank.sounds:
		var pad := AudioStreamPad.new()
		pad.text = sound_name
		pad.color = Color.from_hsv(randf(), 0.7, 0.9)
		pad.sound_bank = bank
		pad.sound_names = [sound_name]
		pad.custom_minimum_size = kick.custom_minimum_size
		pad.add_to_group(&"pads") # The rain of this pad goes on until "Silence".
		$Board.add_child(pad)


# 8. Play a sound without a pad. The channel is made here, a game has it in its mixer layout.
func play_without_pad() -> void:
	var sfx := AudioMixerChannel.new()
	sfx.channel_name = &"sfx"
	AudioMixerServer.add_channel(sfx)
	AudioMixerServer.play_one_shot(&"sfx", bank.sounds[&"drum_1"])


# 10. Give all pads your own look
func make_pads_round() -> void:
	theme = Theme.new()
	theme.set_stylebox("panel", "Pad", _make_box(Color.WHITE))
	kick.add_theme_stylebox_override("pressed", _make_box(Color.BLACK))

func _make_box(background: Color) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = background
	box.border_color = Color.WHITE
	box.set_border_width_all(2)
	box.set_corner_radius_all(20)
	box.set_content_margin_all(12)
	return box
