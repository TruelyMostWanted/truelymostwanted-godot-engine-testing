extends FeatureTest
## Full API test of Soundboards: Pad, PadConfig, AudioStreamPad and SoundBank. Same tests as scripts/cs/Test.cs.
## MIDI comes as an InputEventMIDI, so no device is needed. The drawn colors are in the unit tests of the engine.
## _test_wrong_names() prints two expected errors, _test_wrong_values() six.

var _bank: SoundBank
var _pressed_pads: Array[String] = []


## Collects the messages of the errors and warnings, from any thread.
class ErrorCatcher extends Logger:
	var messages: PackedStringArray = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		messages.append(code if rationale.is_empty() else rationale) # An error without a condition has its text in `code`.
		_mutex.unlock()


## The own pad of the guide, step 9, with a number in place of the light.
class LightPad extends Pad:
	var energy: float = 0.0

	func _pressed() -> void:
		energy = get_press_velocity()


func _run_tests() -> void:
	await get_tree().process_frame
	_bank = _make_bank()
	_test_defaults()
	_test_finger()
	_test_shortcut()
	_test_midi()
	_test_velocity()
	_test_hidden_and_disabled()
	_test_own_pad()
	_test_sound_bank()
	_test_sounds_of_a_pad()
	_test_polyphony()
	await _test_toggle()
	_test_group()
	_test_stop()
	_test_wrong_names()
	_test_wrong_values()
	_test_without_a_pad()
	_test_config()
	_test_shared_config()
	_test_without_config()
	_test_translation()
	_test_look()
	_test_look_of_one_state()


func _make_sound(seconds: float) -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(int(seconds * 44100.0) * 2)
	var sound := AudioStreamWAV.new()
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.mix_rate = 44100
	sound.data = data
	return sound


## The names kick, snare and rain with 10 seconds of silence, click with a short sound, crash without a sound.
func _make_bank() -> SoundBank:
	var sounds: Dictionary[StringName, AudioStream] = {
		&"kick": _make_sound(10.0),
		&"snare": _make_sound(10.0),
		&"rain": _make_sound(10.0),
		&"click": _make_sound(0.1),
		&"crash": null,
	}
	var bank := SoundBank.new()
	bank.sounds = sounds
	return bank


## Adds the pad at x, 100 x 100 pixels, and writes down its presses.
func _add_pad(pad: Pad, pad_name: String, x: float = 0.0) -> void:
	pad.name = pad_name
	pad.position = Vector2(x, 0.0)
	pad.size = Vector2(100.0, 100.0)
	pad.pressed.connect(func() -> void: _pressed_pads.append(pad_name))
	add_child(pad)


func _add_sound_pad(names: PackedStringArray, x: float = 0.0) -> AudioStreamPad:
	var pad := AudioStreamPad.new()
	pad.sound_bank = _bank
	pad.sound_names = names
	_add_pad(pad, "Pad%d" % int(x), x)
	return pad


## The names of the pads that were pressed since the last call.
func _take_pressed() -> Array[String]:
	var taken: Array[String] = _pressed_pads.duplicate()
	_pressed_pads.clear()
	return taken


func _send_midi(pitch: int, velocity: int = 127, channel: int = 0, message: MIDIMessage = MIDI_MESSAGE_NOTE_ON) -> void:
	var event := InputEventMIDI.new()
	event.message = message
	event.pitch = pitch
	event.velocity = velocity
	event.channel = channel
	get_viewport().push_input(event)


func _send_key(key: Key, pressed: bool = true, echo: bool = false) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = key
	event.pressed = pressed
	event.echo = echo
	get_viewport().push_input(event)


