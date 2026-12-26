extends FeatureTest
## Full API test of Event Boards: EventPad with NamedEvents and the EventServer. Same tests as scripts/cs/Test.cs.
## MIDI comes as an InputEventMIDI, so no device is needed. The editor (REQ-17 to 19) is in the unit tests of the engine.
## Every check adds its own listeners and removes them at its end.
## Expected in the console: 2 errors of _test_failing_events(), no warning.

const DRAGON: String = "res://resources/dragon.tres"

var _log: Array[String] = []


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
	_test_failing_events()
	_test_sender()
	_test_one_pad_only()
	_test_nobody_listens()
	_test_changed_value()
	_test_on_and_off()
	_test_group()
	_test_lit_at_the_start()
	_test_switch_by_script()
	_test_finger()
	_test_key_and_gamepad()
	_test_midi()
	_test_pad_config()
	_test_without_a_pad()
	_test_thread()
	await _test_send_from_a_thread()


# The listeners. They write down what they heard.

func _on_say(_sender: Object, _event: StringName, payload: String) -> void:
	_log.append(payload)


func _on_any(_sender: Object, event: StringName, payload: Variant) -> void:
	_log.append("%s %s" % [event, payload])


func _on_dragon_appears(sender: Object, _event: StringName, payload: int) -> void:
	var pad := sender as Pad
	if pad:
		_log.append("%d from %s, strength %d" % [payload, pad.name, roundi(pad.get_press_velocity() * 127.0)])
	else:
		_log.append("%d from %s" % [payload, sender.get_class() if sender else "nobody"])


func _on_one_pad(_sender: Object, _event: StringName, _payload: int) -> void:
	_log.append("one pad")


func _change_dictionary(_sender: Object, _event: StringName, payload: Dictionary) -> void:
	_log.append("%d gold, %d items" % [payload.get("gold", 0), payload["loot"].size()])
	payload.erase("gold")
	payload["loot"].clear()


func _change_names(_sender: Object, _event: StringName, payload: PackedStringArray) -> void:
	_log.append("%d names" % payload.size())
	payload.clear()


func _write_thread(_sender: Object, _event: StringName, _payload: Variant) -> void:
	_log.append("main" if OS.get_thread_caller_id() == OS.get_main_thread_id() else "other")


## What the listeners wrote down since the last call.
func _take_log() -> String:
	var taken: String = ", ".join(_log)
	_log.clear()
	return taken


func _make_event(event_name: StringName, payload: Variant = null) -> NamedEvent:
	var event := NamedEvent.new()
	event.event_name = event_name
	event.payload = payload
	return event


func _make_events(list: Array[NamedEvent]) -> NamedEvents:
	var events := NamedEvents.new()
	events.events = list
	return events


## A file with one event that makes the listener write down the text.
func _saying(text: String) -> NamedEvents:
	return _make_events([_make_event(&"check/say", text)])


## Adds the pad at 0, 100 x 100 pixels.
func _add_pad(events: NamedEvents, events_when_off: NamedEvents = null, toggle: bool = false) -> EventPad:
	var pad := EventPad.new()
	pad.size = Vector2(100.0, 100.0)
	pad.events = events
	pad.events_when_off = events_when_off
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
	var pad := EventPad.new()
	expect(pad is Pad, "REQ-23: an EventPad is a pad")
	expect_equal(pad.events, null, "REQ-23: events defaults to null")
	expect_equal(pad.events_when_off, null, "REQ-23: events_when_off defaults to null")
	var on := NamedEvents.new()
	var off := NamedEvents.new()
	pad.set_events(on)
	pad.set_events_when_off(off)
	expect(pad.get_events() == on and pad.events == on, "REQ-23: the setter, the getter and the property of events")
	expect(pad.get_events_when_off() == off and pad.events_when_off == off, "REQ-23: the setter, the getter and the property of events_when_off")
	pad.free()
	var event := NamedEvent.new()
	expect_equal(event.event_name, &"", "REQ-23: event_name defaults to an empty name")
	expect_equal(event.payload, null, "REQ-23: payload defaults to null")
	expect_equal(on.events.size(), 0, "REQ-23: the list of a new file is empty")


