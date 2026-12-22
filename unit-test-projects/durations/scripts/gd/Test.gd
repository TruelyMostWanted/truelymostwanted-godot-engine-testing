extends FeatureTest
## Checks of TimeSpan, TimeSpanPicker, TimeSpanPickerButton and TimeSpanDialog, one line per requirement of #969.
## Same tests as scripts/cs/Test.cs. Each "ERROR" in the console belongs to a line "expected error": the last check counts them.

signal time_set(value: TimeSpan)

const MAX_USEC: int = 9223372036854775807

@export var wait_time: TimeSpan # Set in scenes/test_gd.tscn.
@export var late: TimeSpan

var _errors := ErrorCounter.new()
var _expected_errors: int = 0


class ErrorCounter extends Logger:
	var count: int = 0
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, _code: String, _rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		if error_type != ERROR_TYPE_WARNING:
			_mutex.lock()
			count += 1
			_mutex.unlock()


class Chest:
	var wait_time := TimeSpan(0, 1, 30, 0, 0)


func _run_tests() -> void:
	OS.add_logger(_errors)
	_test_create()
	_test_calculate()
	_test_parts()
	_test_change()
	_test_text()
	_test_format()
	_test_limits()
	_test_variant()
	_test_save()
	await _test_picker()
	await _test_button()
	await _test_dialog()
	expect_equal(_errors.count, _expected_errors, "no other error in the console")
	OS.remove_logger(_errors)


