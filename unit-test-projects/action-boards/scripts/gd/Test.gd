extends FeatureTest
## Full API test of Action Boards: CallablePad with NamedCalls and the CallableServer. Same tests as scripts/cs/Test.cs.
## MIDI comes as an InputEventMIDI, so no device is needed. The editor (REQ-15 to 17) is in the unit tests of the engine.
## Every check registers its own functions and removes them at its end.
## Expected in the console: 3 warnings of _test_failing_calls(), _test_missing_function() and _test_freed_object(),
## 4 errors of _test_failing_calls() and _test_wrong_values().

const NEXT_WAVE: String = "res://resources/next_wave.tres"

var _log: Array[String] = []
var _arena: Node


## Collects the messages of the errors and warnings, from any thread.
class ErrorCatcher extends Logger:
	var messages: PackedStringArray = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		messages.append(code if rationale.is_empty() else rationale) # An error without a condition has its text in `code`.
		_mutex.unlock()


func _run_tests() -> void:
	await get_tree().process_frame
	_test_properties()
	_test_press()
	_test_shared_file()
	_test_values_and_order()
	_test_failing_calls()
	_test_source()
	_test_missing_function()
	_test_freed_object()
	_test_wrong_values()
	_test_on_and_off()
	_test_group()
	_test_lit_at_the_start()
	_test_switch_by_script()
	_test_finger()
	_test_key_and_gamepad()
	_test_midi()
	_test_pad_config()
	_test_thread()


# The functions of the game. They write down what they were called with.

func _say(text: String) -> void:
	_log.append(text)


func _heal_all() -> void:
	_log.append("heal")


func _start_wave(enemies: int) -> void:
	_log.append("wave %d" % enemies)


func _start_wave_from(enemies: int, source: Object) -> void:
	var pad := source as Pad
	_log.append("wave %d from %s, strength %d" % [enemies, pad.name, roundi(pad.get_press_velocity() * 127.0)])


func _write_thread() -> void:
	_log.append("main" if OS.get_thread_caller_id() == OS.get_main_thread_id() else "other")


## What the functions wrote down since the last call.
func _take_log() -> String:
	var taken: String = ", ".join(_log)
	_log.clear()
	return taken


func _call(call_name: StringName, arguments: Array = [], append_source: bool = false) -> NamedCall:
	var named_call := NamedCall.new()
	named_call.call_name = call_name
	named_call.arguments = arguments
	named_call.append_source = append_source
	return named_call


func _calls(list: Array[NamedCall]) -> NamedCalls:
	var named_calls := NamedCalls.new()
	named_calls.calls = list
	return named_calls


## A file with one call that writes down the text.
func _saying(text: String) -> NamedCalls:
	return _calls([_call(&"check/say", [text])])


## Adds the pad at 0, 100 x 100 pixels.
func _add_pad(calls: NamedCalls, calls_when_off: NamedCalls = null, toggle: bool = false) -> CallablePad:
	var pad := CallablePad.new()
	pad.size = Vector2(100.0, 100.0)
	pad.calls = calls
	pad.calls_when_off = calls_when_off
	pad.toggle_mode = toggle
	add_child(pad)
	return pad


func _send_midi(pitch: int, velocity: int = 127) -> void:
	var event := InputEventMIDI.new()
	event.message = MIDI_MESSAGE_NOTE_ON
	event.pitch = pitch
	event.velocity = velocity
	get_viewport().push_input(event)


func _send_key(key: Key, pressed: bool = true) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = key
	event.pressed = pressed
	get_viewport().push_input(event)


func _send_joypad(button: JoyButton, pressed: bool = true) -> void:
	var event := InputEventJoypadButton.new()
	event.button_index = button
	event.pressed = pressed
	get_viewport().push_input(event)


