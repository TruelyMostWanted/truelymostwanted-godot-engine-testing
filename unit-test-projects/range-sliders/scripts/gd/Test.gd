extends FeatureTest
## Checks of Interval, HRangeSlider and VRangeSlider, one line per requirement of #1319 with the proof "project".
## Same tests as scripts/cs/Test.cs. Each "ERROR" in the console belongs to a line "expected error": the last check counts them.

const SCENE_PATH: String = "user://range_slider.tscn"

var _errors := ErrorCounter.new()
var _expected_errors: int = 0
var _filtered: int = 0 # How often the shop of REQ-11 filtered.


class ErrorCounter extends Logger:
	var count: int = 0
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, _code: String, _rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		if error_type != ERROR_TYPE_WARNING:
			_mutex.lock()
			count += 1
			_mutex.unlock()


## The own control of REQ-30.
class Bar extends Interval:
	var draws: int = 0
	var drawn_from: float = 0.0
	var drawn_to: float = 0.0
	var changes: Array[Array] = []

	func _draw() -> void:
		draws += 1
		drawn_from = ratio_from_value(lower_value)
		drawn_to = ratio_from_value(upper_value)

	func _values_changed(lower: float, upper: float) -> void:
		changes.append([lower, upper])


func _run_tests() -> void:
	OS.add_logger(_errors)
	_test_save()
	_test_signals()
	_test_set_values()
	_test_wrong_input()
	await _test_shop()
	_test_api()
	await _test_own_control()
	expect_equal(_errors.count, _expected_errors, "no other error in the console")
	OS.remove_logger(_errors)