func _expect_error(action: Callable, expected: Variant, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _errors.count
	expect_equal(action.call(), expected, message)
	expect_equal(_errors.count, before + 1, "%s: one error in the console" % message)
	_expected_errors += 1


func _test_create() -> void:
	expect_equal(TimeSpan().total_microseconds, 0, "REQ-1: empty")
	expect_equal(TimeSpan(0, 1, 30, 0, 0), TimeSpan(0, 0, 90, 0, 0), "REQ-1: constructor, the sum of all units")
	expect_equal(TimeSpan(0, 4, 0, 0, 0).total_microseconds, 14400000000, "REQ-1: 4 hours")
	var original := TimeSpan.from_minutes(90)
	expect_equal(TimeSpan(original), TimeSpan(0, 1, 30, 0, 0), "REQ-1: constructor, a copy")
	expect_equal(TimeSpan.from_days(1.5), TimeSpan(0, 36, 0, 0, 0), "REQ-1: from_days")
	expect_equal(TimeSpan.from_hours(4), TimeSpan(0, 4, 0, 0, 0), "REQ-1: from_hours")
	expect_equal(TimeSpan.from_hours(-2).total_microseconds, -7200000000, "REQ-1: from_hours, 2 hours ago")
	expect_equal(TimeSpan.from_minutes(90), TimeSpan(0, 1, 30, 0, 0), "REQ-1: from_minutes")
	expect_equal(TimeSpan.from_seconds(0.5), TimeSpan(0, 0, 0, 0, 500), "REQ-1: from_seconds")
	expect_equal(TimeSpan.from_milliseconds(2.4).total_microseconds, 2400, "REQ-1: from_milliseconds")
	expect_equal(TimeSpan.from_microseconds(2400), TimeSpan(0, 0, 0, 0, 2.4), "REQ-1: from_microseconds")
	var invalid: float = NAN
	_expect_error(func() -> TimeSpan: return TimeSpan.from_minutes(invalid), TimeSpan(), "REQ-1: NAN gives zero")
	_expect_error(func() -> TimeSpan: return TimeSpan(0, 1, 30, 0, invalid), TimeSpan(), "REQ-1: constructor, NAN gives zero")


func _test_calculate() -> void:
	var hour := TimeSpan.from_hours(1)
	expect_equal(hour + TimeSpan.from_minutes(30), TimeSpan.from_minutes(90), "REQ-2: 1 hour and 30 minutes")
	expect_equal(hour - TimeSpan.from_hours(3), TimeSpan.from_hours(-2), "REQ-3: 1 hour minus 3 hours")
	expect_equal(-TimeSpan.from_hours(2), TimeSpan.from_hours(-2), "REQ-3: the other sign")
	expect(hour == TimeSpan.from_minutes(60) and hour <= TimeSpan.from_minutes(60), "REQ-4: equal")
	expect(hour != TimeSpan() and hour > TimeSpan() and hour >= TimeSpan(), "REQ-4: longer")
	expect(TimeSpan.from_hours(-2) < TimeSpan(), "REQ-4: shorter")


func _test_parts() -> void:
	var span := TimeSpan(2, 3, 30, 7, 2.4)
	expect_equal([span.days, span.hours, span.minutes, span.seconds, span.milliseconds, span.microseconds], [2, 3, 30, 7, 2, 400], "REQ-5: every part")
	expect_equal(TimeSpan.from_minutes(90).minutes, 30, "REQ-5: the minutes of 90 minutes")
	span = TimeSpan.from_minutes(-150)
	expect_equal([span.hours, span.minutes], [-2, -30], "REQ-5: parts of a negative duration")
	span = TimeSpan.from_minutes(90)
	expect_equal([span.total_hours, span.total_minutes, span.total_seconds], [1.5, 90.0, 5400.0], "REQ-6: 90 minutes in one unit")
	expect_equal(TimeSpan.from_hours(36).total_days, 1.5, "REQ-6: total_days")
	expect_equal(TimeSpan.from_milliseconds(2.4).total_milliseconds, 2.4, "REQ-6: total_milliseconds")


func _test_change() -> void:
	var span := TimeSpan(0, 1, 10, 0, 0)
	span.minutes = 90
	expect_equal(span, TimeSpan(0, 2, 30, 0, 0), "REQ-32: 90 minutes carry over")
	span = TimeSpan(2, 3, 30, 0, 0)
	span.hours = 30
	expect_equal(span, TimeSpan(3, 6, 30, 0, 0), "REQ-32: 30 hours carry over")
	span.days = 4
	expect_equal(span, TimeSpan(4, 6, 30, 0, 0), "REQ-32: days")
	span = TimeSpan(0, 0, 1, 10, 0)
	span.seconds = 90
	expect_equal(span, TimeSpan(0, 0, 2, 30, 0), "REQ-32: 90 seconds carry over")
	span = TimeSpan.from_milliseconds(2.4)
	span.microseconds = 1500
	expect_equal(span.total_microseconds, 3500, "REQ-32: 1500 microseconds carry over")
	span = TimeSpan.from_milliseconds(2.4)
	span.milliseconds = 1500
	expect_equal(span.total_microseconds, 1500400, "REQ-32: 1500 milliseconds carry over")
	span = TimeSpan(0, 1, 10, 0, 0)
	span.minutes -= 20
	expect_equal(span, TimeSpan.from_minutes(50), "REQ-32: a negative part counts backwards")
	var chest := Chest.new()
	chest.wait_time.hours = 4
	expect_equal(chest.wait_time, TimeSpan(0, 4, 30, 0, 0), "REQ-33: the hours of a chest")
	_expect_error(_set_minutes_to_nan, TimeSpan.from_minutes(90), "REQ-32: NAN changes nothing")
	_expect_error(_set_total_minutes, TimeSpan.from_minutes(90), "REQ-6: total_minutes is read-only")
	_expect_error(_add_negative_minutes, TimeSpan.from_minutes(90), "add_minutes(-10) changes nothing")

	span = TimeSpan.from_days(1)
	span.add_days(2)
	span.add_hours(1)
	span.add_minutes(10)
	span.add_seconds(30)
	span.add_milliseconds(500)
	span.add_microseconds(400)
	expect_equal(span, TimeSpan(3, 1, 10, 30, 500.4), "REQ-2: every add_ method")
	span.subtract_days(2)
	span.subtract_hours(1)
	span.subtract_minutes(10)
	span.subtract_seconds(30)
	span.subtract_milliseconds(500)
	span.subtract_microseconds(400)
	expect_equal(span, TimeSpan.from_days(1), "REQ-3: every subtract_ method")


func _set_minutes_to_nan() -> TimeSpan:
	var span := TimeSpan.from_minutes(90)
	var invalid: Variant = NAN
	span.minutes = invalid
	return span


func _set_total_minutes() -> TimeSpan:
	var span := TimeSpan.from_minutes(90)
	span.total_minutes = 10.0
	return span


func _add_negative_minutes() -> TimeSpan:
	var span := TimeSpan.from_minutes(90)
	span.add_minutes(-10)
	return span


func _test_text() -> void:
	var texts: Dictionary[String, TimeSpan] = {
		"01:30:00": TimeSpan.from_minutes(90), # REQ-7
		"04:00:00": TimeSpan.from_hours(4),
		"2.03:30:00": TimeSpan(2, 3, 30, 0, 0), # REQ-11
		"00:00:00.002400": TimeSpan.from_milliseconds(2.4), # REQ-14
		"-02:00:00": TimeSpan.from_hours(-2), # REQ-16
	}
	for text: String in texts:
		expect_equal(texts[text].to_text(), text, "REQ-7, REQ-11, REQ-14, REQ-16: to_text")
		expect_equal(str(texts[text]), text, "REQ-7: print() shows the same")
		expect_equal(TimeSpan.from_text(text), texts[text], "REQ-18: from_text")
	expect_equal(TimeSpan.from_text(" 00:00:00.5 "), TimeSpan.from_milliseconds(500), "REQ-18: spaces and a short fraction")
	for text: String in ["4 hours", "04:00", "24:00:00", ""]:
		_expect_error(func() -> TimeSpan: return TimeSpan.from_text(text), TimeSpan(), "REQ-18: \"%s\" gives zero" % text)


func _test_format() -> void:
	expect_equal(TimeSpan.from_hours(4).format("hh:mm"), "04:00", "REQ-12: hours and minutes")
	expect_equal(TimeSpan(0, 0, 1, 23, 456).format("mm:ss.fff"), "01:23.456", "REQ-12: a lap time")
	expect_equal(TimeSpan(0, 0, 1, 23, 456).format("mm\\:ss\\.fff"), "01:23.456", "REQ-13: a format copied from C#")
	var span := TimeSpan(2, 3, 5, 7, 42)
	var formats: Dictionary[String, String] = {
		"d": "2", "ddd": "002", "%h": "3", "hh": "03", "m": "5", "mm": "05", "s": "7", "ss": "07", "fff": "042", "FFF": "042", "FF": "04",
		"h' h 'mm' min'": "3 h 05 min", "c": "2.03:05:07.042000", "": "2.03:05:07.042000",
	}
	for format: String in formats:
		expect_equal(span.format(format), formats[format], "REQ-12: \"%s\"" % format)
	expect_equal(TimeSpan.from_milliseconds(1999).format("ss"), "01", "REQ-12: nothing is rounded")
	expect_equal(TimeSpan.from_hours(-2).format("hh:mm"), "-02:00", "REQ-16: a minus in an own format")
	for format: String in ["hh:xx", "hhh", "hh' h"]:
		_expect_error(func() -> String: return TimeSpan.from_hours(4).format(format), "04:00:00", "REQ-17: \"%s\" gives the fixed text" % format)


func _test_limits() -> void:
	var longest := TimeSpan.from_microseconds(MAX_USEC)
	var shortest := TimeSpan.from_microseconds(-MAX_USEC - 1)
	var step := TimeSpan.from_microseconds(1)
	_expect_error(func() -> TimeSpan: return longest + step, longest, "REQ-15: too large stays at the largest value")
	_expect_error(func() -> TimeSpan: return shortest - step, shortest, "REQ-15: too small stays at the smallest value")
	_expect_error(func() -> TimeSpan: return -shortest, longest, "REQ-15: the smallest value with the other sign")
	var days: float = 1e12
	_expect_error(func() -> TimeSpan: return TimeSpan.from_days(days), longest, "REQ-15: from_days")
	var whole_days: int = 1000000000000
	_expect_error(func() -> TimeSpan: return TimeSpan(whole_days, 0, 0, 0, 0), longest, "REQ-15: constructor, the sum of all units")


func _test_variant() -> void:
	var span := TimeSpan.from_hours(4)
	expect_equal(typeof(span), TYPE_TIME_SPAN, "typeof")
	expect_equal(type_string(typeof(span)), "TimeSpan", "type_string")
	expect_equal({span: "chest"}[TimeSpan.from_minutes(240)], "chest", "the same length is the same key")
	expect([span].has(TimeSpan.from_minutes(240)), "an Array finds it")
	expect(span and not TimeSpan(), "only zero counts as false")
	var received: Array[TimeSpan] = []
	time_set.connect(func(value: TimeSpan) -> void: received.append(value))
	time_set.emit(span)
	expect_equal(received, [span], "a signal")


func _test_save() -> void:
	expect_equal(wait_time, TimeSpan.from_hours(4), "REQ-9: the duration of this scene")
	expect_equal(late, TimeSpan.from_hours(-2), "REQ-9: the negative duration of this scene")
	var picker := TimeSpanPicker.new()
	picker.value = TimeSpan(2, 3, 30, 0, 2.4)
	var scene := PackedScene.new()
	scene.pack(picker)
	picker.free()
	for path: String in ["user://durations.tscn", "user://durations.scn"]:
		expect_equal(ResourceSaver.save(scene, path), OK, "REQ-9: save %s" % path)
		var loaded: TimeSpanPicker = (ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene).instantiate()
		expect_equal(loaded.value, TimeSpan(2, 3, 30, 0, 2.4), "REQ-9: the same duration after loading")
		loaded.free()
		DirAccess.remove_absolute(path)


## The numbers of the visible fields.
func _numbers(picker: TimeSpanPicker) -> Array[int]:
	var numbers: Array[int] = []
	for node: Node in picker.find_children("Value", "SpinBox", true, false):
		var field := node as SpinBox
		if field.is_visible_in_tree():
			numbers.append(int(field.value))
	return numbers


## One click of the player on the upper arrow of the minutes, as a screen reader does it.
func _click_minutes_up(picker: TimeSpanPicker) -> void:
	(picker.find_children("Up", "Button", true, false)[2] as Button).pressed.emit()


func _expect_shared_properties(node: Node) -> void:
	for unit: String in ["days", "hours", "minutes", "seconds", "milliseconds"]:
		expect_equal(node.get(unit + "_visible"), true, "%s: %s_visible is on" % [node.get_class(), unit])
	expect_equal(node.get("value"), TimeSpan(), "%s: value" % node.get_class())
	expect_equal(node.get("min_value"), TimeSpan(), "%s: min_value" % node.get_class())
	expect_equal(node.get("max_value"), TimeSpan(999, 23, 59, 59, 999), "%s: max_value" % node.get_class())
	node.set("max_value", TimeSpan.from_hours(2))
	node.set("value", TimeSpan.from_hours(3))
	expect_equal(node.get("value"), TimeSpan.from_hours(2), "%s: a value above the longest" % node.get_class())
	node.set("min_value", TimeSpan.from_hours(5))
	expect_equal(node.get("max_value"), TimeSpan.from_hours(5), "%s: min_value raises max_value" % node.get_class())
	node.set("max_value", TimeSpan.from_hours(1))
	expect_equal(node.get("max_value"), TimeSpan.from_hours(5), "%s: max_value stays at min_value" % node.get_class())
	node.set("min_value", TimeSpan())
	node.set("value", TimeSpan.from_minutes(25))


func _test_picker() -> void:
	var picker := TimeSpanPicker.new()
	add_child(picker)
	var changes: Array[TimeSpan] = []
	picker.value_changed.connect(func(value: TimeSpan) -> void: changes.append(value))
	_expect_shared_properties(picker)
	picker.editable = false
	picker.editable = true
	expect_equal(changes.size(), 0, "REQ-24: nothing for changes by the script")
	_click_minutes_up(picker)
	expect_equal(changes, [TimeSpan.from_minutes(26)], "REQ-24: a change by the player")

	picker.value = TimeSpan.from_minutes(90)
	expect_equal(_numbers(picker), [0, 1, 30, 0, 0], "REQ-21: all fields")
	picker.days_visible = false
	picker.hours_visible = false
	expect_equal(_numbers(picker), [90, 0, 0], "REQ-21: 90 minutes stay 90")
	picker.hours_visible = true
	picker.minutes_visible = false
	picker.milliseconds_visible = false
	expect_equal(_numbers(picker), [1, 1800], "REQ-21: hidden minutes count in the seconds")
	picker.minutes_visible = true
	picker.seconds_visible = false
	picker.value = TimeSpan(0, 0, 25, 30, 0)
	_click_minutes_up(picker)
	expect_equal(picker.value, TimeSpan.from_minutes(26), "REQ-21: a rest that no field shows becomes zero")

	picker.focus_first_field()
	expect(picker.is_ancestor_of(get_viewport().gui_get_focus_owner()), "focus_first_field")
	expect_equal(picker.get_theme_constant("buttons_height"), 32, "theme constant buttons_height")
	picker.queue_free()
	await get_tree().process_frame


func _test_button() -> void:
	var button := TimeSpanPickerButton.new()
	add_child(button)
	var changes: Array[TimeSpan] = []
	var closed: Array[TimeSpan] = []
	button.value_changed.connect(func(value: TimeSpan) -> void: changes.append(value))
	button.popup_closed.connect(func() -> void: closed.append(button.value))
	_expect_shared_properties(button)
	expect_equal(button.text, "00:25:00", "TimeSpanPickerButton: text")
	expect_equal(changes.size(), 0, "REQ-24: the button reports nothing for changes by the script")
	button.get_popup().popup()
	_click_minutes_up(button.get_picker())
	button.get_popup().hide()
	await get_tree().process_frame
	expect_equal(changes, [TimeSpan.from_minutes(26)], "REQ-24: the button reports a change by the player")
	expect_equal(closed, [TimeSpan.from_minutes(26)], "TimeSpanPickerButton: popup_closed comes once")
	button.queue_free()


func _test_dialog() -> void:
	var dialog := TimeSpanDialog.new()
	add_child(dialog)
	var selected: Array[TimeSpan] = []
	dialog.value_selected.connect(func(value: TimeSpan) -> void: selected.append(value))
	expect_equal(dialog.title, "Set a Duration", "TimeSpanDialog: title")
	_expect_shared_properties(dialog)
	dialog.popup_centered()
	_click_minutes_up(dialog.get_picker())
	expect_equal(dialog.get_picker().value, TimeSpan.from_minutes(26), "REQ-27: the fields show the new duration")
	expect_equal(dialog.value, TimeSpan.from_minutes(25), "REQ-27: value keeps the old one until OK")
	dialog.get_cancel_button().pressed.emit()
	await get_tree().process_frame
	expect_equal(selected.size(), 0, "REQ-27: Cancel reports nothing")
	expect_equal(dialog.value, TimeSpan.from_minutes(25), "REQ-27: Cancel changes nothing")
	expect_equal(dialog.get_picker().value, TimeSpan.from_minutes(25), "REQ-27: Cancel brings the fields back")
	dialog.popup_centered()
	_click_minutes_up(dialog.get_picker())
	dialog.get_ok_button().pressed.emit()
	await get_tree().process_frame
	expect_equal(selected, [TimeSpan.from_minutes(26)], "REQ-27: OK reports the duration once")
	expect_equal(dialog.value, TimeSpan.from_minutes(26), "REQ-27: value after OK")
	expect(not dialog.visible, "REQ-27: OK closes the dialog")
	dialog.queue_free()