func _send_touch(pressed: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.position = Vector2(50.0, 50.0)
	event.pressed = pressed
	get_viewport().push_input(event)


## A shortcut with the key K and the gamepad button X.
func _make_shortcut() -> Shortcut:
	var key := InputEventKey.new()
	key.physical_keycode = KEY_K
	var button := InputEventJoypadButton.new()
	button.button_index = JOY_BUTTON_X
	var shortcut := Shortcut.new()
	shortcut.events = [key, button]
	return shortcut


func _test_properties() -> void:
	var pad := CallablePad.new()
	expect(pad is Pad, "REQ-21: a CallablePad is a pad")
	expect_equal(pad.calls, null, "REQ-21: calls defaults to null")
	expect_equal(pad.calls_when_off, null, "REQ-21: calls_when_off defaults to null")
	var on := NamedCalls.new()
	var off := NamedCalls.new()
	pad.set_calls(on)
	pad.set_calls_when_off(off)
	expect(pad.get_calls() == on and pad.calls == on, "REQ-21: the setter, the getter and the property of calls")
	expect(pad.get_calls_when_off() == off and pad.calls_when_off == off, "REQ-21: the setter, the getter and the property of calls_when_off")
	pad.free()


func _test_press() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var pad := _add_pad(_saying("wave"))
	pad.press()
	expect_equal(_take_log(), "wave", "REQ-1: a press calls the function")
	pad.press()
	expect_equal(_take_log(), "wave", "REQ-1: every press calls it again")
	pad.calls = null
	pad.press()
	pad.calls = NamedCalls.new()
	pad.press()
	expect_equal(_take_log(), "", "REQ-1: without calls nothing is called")
	pad.free()
	CallableServer.unregister_all(self)


func _test_shared_file() -> void:
	CallableServer.register_callable(&"arena/heal_all", _heal_all)
	CallableServer.register_callable(&"arena/start_wave", _start_wave)
	CallableServer.register_callable(&"check/say", _say)
	var file: NamedCalls = load(NEXT_WAVE).duplicate()
	var first := _add_pad(file)
	var second := _add_pad(file)
	var button := CallableButton.new()
	button.calls = file
	add_child(button)
	first.press()
	expect_equal(_take_log(), "heal, wave 2", "REQ-2: a pad runs the calls of a file")
	second.press()
	button.press()
	expect_equal(_take_log(), "heal, wave 2, heal, wave 2", "REQ-2: a second pad and a button share the file")
	file.calls = [_call(&"check/say", ["storm"])]
	first.press()
	second.press()
	expect_equal(_take_log(), "storm, storm", "REQ-2: a change of the file counts for every pad from the next press on")
	first.free()
	second.free()
	button.free()
	CallableServer.unregister_all(self)


func _test_values_and_order() -> void:
	CallableServer.register_callable(&"check/say", _say)
	CallableServer.register_callable(&"arena/start_wave", _start_wave)
	var pad := _add_pad(_calls([_call(&"arena/start_wave", [2]), _call(&"check/say", ["b"]), _call(&"arena/start_wave", [7]), _call(&"check/say", ["a"])]))
	pad.press()
	var expected: String = "wave 2, b, wave 7, a"
	var actual: String = _take_log()
	expect_equal(actual, expected, "REQ-3: every call has its own values")
	expect_equal(actual, expected, "REQ-4: the calls run in their order")
	pad.free()
	CallableServer.unregister_all(self)


func _test_failing_calls() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var pad := _add_pad(_calls([_call(&"check/say", ["a"]), _call(&"check/nobody"), null, _call(&""), _call(&"check/say", ["b"])]))
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	OS.remove_logger(catcher)
	expect_equal(_take_log(), "a, b", "REQ-4: a call that fails does not stop the others")
	expect_equal(catcher.messages.size(), 2, "REQ-4: a message for the missing function and one for the missing name, none for an empty entry")
	pad.free()
	CallableServer.unregister_all(self)


func _test_source() -> void:
	CallableServer.register_callable(&"arena/start_wave", _start_wave_from)
	var pad := _add_pad(_calls([_call(&"arena/start_wave", [2], true)]))
	pad.name = "NextWave"
	pad.midi_note = 36
	_send_midi(36, 64)
	expect_equal(_take_log(), "wave 2 from NextWave, strength 64", "REQ-5: the function gets the pad and how hard it was hit")
	pad.press()
	expect_equal(_take_log(), "wave 2 from NextWave, strength 127", "REQ-5: press() has full strength")
	pad.free()
	CallableServer.unregister_all(self)


func _test_missing_function() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var pad := _add_pad(_calls([_call(&"check/later", ["later"]), _call(&"check/say", ["next"])]))
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	pad.press()
	OS.remove_logger(catcher)
	expect(catcher.messages.size() == 1 and "\"check/later\"" in catcher.messages[0], "REQ-6: one warning with the name for two presses")
	expect_equal(_take_log(), "next, next", "REQ-6: the other calls still run")
	CallableServer.register_callable(&"check/later", _say)
	pad.press()
	expect_equal(_take_log(), "later, next", "REQ-7: the pad works as soon as the function is there")
	pad.free()
	CallableServer.unregister_all(self)


func _test_freed_object() -> void:
	CallableServer.register_callable(&"check/say", _say)
	_arena = Node.new()
	CallableServer.register_callable(&"check/arena", Callable(_arena, "is_inside_tree"))
	var pad := _add_pad(_calls([_call(&"check/arena"), _call(&"check/say", ["next"])]))
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	expect_equal(catcher.messages.size(), 0, "REQ-6: no message while the object lives")
	_arena.free()
	pad.press()
	pad.press()
	OS.remove_logger(catcher)
	expect(catcher.messages.size() == 1 and "\"check/arena\"" in catcher.messages[0], "REQ-6: one warning with the name when the object is gone")
	expect_equal(_take_log(), "next, next, next", "REQ-6: the game goes on")
	pad.free()
	CallableServer.unregister_all(self)


func _test_wrong_values() -> void:
	CallableServer.register_callable(&"check/say", _say)
	_arena = Node.new()
	CallableServer.register_callable(&"check/priority", Callable(_arena, "set_process_priority"))
	var pad := _add_pad(_calls([_call(&"check/priority"), _call(&"check/priority", [1, 2]), _call(&"check/say", ["next"])]))
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	expect_equal(catcher.messages.size(), 2, "REQ-8: too few and too many values give an error each")
	expect(catcher.messages.size() == 2 and "set_process_priority" in catcher.messages[0] and "called with 0" in catcher.messages[0], "REQ-8: the error has the function and the reason")
	expect(catcher.messages.size() == 2 and "called with 2" in catcher.messages[1], "REQ-8: the second error has its own reason")
	catcher.messages.clear()
	if OS.is_debug_build(): # A release build converts the value without a check.
		pad.calls = _calls([_call(&"check/priority", ["high"]), _call(&"check/say", ["next"])])
		pad.press()
		expect(catcher.messages.size() == 1 and "Cannot convert argument 1 from String to int" in catcher.messages[0], "REQ-8: a value of the wrong type gives an error")
		expect_equal(_take_log(), "next, next", "REQ-8: the other calls still run")
	OS.remove_logger(catcher)
	_take_log()
	pad.free()
	_arena.free()
	CallableServer.unregister_all(self)


func _test_on_and_off() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var fog := _add_pad(_saying("on"), _saying("off"), true)
	fog.toggled.connect(func(is_on: bool) -> void: _log.append("signal %s" % is_on))
	fog.press()
	expect(fog.button_pressed, "REQ-9: the pad stays lit while it is on")
	expect_equal(_take_log(), "on, signal true", "REQ-9: on runs calls, before the signal")
	fog.press()
	expect(not fog.button_pressed, "REQ-9: the second press turns the pad off")
	expect_equal(_take_log(), "off, signal false", "REQ-9: off runs calls_when_off, before the signal")
	fog.calls_when_off = null
	fog.press()
	fog.press()
	expect_equal(_take_log(), "on, signal true, signal false", "REQ-9: without calls_when_off the pad goes off and calls nothing")
	fog.toggle_mode = false
	fog.calls_when_off = _saying("off")
	fog.press()
	expect_equal(_take_log(), "on", "REQ-9: without toggle_mode only calls run")
	fog.free()
	CallableServer.unregister_all(self)


func _test_group() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var weather := ButtonGroup.new()
	var sun := _add_pad(_saying("sun on"), _saying("sun off"), true)
	var rain := _add_pad(_saying("rain on"), _saying("rain off"), true)
	sun.button_group = weather
	rain.button_group = weather
	sun.press()
	_take_log()
	rain.press()
	expect_equal(_take_log(), "sun off, rain on", "REQ-10: the old pad goes off first, then the new one on")
	expect(rain.button_pressed and not sun.button_pressed, "REQ-10: only one is lit")
	rain.press()
	rain.button_pressed = true
	expect(rain.button_pressed, "REQ-11: a lit pad stays lit when it is pressed again")
	expect_equal(_take_log(), "", "REQ-11: it calls nothing")
	weather.allow_unpress = true
	rain.press()
	expect_equal(_take_log(), "rain off", "REQ-11: with allow_unpress it goes off")
	sun.free()
	rain.free()
	CallableServer.unregister_all(self)


func _test_lit_at_the_start() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var sun := CallablePad.new()
	sun.calls = _saying("on")
	sun.calls_when_off = _saying("off")
	sun.toggle_mode = true
	sun.button_pressed = true
	add_child(sun)
	expect(sun.button_pressed, "REQ-12: the pad is lit at the start")
	expect_equal(_take_log(), "", "REQ-12: a pad that is lit at the start calls nothing")
	remove_child(sun)
	expect_equal(_take_log(), "", "REQ-12: a pad that leaves the scene calls nothing")
	sun.press()
	sun.press()
	expect_equal(_take_log(), "", "REQ-12: outside the scene a press calls nothing")
	add_child(sun)
	sun.press()
	expect_equal(_take_log(), "off", "REQ-12: back in the scene it works")
	sun.free()
	CallableServer.unregister_all(self)


func _test_switch_by_script() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var fog := _add_pad(_saying("on"), _saying("off"), true)
	fog.press()
	fog.button_pressed = false
	fog.button_pressed = true
	expect_equal(_take_log(), "on, off, on", "REQ-13: press() and button_pressed switch the pad with its calls")
	fog.set_pressed_no_signal(false)
	expect(not fog.button_pressed, "REQ-13: set_pressed_no_signal() switches the pad")
	fog.set_pressed_no_signal(true)
	expect_equal(_take_log(), "", "REQ-13: set_pressed_no_signal() calls nothing")
	fog.press()
	expect_equal(_take_log(), "off", "REQ-13: the next press goes on from there")
	fog.free()
	CallableServer.unregister_all(self)


func _test_finger() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var pad := _add_pad(_saying("wave"))
	_send_touch(true)
	expect_equal(_take_log(), "wave", "REQ-14: a finger calls the function at once")
	_send_touch(false)
	expect_equal(_take_log(), "", "REQ-14: letting go calls nothing")
	pad.free()
	CallableServer.unregister_all(self)


func _test_key_and_gamepad() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var pad := _add_pad(_saying("wave"))
	pad.shortcut = _make_shortcut()
	_send_key(KEY_K)
	_send_key(KEY_K, false)
	expect_equal(_take_log(), "wave", "REQ-14: a key calls the function once")
	_send_joypad(JOY_BUTTON_X)
	_send_joypad(JOY_BUTTON_X, false)
	expect_equal(_take_log(), "wave", "REQ-14: a gamepad button calls the function once")
	pad.free()
	CallableServer.unregister_all(self)


func _test_midi() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var pad := _add_pad(_saying("wave"))
	pad.midi_note = 36
	_send_midi(36)
	expect_equal(_take_log(), "wave", "REQ-14: a MIDI note calls the function")
	_send_midi(37)
	expect_equal(_take_log(), "", "REQ-14: another note calls nothing")
	pad.free()
	CallableServer.unregister_all(self)


func _test_pad_config() -> void:
	CallableServer.register_callable(&"check/say", _say)
	var config := PadConfig.new()
	config.color = Color.GOLD
	config.shortcut = _make_shortcut()
	config.midi_note = 39
	var pad := _add_pad(_saying("wave"))
	pad.color = Color.RED
	pad.pad_config = config
	_send_key(KEY_K)
	_send_key(KEY_K, false)
	_send_midi(39)
	expect_equal(_take_log(), "wave, wave", "REQ-14: the key and the note of a settings file call the function")
	expect_equal(pad.color, Color.RED, "REQ-14: the pad keeps its own color beside the file")
	pad.free()
	CallableServer.unregister_all(self)


func _test_thread() -> void:
	CallableServer.register_callable(&"check/thread", _write_thread)
	var pad := _add_pad(_calls([_call(&"check/thread")]))
	pad.press()
	expect_equal(_take_log(), "main", "REQ-22: the calls run in the main thread, before press() returns")
	pad.free()
	CallableServer.unregister_all(self)