func _expect_error(action: Callable, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _errors.count
	action.call()
	expect_equal(_errors.count, before + 1, "%s: one error in the console" % message)
	_expected_errors += 1


func _values(interval: Interval) -> Array[float]:
	return [interval.lower_value, interval.upper_value]


func _test_save() -> void:
	var slider := HRangeSlider.new()
	slider.max_value = 100000
	slider.set_values(1000, 25000)
	var scene := PackedScene.new()
	scene.pack(slider)
	slider.free()
	expect_equal(ResourceSaver.save(scene, SCENE_PATH), OK, "REQ-3: save the scene")
	var loaded: HRangeSlider = (ResourceLoader.load(SCENE_PATH, "", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene).instantiate()
	add_child(loaded)
	expect_equal(_values(loaded), [1000.0, 25000.0], "REQ-3: the same values after loading")
	expect_equal(loaded.max_value, 100000.0, "REQ-3: the same range after loading")
	loaded.free()
	DirAccess.remove_absolute(SCENE_PATH)


func _test_signals() -> void:
	var slider := HRangeSlider.new()
	add_child(slider)
	var lower: Array[float] = []
	var upper: Array[float] = []
	var both: Array[Array] = []
	slider.lower_value_changed.connect(func(value: float) -> void: lower.append(value))
	slider.upper_value_changed.connect(func(value: float) -> void: upper.append(value))
	slider.values_changed.connect(func(from: float, to: float) -> void: both.append([from, to]))
	slider.lower_value = 10
	expect_equal([lower, upper, both], [[10.0], [], [[10.0, 100.0]]], "REQ-9: the lower value changed")
	slider.upper_value = 90
	expect_equal([lower, upper, both], [[10.0], [90.0], [[10.0, 100.0], [10.0, 90.0]]], "REQ-9: the upper value changed")
	slider.lower_value = 10
	slider.upper_value = 90
	slider.set_values(10, 90)
	expect_equal([lower.size(), upper.size(), both.size()], [1, 1, 2], "REQ-9: nothing without a change")
	slider.free()


func _test_set_values() -> void:
	var slider := HRangeSlider.new()
	add_child(slider)
	var messages: Array[int] = [0, 0, 0]
	slider.lower_value_changed.connect(func(_value: float) -> void: messages[0] += 1)
	slider.upper_value_changed.connect(func(_value: float) -> void: messages[1] += 1)
	slider.values_changed.connect(func(_lower: float, _upper: float) -> void: messages[2] += 1)
	slider.set_values(20, 80)
	expect_equal(messages, [1, 1, 1], "REQ-12: set_values sends one message")
	slider.set_values_no_signal(30, 70)
	expect_equal(messages, [1, 1, 1], "REQ-12: set_values_no_signal sends none")
	expect_equal(_values(slider), [30.0, 70.0], "REQ-12: set_values_no_signal sets both")
	slider.free()


func _test_wrong_input() -> void:
	var slider := HRangeSlider.new()
	add_child(slider)
	slider.set_values(30, 70)
	slider.lower_value = 90
	expect_equal(_values(slider), [70.0, 70.0], "REQ-13: the lower value stops at the upper one")
	slider.set_values(30, 70)
	slider.upper_value = 10
	expect_equal(_values(slider), [30.0, 30.0], "REQ-13: the upper value stops at the lower one")
	slider.set_values(30, 70)
	var invalid: float = NAN
	_expect_error(func() -> void: slider.set_values(80, 20), "REQ-13: set_values in the wrong order")
	_expect_error(func() -> void: slider.set_values_no_signal(80, 20), "REQ-13: set_values_no_signal in the wrong order")
	_expect_error(func() -> void: slider.set_values(invalid, 50), "REQ-13: set_values with NAN")
	expect_equal(_values(slider), [30.0, 70.0], "REQ-13: wrong input changes nothing")
	slider.free()


func _send_key(key: Key) -> void:
	for pressed: bool in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()


func _send_button(button: MouseButton, position: Vector2, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.position = position
	event.global_position = position
	event.pressed = pressed
	get_viewport().push_input(event, true)


func _send_motion(position: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	event.position = position
	event.global_position = position
	get_viewport().push_input(event, true)


# REQ-11: the shop of step 2 of the guide, without a pointer. The slider is 400 pixels long, x = 360 is at about 90.
func _test_shop() -> void:
	var slider := HRangeSlider.new()
	slider.set_values(10, 30)
	add_child(slider)
	slider.size = Vector2(400, 40)
	await get_tree().process_frame
	var drags: Array[int] = [0, 0]
	var changes: Array[int] = [0]
	slider.values_changed.connect(func(_lower: float, _upper: float) -> void:
		changes[0] += 1
		if not slider.is_dragging():
			_filtered += 1)
	slider.drag_started.connect(func() -> void: drags[0] += 1)
	slider.drag_ended.connect(func(value_changed: bool) -> void:
		drags[1] += 1
		if value_changed:
			_filtered += 1)
	var y: float = slider.size.y / 2.0

	slider.grab_focus()
	_send_key(KEY_RIGHT)
	expect_equal(_values(slider), [11.0, 30.0], "REQ-11: a key moves the lower handle")
	expect_equal(_filtered, 1, "REQ-11: the shop filters once for a key")

	_send_button(MOUSE_BUTTON_LEFT, Vector2(360, y), true)
	expect(slider.is_dragging(), "REQ-11: the press starts a drag")
	_send_motion(Vector2(300, y))
	_send_motion(Vector2(240, y))
	expect(changes[0] >= 3, "REQ-11: values_changed comes during the drag")
	expect_equal(_filtered, 1, "REQ-11: the shop waits during the drag")
	_send_button(MOUSE_BUTTON_LEFT, Vector2(240, y), false)
	expect_equal(drags, [1, 1], "REQ-11: one drag_started and one drag_ended")
	expect_equal(_filtered, 2, "REQ-11: the shop filters once when the handle is let go")
	expect(slider.upper_value > 50 and slider.upper_value < 70, "REQ-11: the upper handle moved to the pointer")

	var lower_before: float = slider.lower_value
	_send_button(MOUSE_BUTTON_WHEEL_UP, Vector2(30, y), true)
	_send_button(MOUSE_BUTTON_WHEEL_UP, Vector2(30, y), false)
	expect_equal(slider.lower_value, lower_before + 1, "REQ-11: the wheel moves the nearest handle")
	expect_equal(_filtered, 3, "REQ-11: the shop filters once for the wheel")

	slider.custom_arrow_step = 5
	_send_key(KEY_RIGHT)
	expect_equal(slider.lower_value, lower_before + 6, "REQ-11: custom_arrow_step sets how far a key moves")
	expect_equal(_filtered, 4, "REQ-11: the shop filters once for the next key")
	expect_equal(drags, [1, 1], "REQ-11: keys and the wheel have no drag")
	slider.free()


# REQ-27: every public name, the same in C#. REQ-28: the same checks on every export.
func _test_api() -> void:
	var slider := HRangeSlider.new()
	add_child(slider)
	expect_equal([slider.min_value, slider.max_value, slider.step, slider.min_distance], [0.0, 100.0, 1.0, 0.0], "REQ-27: the range from the start")
	expect_equal(_values(slider), [0.0, 100.0], "REQ-27: the values from the start")
	expect_equal([slider.exp_edit, slider.editable, slider.scrollable, slider.ticks_on_borders], [false, true, true, false], "REQ-27: the switches from the start")
	expect_equal([slider.custom_arrow_step, slider.tick_count, slider.ticks_position], [0.0, 0, Slider.TICK_POSITION_BOTTOM_RIGHT], "REQ-27: the ticks and the key step from the start")
	expect_equal(slider.ratio_from_value(25), 0.25, "REQ-27: ratio_from_value")
	expect_equal(slider.ratio_to_value(0.25), 25.0, "REQ-27: ratio_to_value")
	expect(not slider.is_dragging(), "REQ-27: is_dragging")
	slider.editable = false
	slider.scrollable = false
	slider.ticks_on_borders = true
	slider.tick_count = 6
	slider.ticks_position = Slider.TICK_POSITION_CENTER
	slider.custom_arrow_step = 5
	expect_equal([slider.editable, slider.scrollable, slider.ticks_on_borders], [false, false, true], "REQ-27: the switches")
	expect_equal([slider.custom_arrow_step, slider.tick_count, slider.ticks_position], [5.0, 6, Slider.TICK_POSITION_CENTER], "REQ-27: the ticks and the key step")
	slider.custom_arrow_step = -1
	expect_equal(slider.custom_arrow_step, 0.0, "REQ-27: a negative key step counts as 0")
	_expect_error(func() -> void: slider.set("ticks_position", 9), "REQ-27: a side of the ticks that does not exist")
	expect_equal(slider.ticks_position, Slider.TICK_POSITION_CENTER, "REQ-27: it changes nothing")
	slider.step = 5
	slider.min_distance = 10
	slider.set_values(52, 53)
	expect_equal(_values(slider), [50.0, 60.0], "REQ-27: step and min_distance")
	slider.min_distance = 0
	slider.step = 1
	slider.max_value = 100000
	slider.exp_edit = true
	expect_equal(slider.ratio_to_value(0.5), 316.0, "REQ-27: exp_edit")
	slider.min_value = 1000
	expect_equal(slider.lower_value, 1000.0, "REQ-27: min_value")
	slider.free()

	var standing := VRangeSlider.new()
	add_child(standing)
	standing.set_values(10, 30)
	expect_equal(_values(standing), [10.0, 30.0], "REQ-27: VRangeSlider")
	standing.free()

	var platform: String = OS.get_name()
	expect(ClassDB.can_instantiate("HRangeSlider") and ClassDB.can_instantiate("VRangeSlider"), "REQ-28: both sliders on %s" % platform)


func _test_own_control() -> void:
	var bar := Bar.new()
	bar.max_value = 20
	bar.set_values(4, 10)
	expect_equal(bar.changes, [], "REQ-30: no _values_changed before the scene tree")
	bar.size = Vector2(200, 8)
	add_child(bar)
	await get_tree().process_frame
	await get_tree().process_frame
	var draws: int = bar.draws
	expect(draws > 0, "REQ-30: the own control draws")
	bar.set_values(5, 12)
	expect_equal(bar.changes, [[5.0, 12.0]], "REQ-30: one _values_changed for set_values")
	await get_tree().process_frame
	await get_tree().process_frame
	expect_equal(bar.draws, draws + 1, "REQ-30: it draws again after set_values")
	expect_equal([bar.drawn_from, bar.drawn_to], [0.25, 0.6], "REQ-30: at the places of the two values")
	bar.set_values_no_signal(6, 13)
	expect_equal(bar.changes, [[5.0, 12.0], [6.0, 13.0]], "REQ-30: one more for set_values_no_signal")
	bar.free()