func _test_press() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var pad := _add_pad(_saying("dragon"))
	pad.press()
	expect_equal(_take_log(), "dragon", "REQ-1: a press sends the event")
	pad.press()
	expect_equal(_take_log(), "dragon", "REQ-1: every press sends it again")
	pad.events = null
	pad.press()
	pad.events = NamedEvents.new()
	pad.press()
	expect_equal(_take_log(), "", "REQ-1: without events nothing is sent")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_shared_file() -> void:
	EventServer.add_listener(&"dragon/appears", _on_any)
	EventServer.add_listener(&"message/shown", _on_any)
	EventServer.add_listener(&"check/say", _on_say)
	var file: NamedEvents = load(DRAGON).duplicate()
	var first := _add_pad(file)
	var second := _add_pad(file)
	first.press()
	expect_equal(_take_log(), "dragon/appears 2, message/shown A dragon appears!", "REQ-2: a pad sends the events of a file")
	second.press()
	expect_equal(_take_log(), "dragon/appears 2, message/shown A dragon appears!", "REQ-2: a second pad shares the file")
	file.events = [_make_event(&"check/say", "storm")]
	first.press()
	second.press()
	expect_equal(_take_log(), "storm, storm", "REQ-2: a change of the file counts for every pad from the next press on")
	first.free()
	second.free()
	EventServer.remove_all_listeners(self)


func _test_values_and_order() -> void:
	EventServer.add_listener(&"check/a", _on_any)
	EventServer.add_listener(&"check/b", _on_any)
	var pad := _add_pad(_make_events([_make_event(&"check/b", 2), _make_event(&"check/a", "text"), _make_event(&"check/b", Vector2i(1, 2)), _make_event(&"check/a")]))
	pad.press()
	var expected: String = "check/b 2, check/a text, check/b (1, 2), check/a <null>"
	var actual: String = _take_log()
	expect_equal(actual, expected, "REQ-3: every event has one value of any type, or none")
	expect_equal(actual, expected, "REQ-4: the events go out in their order")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_failing_events() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var arena := Node.new()
	EventServer.add_listener(&"check/wrong", Callable(arena, "set_process_priority")) # Takes one value.
	var pad := _add_pad(_make_events([_make_event(&"check/say", "a"), _make_event(&"check/wrong"), null, _make_event(&""), _make_event(&"check/say", "b")]))
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	OS.remove_logger(catcher)
	expect_equal(_take_log(), "a, b", "REQ-4: an event that fails does not stop the others")
	expect_equal(catcher.messages.size(), 2, "REQ-4: an error for the wrong listener and one for the missing name, none for an empty entry")
	expect(catcher.messages.size() == 2 and "check/wrong" in catcher.messages[0] and "set_process_priority" in catcher.messages[0], "REQ-4: the error has the event and the function")
	pad.free()
	arena.free()
	EventServer.remove_all_listeners(self)


func _test_sender() -> void:
	EventServer.add_listener(&"dragon/appears", _on_dragon_appears)
	var pad := _add_pad(_make_events([_make_event(&"dragon/appears", 2)]))
	pad.name = "Dragon"
	pad.midi_note = 36
	_send_midi(36, 64)
	expect_equal(_take_log(), "2 from Dragon, strength 64", "REQ-6: the listener learns which pad it was and how hard it was hit")
	pad.press()
	expect_equal(_take_log(), "2 from Dragon, strength 127", "REQ-6: press() has full strength")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_one_pad_only() -> void:
	var file := _make_events([_make_event(&"dragon/appears", 2)])
	var pad := _add_pad(file)
	var other := _add_pad(file)
	EventServer.add_listener(&"dragon/appears", _on_one_pad, pad)
	other.press()
	expect_equal(_take_log(), "", "REQ-6: a listener of one pad does not hear another one")
	pad.press()
	expect_equal(_take_log(), "one pad", "REQ-6: it hears its own pad")
	pad.free()
	other.free()
	EventServer.remove_all_listeners(self)