func _send_touch(pressed: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.position = Vector2(50.0, 50.0)
	event.pressed = pressed
	get_viewport().push_input(event)


func _make_shortcut(key: Key) -> Shortcut:
	var event := InputEventKey.new()
	event.physical_keycode = key
	var shortcut := Shortcut.new()
	shortcut.events = [event]
	return shortcut


func _make_box(margin: float) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.set_content_margin_all(margin)
	return box


## The volumes of the players below the pad that play, in whole dB, the quietest first.
func _playing_volumes(pad: AudioStreamPad) -> Array[int]:
	var volumes: Array[int] = []
	for child: Node in pad.get_children(true):
		if child is AudioStreamPlayer and child.playing:
			volumes.append(roundi(child.volume_db))
	volumes.sort()
	return volumes


## The size that a pad needs for this text: tells which text another pad shows.
func _size_of(text: String) -> Vector2:
	var pad := Pad.new()
	pad.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	pad.text = text
	add_child(pad)
	var needed: Vector2 = pad.get_minimum_size()
	pad.free()
	return needed


func _test_defaults() -> void:
	var pad := Pad.new()
	expect(pad is Button, "a pad is a button")
	expect_equal(pad.action_mode, BaseButton.ACTION_MODE_BUTTON_PRESS, "action_mode defaults to press")
	expect_equal(pad.color, Color(0.45, 0.45, 0.5, 1.0), "color defaults to gray")
	expect_equal(pad.midi_note, Pad.MIDI_NOTE_NONE, "midi_note defaults to none")
	expect_equal(pad.midi_channel, Pad.MIDI_CHANNEL_ANY, "midi_channel defaults to any")
	expect_equal(Pad.MIDI_NOTE_NONE, -1, "MIDI_NOTE_NONE")
	expect_equal(Pad.MIDI_CHANNEL_ANY, -1, "MIDI_CHANNEL_ANY")
	expect_equal(pad.pad_config, null, "pad_config defaults to null")
	expect_equal(pad.get_press_velocity(), 1.0, "the strength is 1.0 before the first press")
	pad.free()

	var config := PadConfig.new()
	expect_equal(config.text, "", "PadConfig.text defaults to empty")
	expect_equal(config.icon, null, "PadConfig.icon defaults to null")
	expect_equal(config.shortcut, null, "PadConfig.shortcut defaults to null")
	expect_equal(config.color, Color(0.0, 0.0, 0.0, 0.0), "PadConfig.color defaults to not set")
	expect_equal(config.midi_note, -1, "PadConfig.midi_note defaults to not set")
	expect_equal(config.midi_channel, -1, "PadConfig.midi_channel defaults to not set")

	var sound_pad := AudioStreamPad.new()
	expect(sound_pad is Pad, "an AudioStreamPad is a pad")
	expect_equal(sound_pad.sound_bank, null, "sound_bank defaults to null")
	expect_equal(sound_pad.sound_names, PackedStringArray(), "sound_names defaults to empty")
	expect_equal(sound_pad.bus, &"Master", "bus defaults to Master")
	expect_equal(sound_pad.volume_db, 0.0, "volume_db defaults to 0")
	expect_equal(sound_pad.max_polyphony, 4, "max_polyphony defaults to 4")
	expect(sound_pad.velocity_sensitive, "velocity_sensitive is on by default")
	sound_pad.free()
	expect_equal(SoundBank.new().sounds.size(), 0, "sounds defaults to empty")


# REQ-1: a pad reacts on press, not on release.
func _test_finger() -> void:
	var pad := Pad.new()
	_add_pad(pad, "Kick")
	_send_touch(true)
	expect_equal(_take_pressed(), ["Kick"] as Array[String], "a finger presses the pad at once")
	_send_touch(false)
	expect_equal(_take_pressed(), [] as Array[String], "letting go does nothing")
	pad.free()


# REQ-3: a held key plays once.
func _test_shortcut() -> void:
	var pad := Pad.new()
	_add_pad(pad, "Kick")
	pad.shortcut = _make_shortcut(KEY_K)
	_send_key(KEY_K)
	_send_key(KEY_K, true, true)
	_send_key(KEY_K, false)
	expect_equal(_take_pressed(), ["Kick"] as Array[String], "a held key presses once")

	var button := InputEventJoypadButton.new()
	button.button_index = JOY_BUTTON_X
	button.pressed = true
	pad.shortcut.events = [button]
	get_viewport().push_input(button)
	expect_equal(_take_pressed(), ["Kick"] as Array[String], "a gamepad button presses the pad")
	pad.free()


# REQ-4
func _test_midi() -> void:
	var any := Pad.new()
	_add_pad(any, "Any")
	any.midi_note = 36
	var tenth := Pad.new()
	_add_pad(tenth, "Tenth", 200.0)
	tenth.midi_note = 36
	tenth.midi_channel = 9
	_send_midi(36, 100, 9)
	var both: Array[String] = _take_pressed()
	both.sort()
	expect_equal(both, ["Any", "Tenth"] as Array[String], "a note presses every pad that has it")
	_send_midi(36, 100, 0)
	expect_equal(_take_pressed(), ["Any"] as Array[String], "a pad with a channel ignores the others")
	_send_midi(37)
	_send_midi(36, 100, 0, MIDI_MESSAGE_NOTE_OFF)
	expect_equal(_take_pressed(), [] as Array[String], "another note and the end of a note press nothing")
	any.free()
	tenth.free()


# REQ-6
func _test_velocity() -> void:
	var pad := Pad.new()
	_add_pad(pad, "Kick")
	pad.midi_note = 36
	pad.shortcut = _make_shortcut(KEY_K)
	_send_midi(36, 64)
	expect(is_equal_approx(pad.get_press_velocity(), 64.0 / 127.0), "a MIDI hit has its strength")
	_send_key(KEY_K)
	expect_equal(pad.get_press_velocity(), 1.0, "a key has full strength")
	_send_midi(36, 64)
	_send_touch(true)
	_send_touch(false)
	expect_equal(pad.get_press_velocity(), 1.0, "a finger has full strength")
	_send_midi(36, 64)
	pad.press()
	expect_equal(pad.get_press_velocity(), 1.0, "press() has full strength")
	_take_pressed()
	pad.free()


# REQ-7: two pages of pads share their keys and notes.
func _test_hidden_and_disabled() -> void:
	var first := Pad.new()
	_add_pad(first, "First")
	var second := Pad.new()
	_add_pad(second, "Second")
	for pad: Pad in [first, second]:
		pad.midi_note = 36
		pad.shortcut = _make_shortcut(KEY_K)
	first.hide()
	_send_midi(36)
	_send_key(KEY_K)
	expect_equal(_take_pressed(), ["Second", "Second"] as Array[String], "a hidden pad does not react")
	first.show()
	second.disabled = true
	_send_midi(36)
	_send_key(KEY_K)
	second.press()
	expect_equal(_take_pressed(), ["First", "First"] as Array[String], "a disabled pad does not react")
	first.free()
	second.free()


# REQ-10, REQ-32
func _test_own_pad() -> void:
	var config := PadConfig.new()
	config.midi_note = 39
	var pad := LightPad.new()
	_add_pad(pad, "Light")
	pad.pad_config = config
	_send_midi(39, 64)
	expect(is_equal_approx(pad.energy, 64.0 / 127.0), "an own pad runs its _pressed(), with the note of a file")
	expect_equal(_take_pressed(), ["Light"] as Array[String], "an own pad emits pressed")
	pad.free()


# REQ-11
func _test_sound_bank() -> void:
	var kick := _add_sound_pad(["kick"])
	var snare := _add_sound_pad(["snare"], 200.0)
	expect_equal(kick.sound_bank, snare.sound_bank, "two pads use one bank")
	_bank.sounds[&"late"] = _bank.sounds[&"kick"]
	kick.sound_names = ["late"]
	kick.press()
	expect(kick.is_playing(), "a sound that a script adds to the bank plays")
	expect(not snare.is_playing(), "the other pad is silent")
	_bank.sounds.erase(&"late")
	kick.sound_bank = _make_bank()
	expect(not kick.is_playing(), "a new bank stops the pad")
	kick.free()
	snare.free()


# REQ-12, REQ-23: all sounds play before press() returns.
func _test_sounds_of_a_pad() -> void:
	var pad := _add_sound_pad(["kick", "snare"])
	pad.volume_db = -3.0
	pad.press()
	expect_equal(_playing_volumes(pad), [-3, -3] as Array[int], "all sounds of a pad play at once")
	pad.volume_db = -9.0
	expect_equal(_playing_volumes(pad), [-9, -9] as Array[int], "volume_db changes hits that still ring")
	pad.bus = &"Drums"
	expect_equal(pad.bus, &"Drums", "bus")
	pad.free()


# REQ-14
func _test_polyphony() -> void:
	var pad := _add_sound_pad(["kick"])
	pad.midi_note = 36
	pad.max_polyphony = 2
	_send_midi(36, 127)
	_send_midi(36, 64)
	expect_equal(_playing_volumes(pad), [-6, 0] as Array[int], "quick hits overlap, half the strength is 6 dB less")
	_send_midi(36, 32)
	expect_equal(_playing_volumes(pad), [-12, -6] as Array[int], "one more hit stops the oldest")
	pad.stop()
	pad.velocity_sensitive = false
	_send_midi(36, 32)
	expect_equal(_playing_volumes(pad), [0] as Array[int], "without velocity_sensitive every hit is as loud")
	pad.free()


# REQ-15
func _test_toggle() -> void:
	var pad := _add_sound_pad(["rain"])
	pad.toggle_mode = true
	var states: Array[bool] = []
	pad.toggled.connect(func(on: bool) -> void: states.append(on))
	pad.press()
	expect(pad.is_playing() and pad.button_pressed, "the first press starts the sound")
	pad.press()
	expect(not pad.is_playing() and not pad.button_pressed, "the second press stops it")
	expect_equal(states, [true, false] as Array[bool], "toggled for both presses")

	pad.sound_names = ["click"]
	pad.press()
	expect(pad.button_pressed, "the pad is lit while the sound plays")
	var deadline: int = Time.get_ticks_msec() + 5000
	while pad.button_pressed and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	expect(not pad.button_pressed, "the pad goes out when the sound ends")
	expect_equal(states, [true, false, true, false] as Array[bool], "toggled(false) when the sound ends")
	pad.free()


# REQ-16
func _test_group() -> void:
	var group := ButtonGroup.new()
	var rain := _add_sound_pad(["rain"])
	var wind := _add_sound_pad(["snare"], 200.0)
	for pad: AudioStreamPad in [rain, wind]:
		pad.toggle_mode = true
		pad.button_group = group
	rain.press()
	rain.press()
	expect(rain.is_playing(), "the lit pad plays on if it is pressed again")
	wind.press()
	expect(not rain.is_playing(), "a new pad stops the one before")
	expect(wind.is_playing(), "the new pad plays")
	rain.free()
	wind.free()


# REQ-17
func _test_stop() -> void:
	var pad := _add_sound_pad(["rain"])
	expect(not pad.is_playing(), "a new pad does not play")
	pad.press()
	expect(pad.is_playing(), "is_playing() after a press")
	pad.stop()
	expect(not pad.is_playing(), "stop() stops the pad")
	pad.toggle_mode = true
	pad.press()
	pad.stop()
	expect(not pad.button_pressed, "stop() puts out a lit pad")
	pad.free()


# REQ-18
func _test_wrong_names() -> void:
	var pad := _add_sound_pad(["drum2", "crash", "kick"])
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	OS.remove_logger(catcher)
	expect_equal(catcher.messages.size(), 2, "one error for each name without a sound")
	expect(catcher.messages.size() == 2 and "\"drum2\"" in catcher.messages[0], "the error has the name that is not in the bank")
	expect(catcher.messages.size() == 2 and "\"crash\"" in catcher.messages[1], "the error has the name without a sound")
	expect_equal(_playing_volumes(pad).size(), 1, "the other name plays")

	_take_pressed()
	pad.sound_bank = null
	pad.press()
	expect(not pad.is_playing(), "without a bank the pad is silent")
	expect_equal(_take_pressed().size(), 1, "pressed is still emitted")
	pad.free()


func _test_wrong_values() -> void:
	var pad := AudioStreamPad.new()
	var config := PadConfig.new()
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.midi_note = 128
	pad.midi_channel = 16
	config.midi_note = 128
	config.midi_channel = 16
	pad.max_polyphony = 0
	pad.volume_db = NAN
	OS.remove_logger(catcher)
	expect_equal(catcher.messages.size(), 6, "every wrong value gives an error")
	expect_equal([pad.midi_note, pad.midi_channel], [-1, -1], "the pad keeps its note and channel")
	expect_equal([config.midi_note, config.midi_channel], [-1, -1], "the file keeps its note and channel")
	expect_equal([pad.max_polyphony, pad.volume_db], [4, 0.0], "the pad keeps its polyphony and volume")
	pad.free()


# REQ-24
func _test_without_a_pad() -> void:
	var channel := AudioMixerChannel.new()
	channel.channel_name = &"sfx"
	AudioMixerServer.add_channel(channel)
	AudioMixerServer.play_one_shot(&"sfx", _bank.sounds[&"kick"])
	expect_equal(AudioMixerServer.get_voice_count(&"sfx"), 1, "a script plays a sound of the bank without a pad")
	AudioMixerServer.stop_all()
	AudioMixerServer.remove_channel(&"sfx")


# REQ-27, REQ-29
func _test_config() -> void:
	var pad := Pad.new()
	_add_pad(pad, "Rain")
	pad.text = "Own"
	pad.color = Color.TOMATO
	pad.midi_note = 36
	pad.midi_channel = 2
	pad.shortcut = _make_shortcut(KEY_J)
	var config := PadConfig.new()
	pad.pad_config = config
	expect_equal(pad.get_minimum_size(), _size_of("Own"), "a file without values changes nothing")
	_send_key(KEY_J)
	_send_midi(36, 100, 2)
	expect_equal(_take_pressed().size(), 2, "key and note of the pad count while the file has none")

	config.text = "The rain of the file"
	config.color = Color.STEEL_BLUE
	config.midi_note = 39
	config.shortcut = _make_shortcut(KEY_K)
	expect_equal(pad.get_minimum_size(), _size_of("The rain of the file"), "the text of the file wins")
	_send_midi(39, 100, 2)
	expect_equal(_take_pressed().size(), 1, "the note of the file wins, the channel comes from the pad")
	_send_key(KEY_K)
	expect_equal(_take_pressed().size(), 1, "the key of the file presses the pad")
	config.midi_channel = 9
	_send_midi(39, 100, 2)
	_send_midi(36, 100, 2)
	_send_key(KEY_J)
	expect_equal(_take_pressed().size(), 0, "channel, note and key of the pad do not count")
	_send_midi(39, 100, 9)
	expect_equal(_take_pressed().size(), 1, "the channel of the file wins")
	var icon := PlaceholderTexture2D.new()
	icon.size = Vector2(64.0, 64.0)
	config.icon = icon
	expect(pad.get_minimum_size().y >= 64.0, "the icon of the file shows")

	expect_equal([pad.text, pad.color, pad.midi_note, pad.midi_channel], ["Own", Color.TOMATO, 36, 2], "the pad returns its own values")
	expect_equal(pad.icon, null, "the pad returns its own icon")
	pad.free()


# REQ-28
func _test_shared_config() -> void:
	var rain := PadConfig.new()
	var forest := Pad.new()
	_add_pad(forest, "Forest")
	var harbor := _add_sound_pad(["rain"], 200.0)
	forest.pad_config = rain
	harbor.pad_config = rain
	rain.text = "Rain in the harbor"
	expect_equal(forest.get_minimum_size(), _size_of("Rain in the harbor"), "a change shows on the first pad at once")
	expect_equal(harbor.get_minimum_size(), _size_of("Rain in the harbor"), "a change shows on the second pad at once")
	rain.midi_note = 39
	_send_midi(39)
	expect_equal(_take_pressed().size(), 2, "the new note presses both pads")
	expect(harbor.is_playing(), "a sound pad uses the same file as a plain pad")
	forest.free()
	harbor.free()


# REQ-31
func _test_without_config() -> void:
	var config := PadConfig.new()
	config.text = "The rain of the file"
	config.midi_note = 39
	var pad := Pad.new()
	_add_pad(pad, "Rain")
	pad.pad_config = config
	pad.text = "New"
	pad.midi_note = 50
	expect_equal(pad.get_minimum_size(), _size_of("The rain of the file"), "a new text of the pad waits while the file has one")
	pad.pad_config = null
	expect_equal(pad.get_minimum_size(), _size_of("New"), "without the file the pad shows its new text")
	_send_midi(39)
	expect_equal(_take_pressed().size(), 0, "the note of the file is gone")
	_send_midi(50)
	expect_equal(_take_pressed().size(), 1, "the new note of the pad counts")
	pad.free()


# REQ-34
func _test_translation() -> void:
	var german := Translation.new()
	german.locale = "de"
	german.add_message(&"Rain", &"Regen in der Nacht")
	var domain: TranslationDomain = TranslationServer.get_or_add_domain(&"")
	domain.add_translation(german)
	var locale: String = TranslationServer.get_locale()
	TranslationServer.set_locale("de")
	var config := PadConfig.new()
	expect_equal(config.get_translatable_strings().size(), 0, "no entry for the translation list without a text")
	config.text = "Rain"
	var strings: Array[PackedStringArray] = config.get_translatable_strings()
	expect(strings.size() == 1 and strings[0][0] == "Rain", "the text is in the translation list")
	var pad := Pad.new()
	_add_pad(pad, "Rain")
	pad.pad_config = config
	expect_equal(pad.get_minimum_size(), _size_of("Regen in der Nacht"), "the text of the file is translated")
	expect_equal(config.text, "Rain", "the file keeps its text")
	pad.free()
	TranslationServer.set_locale(locale)
	domain.remove_translation(german)


# REQ-35: the margins tell which box is drawn.
func _test_look() -> void:
	var button := Button.new()
	add_child(button)
	var button_size: Vector2 = button.get_minimum_size()
	var look := Theme.new()
	look.set_stylebox(&"panel", &"Pad", _make_box(40.0))
	button.theme = look
	expect_equal(button.get_minimum_size(), button_size, "the box of the pads does not change a button")
	button.free()
	for pad: Pad in [Pad.new(), AudioStreamPad.new(), LightPad.new()]:
		pad.theme = look
		add_child(pad)
		expect_equal(pad.get_minimum_size().x, 80.0, "one box in the theme styles every kind of pad")
		pad.disabled = true
		expect_equal(pad.get_minimum_size().x, 80.0, "the same box in another state")
		pad.add_theme_stylebox_override(&"panel", _make_box(50.0))
		expect_equal(pad.get_minimum_size().x, 100.0, "a box for one pad")
		pad.free()


# REQ-36
func _test_look_of_one_state() -> void:
	var look := Theme.new()
	look.set_stylebox(&"panel", &"Pad", _make_box(40.0))
	look.set_stylebox(&"normal", &"Button", _make_box(60.0))
	look.set_stylebox(&"pressed", &"Button", _make_box(60.0))
	var pad := Pad.new()
	pad.theme = look
	pad.toggle_mode = true
	add_child(pad)
	expect_equal(pad.get_minimum_size().x, 80.0, "a box for normal buttons changes no pad")
	pad.add_theme_stylebox_override(&"pressed", _make_box(50.0))
	expect_equal(pad.get_minimum_size().x, 80.0, "a box for pressed does not count at rest")
	pad.button_pressed = true
	expect_equal(pad.get_minimum_size().x, 100.0, "a box for pressed wins while the pad is on")
	pad.free()