func _test_nobody_listens() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var arena := Node.new()
	EventServer.add_listener(&"check/freed", Callable(arena, "set_process_priority"))
	arena.free()
	var pad := _add_pad(_make_events([_make_event(&"check/nobody", 1), _make_event(&"check/freed", 1), _make_event(&"check/say", "next")]))
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	pad.press()
	pad.press()
	OS.remove_logger(catcher)
	expect_equal(catcher.messages.size(), 0, "REQ-7: no message if nobody listens or the listener was freed")
	expect_equal(_take_log(), "next, next", "REQ-7: the game goes on")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_changed_value() -> void:
	EventServer.add_listener(&"check/loot", _change_dictionary)
	EventServer.add_listener(&"check/names", _change_names)
	var pad := _add_pad(_make_events([_make_event(&"check/loot", { "gold": 5, "loot": ["sword", "ring"] }), _make_event(&"check/names", PackedStringArray(["a", "b"]))]))
	pad.press()
	expect_equal(_take_log(), "5 gold, 2 items, 2 names", "REQ-9: the first press sends the value of the file")
	pad.press()
	expect_equal(_take_log(), "5 gold, 2 items, 2 names", "REQ-9: the second one too, although a listener changed what it got")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_on_and_off() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var storm := _add_pad(_saying("on"), _saying("off"), true)
	storm.toggled.connect(func(is_on: bool) -> void: _log.append("signal %s" % is_on))
	storm.press()
	expect(storm.button_pressed, "REQ-11: the pad stays lit while it is on")
	expect_equal(_take_log(), "on, signal true", "REQ-11: on sends events, before the signal")
	storm.press()
	expect(not storm.button_pressed, "REQ-11: the second press turns the pad off")
	expect_equal(_take_log(), "off, signal false", "REQ-11: off sends events_when_off, before the signal")
	storm.events_when_off = null
	storm.press()
	storm.press()
	expect_equal(_take_log(), "on, signal true, signal false", "REQ-11: without events_when_off the pad goes off and sends nothing")
	storm.toggle_mode = false
	storm.events_when_off = _saying("off")
	storm.press()
	expect_equal(_take_log(), "on", "REQ-11: without toggle_mode only events go out")
	storm.free()
	EventServer.remove_all_listeners(self)


func _test_group() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var music := ButtonGroup.new()
	var calm := _add_pad(_saying("calm on"), _saying("calm off"), true)
	var battle := _add_pad(_saying("battle on"), _saying("battle off"), true)
	calm.button_group = music
	battle.button_group = music
	calm.press()
	_take_log()
	battle.press()
	expect_equal(_take_log(), "calm off, battle on", "REQ-12: the old pad goes off first, then the new one on")
	expect(battle.button_pressed and not calm.button_pressed, "REQ-12: only one is lit")
	battle.press()
	battle.button_pressed = true
	expect(battle.button_pressed, "REQ-13: a lit pad stays lit when it is pressed again")
	expect_equal(_take_log(), "", "REQ-13: it sends nothing")
	music.allow_unpress = true
	battle.press()
	expect_equal(_take_log(), "battle off", "REQ-13: with allow_unpress it goes off")
	calm.free()
	battle.free()
	EventServer.remove_all_listeners(self)


func _test_lit_at_the_start() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var calm := EventPad.new()
	calm.events = _saying("on")
	calm.events_when_off = _saying("off")
	calm.toggle_mode = true
	calm.button_pressed = true
	add_child(calm)
	expect(calm.button_pressed, "REQ-14: the pad is lit at the start")
	expect_equal(_take_log(), "", "REQ-14: a pad that is lit at the start sends nothing")
	remove_child(calm)
	expect_equal(_take_log(), "", "REQ-14: a pad that leaves the scene sends nothing")
	calm.press()
	calm.press()
	expect_equal(_take_log(), "", "REQ-14: outside the scene a press sends nothing")
	add_child(calm)
	calm.press()
	expect_equal(_take_log(), "off", "REQ-14: back in the scene it works")
	calm.free()
	EventServer.remove_all_listeners(self)


func _test_switch_by_script() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var storm := _add_pad(_saying("on"), _saying("off"), true)
	storm.press()
	storm.button_pressed = false
	storm.button_pressed = true
	expect_equal(_take_log(), "on, off, on", "REQ-15: press() and button_pressed switch the pad with its events")
	storm.set_pressed_no_signal(false)
	expect(not storm.button_pressed, "REQ-15: set_pressed_no_signal() switches the pad")
	storm.set_pressed_no_signal(true)
	expect_equal(_take_log(), "", "REQ-15: set_pressed_no_signal() sends nothing")
	storm.press()
	expect_equal(_take_log(), "off", "REQ-15: the next press goes on from there")
	storm.free()
	EventServer.remove_all_listeners(self)


func _test_finger() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var pad := _add_pad(_saying("dragon"))
	_send_touch(true)
	expect_equal(_take_log(), "dragon", "REQ-16: a finger sends the event at once")
	_send_touch(false)
	expect_equal(_take_log(), "", "REQ-16: letting go sends nothing")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_key_and_gamepad() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var pad := _add_pad(_saying("dragon"))
	pad.shortcut = _make_shortcut()
	_send_key(KEY_K)
	_send_key(KEY_K, false)
	expect_equal(_take_log(), "dragon", "REQ-16: a key sends the event once")
	_send_joypad(JOY_BUTTON_X)
	_send_joypad(JOY_BUTTON_X, false)
	expect_equal(_take_log(), "dragon", "REQ-16: a gamepad button sends the event once")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_midi() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var pad := _add_pad(_saying("dragon"))
	pad.midi_note = 36
	_send_midi(36)
	expect_equal(_take_log(), "dragon", "REQ-16: a MIDI note sends the event")
	_send_midi(37)
	expect_equal(_take_log(), "", "REQ-16: another note sends nothing")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_pad_config() -> void:
	EventServer.add_listener(&"check/say", _on_say)
	var config := PadConfig.new()
	config.color = Color.GOLD
	config.shortcut = _make_shortcut()
	config.midi_note = 39
	var pad := _add_pad(_saying("dragon"))
	pad.color = Color.RED
	pad.pad_config = config
	_send_key(KEY_K)
	_send_key(KEY_K, false)
	_send_midi(39)
	expect_equal(_take_log(), "dragon, dragon", "REQ-16: the key and the note of a settings file send the event")
	expect_equal(pad.color, Color.RED, "REQ-16: the pad keeps its own color beside the file")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_without_a_pad() -> void:
	EventServer.add_listener(&"dragon/appears", _on_dragon_appears)
	var dragon: NamedEvents = load(DRAGON)
	dragon.emit()
	expect_equal(_take_log(), "2 from nobody", "REQ-21: a script sends the events of a file")
	dragon.emit(self)
	expect_equal(_take_log(), "2 from Node", "REQ-21: a script can name the sender")
	dragon.events[0].emit()
	expect_equal(_take_log(), "2 from nobody", "REQ-21: a script sends one event")
	var timer := Timer.new()
	add_child(timer)
	timer.timeout.connect(dragon.emit)
	timer.timeout.emit()
	expect_equal(_take_log(), "2 from nobody", "REQ-21: a signal sends the events of a file")
	timer.free()
	EventServer.remove_all_listeners(self)


func _test_thread() -> void:
	EventServer.add_listener(&"check/thread", _write_thread)
	var pad := _add_pad(_make_events([_make_event(&"check/thread")]))
	pad.press()
	expect_equal(_take_log(), "main", "REQ-24: the listeners run in the main thread, before press() returns")
	pad.free()
	EventServer.remove_all_listeners(self)


func _test_send_from_a_thread() -> void:
	EventServer.add_listener(&"check/thread", _write_thread)
	var file := _make_events([_make_event(&"check/thread")])
	var thread := Thread.new()
	thread.start(file.emit)
	thread.wait_to_finish()
	await get_tree().process_frame
	await get_tree().process_frame
	expect_equal(_take_log(), "main", "REQ-21: a file sent from another thread is heard in the main thread")
	EventServer.remove_all_listeners(self)
