extends FeatureTest
## Checks of DateTime, DateTimePicker, DateTimePickerButton and DateTimeDialog, one line per requirement of #994.
## Same tests as scripts/cs/Test.cs. No check depends on the time zone of the machine.
## Each "ERROR" in the console belongs to a line "expected error": the last check counts them.

## 24 December 2026, 17:30 UTC.
const EVENT_UNIX: int = 1798133400
const EVENT_USEC: int = 1798133400000000

@export var starts_at: DateTime # Set in scenes/test_gd.tscn.
@export var birthday: DateTime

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


func _run_tests() -> void:
	OS.add_logger(_errors)
	_test_create()
	_test_parts()
	_test_compare()
	_test_calculate()
	_test_change()
	_test_text()
	_test_format()
	_test_limits()
	_test_save()
	await _test_picker()
	await _test_button()
	await _test_dialog()
	_measure()
	expect_equal(_errors.count, _expected_errors, "no other error in the console")
	OS.remove_logger(_errors)


func _expect_error(action: Callable, expected: Variant, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _errors.count
	expect_equal(action.call(), expected, message)
	expect_equal(_errors.count, before + 1, "%s: one error in the console" % message)
	_expected_errors += 1


func _event() -> DateTime:
	return DateTime.from_unix_time(EVENT_UNIX)


func _test_create() -> void:
	expect(absf(DateTime.now().unix_time - Time.get_unix_time_from_system()) < 2.0, "REQ-1: now")
	var local := DateTime(2026, 12, 24, 18, 30, 45)
	expect_equal([local.year, local.month, local.day, local.hour, local.minute, local.second], [2026, 12, 24, 18, 30, 45], "REQ-2: date and time")
	expect_equal(DateTime(2026, 12, 24), DateTime(2026, 12, 24, 0, 0, 0), "REQ-2: a day at 00:00")
	expect_equal(DateTime.from_parts(2026, 12, 24, 18, 30, 45), local, "REQ-2: from_parts, local time")
	expect_equal(DateTime(local), local, "REQ-2: a copy")
	expect_equal(DateTime("2026-12-24T17:30:00Z"), _event(), "REQ-12: constructor with a text")
	expect_equal(DateTime.LOCAL_TIME, -2147483648, "LOCAL_TIME")
	expect_equal(DateTime.UTC, 0, "UTC")


func _test_parts() -> void:
	var local := DateTime(2026, 12, 24, 18, 30, 0)
	expect_equal(local.weekday, Time.WEEKDAY_THURSDAY, "REQ-3: a Thursday")
	expect_equal([local.millisecond, local.microsecond], [0, 0], "REQ-3: fractions")
	var parts: Dictionary = local.to_dictionary()
	expect_equal([parts.year, parts.month, parts.day, parts.weekday, parts.hour, parts.minute, parts.second], [2026, 12, 24, Time.WEEKDAY_THURSDAY, 18, 30, 0], "REQ-3: to_dictionary")
	var utc: Dictionary = _event().to_dictionary(DateTime.UTC)
	expect_equal([utc.day, utc.hour, utc.minute], [24, 17, 30], "REQ-4: UTC")
	expect_equal(_event().to_dictionary(60).hour, 18, "REQ-4: +60 minutes")
	expect_equal(_event().to_dictionary(-840).hour, 3, "REQ-4: -840 minutes")
	_expect_error(func() -> Dictionary: return _event().to_dictionary(1), {}, "REQ-4: no zone has 1 minute")
	expect_equal(DateTime.from_parts(2026, 12, 24, 18, 30, 0, 60), _event(), "REQ-4: from_parts with an offset")

	var empty := DateTime()
	expect(empty.is_empty() and not empty, "REQ-15: a new date is empty")
	expect_equal([empty.year, empty.month, empty.day, empty.weekday, empty.hour, empty.unix_microseconds], [0, 0, 0, 0, 0, 0], "REQ-15: its parts are 0")
	expect_equal([empty.to_text(), empty.format("yyyy")], ["", ""], "REQ-15: its text is empty")
	expect_equal(empty.to_dictionary(), {}, "REQ-15: its dictionary is empty")
	expect(not DateTime.from_unix_time(0).is_empty(), "REQ-15: 1970 is a date")


func _test_compare() -> void:
	var early := _event()
	var late := DateTime.from_unix_time(EVENT_UNIX + 1)
	expect(early < late and late > early and early <= late and late >= early, "REQ-5: earlier and later")
	expect(early == _event() and early <= _event() and early >= _event() and early != late, "REQ-5: equal")
	var dates: Array[DateTime] = [late, early, DateTime()]
	dates.sort()
	expect_equal(dates, [DateTime(), early, late], "REQ-15: an empty date is the earliest")
	expect_equal({early: "event"}[_event()], "event", "REQ-5: the same moment is the same key")
	expect_equal(typeof(early), TYPE_DATE_TIME, "typeof")
	expect_equal(type_string(typeof(early)), "DateTime", "type_string")


func _test_calculate() -> void:
	var two_hours := TimeSpan.from_hours(2)
	var later := _event() + two_hours
	expect_equal(later - _event(), two_hours, "REQ-6: the duration between two dates")
	var rest: Variant = later
	rest -= _event()
	expect_equal(rest, two_hours, "REQ-6: -= with a date leaves a duration")
	expect_equal(later - two_hours, _event(), "REQ-6: a date minus a duration")
	expect_equal(_event() - later, TimeSpan.from_hours(-2), "REQ-6: negative if earlier")
	_expect_error(func() -> TimeSpan: return _event() - DateTime(), TimeSpan(), "REQ-6: no duration to an empty date")
	_expect_error(func() -> DateTime: return DateTime() + two_hours, DateTime(), "REQ-6: an empty date stays empty")

	var daily := DateTime(2026, 3, 28, 18, 30, 0)
	daily.add_days(1)
	expect_equal([daily.day, daily.hour, daily.minute], [29, 18, 30], "REQ-7: one day later, across the clock change in Europe")
	var monthly := DateTime(2026, 10, 24, 18, 30, 0)
	monthly.add_months(1)
	expect_equal([monthly.month, monthly.hour, monthly.minute], [11, 18, 30], "REQ-7: one month later")

	var payday := DateTime(2026, 1, 31)
	payday.add_months(1)
	expect_equal([payday.month, payday.day], [2, 28], "REQ-8: 31 January plus 1 month")
	payday = DateTime(2028, 1, 31)
	payday.add_months(1)
	expect_equal([payday.month, payday.day], [2, 29], "REQ-8: in a leap year")
	expect_equal([DateTime.days_in_month(2026, 2), DateTime.days_in_month(2028, 2)], [28, 29], "REQ-8: days_in_month")
	_expect_error(func() -> int: return DateTime.days_in_month(2026, 13), 0, "REQ-8: month 13 has no days")

	var moved := _event()
	moved.add_years(1, DateTime.UTC)
	moved.add_months(1, DateTime.UTC)
	moved.add_days(1, DateTime.UTC)
	expect_equal(moved.to_text(DateTime.UTC), "2028-01-25T17:30:00Z", "REQ-7: add_years, add_months, add_days")
	moved.subtract_days(1, DateTime.UTC)
	moved.subtract_months(1, DateTime.UTC)
	moved.subtract_years(1, DateTime.UTC)
	expect_equal(moved, _event(), "REQ-7: subtract_years, subtract_months, subtract_days")
	moved.add_hours(1)
	moved.add_minutes(10)
	moved.add_seconds(30)
	moved.add_milliseconds(500)
	moved.add_microseconds(400)
	expect_equal(moved.to_text(DateTime.UTC), "2026-12-24T18:40:30.500400Z", "REQ-6: the add_ methods of exact time")
	moved.subtract_hours(1)
	moved.subtract_minutes(10)
	moved.subtract_seconds(30)
	moved.subtract_milliseconds(500)
	moved.subtract_microseconds(400)
	expect_equal(moved, _event(), "REQ-6: the subtract_ methods of exact time")
	_expect_error(_add_negative_days, _event(), "add_days(-1) changes nothing")

	var summer := DateTime(2026, 7, 1, 12, 0, 0)
	expect_equal(summer.hour, 12, "REQ-9: a July date keeps its clock")
	expect_equal(DateTime.from_text(summer.to_text()), summer, "REQ-9: its text holds the offset of July")


func _add_negative_days() -> DateTime:
	var date := _event()
	date.add_days(-1)
	return date


func _test_change() -> void:
	var date := DateTime(2026, 12, 24, 18, 30, 0)
	date.hour = 20
	expect_equal(date, DateTime(2026, 12, 24, 20, 30, 0), "REQ-32: the hour")
	date.day = 26
	date.minute = 45
	date.second = 12
	date.millisecond = 500
	date.microsecond = 7
	expect_equal([date.day, date.hour, date.minute, date.second, date.millisecond, date.microsecond], [26, 20, 45, 12, 500, 7], "REQ-32: every small part")
	date = DateTime(2026, 1, 31, 18, 30, 0)
	date.month = 2
	expect_equal(date, DateTime(2026, 2, 28, 18, 30, 0), "REQ-32: 31 January with month 2")
	date = DateTime(2028, 2, 29, 18, 30, 0)
	date.year = 2027
	expect_equal(date, DateTime(2027, 2, 28, 18, 30, 0), "REQ-32: 29 February in another year")

	_expect_error(func() -> DateTime: return _with_part("month", 13), DateTime(2026, 4, 1, 18, 30, 0), "REQ-33: month 13")
	_expect_error(func() -> DateTime: return _with_part("minute", 90), DateTime(2026, 4, 1, 18, 30, 0), "REQ-33: minute 90")
	_expect_error(func() -> DateTime: return _with_part("day", 31), DateTime(2026, 4, 1, 18, 30, 0), "REQ-33: 31 April")
	_expect_error(func() -> DateTime: return _with_part("hour", NAN), DateTime(2026, 4, 1, 18, 30, 0), "REQ-33: NAN")

	date = DateTime(2026, 12, 24, 18, 30, 0)
	date.change_date(2027, 3, 31)
	expect_equal(date, DateTime(2027, 3, 31, 18, 30, 0), "REQ-34: the whole day in one step")
	date = _event()
	date.change_date(2027, 3, 31, DateTime.UTC)
	expect_equal(date.to_text(DateTime.UTC), "2027-03-31T17:30:00Z", "REQ-34: in UTC")
	date = DateTime()
	date.change_date(2027, 3, 31)
	expect_equal(date, DateTime(2027, 3, 31), "REQ-34: an empty date gets 00:00")
	_expect_error(_change_to_30_february, _event(), "REQ-34: 30 February changes nothing")


## 18:30 on 1 April 2026 with one part set.
func _with_part(part: String, number: Variant) -> DateTime:
	var date := DateTime(2026, 4, 1, 18, 30, 0)
	match part:
		"month":
			date.month = number
		"minute":
			date.minute = number
		"day":
			date.day = number
		"hour":
			date.hour = number
	return date


func _change_to_30_february() -> DateTime:
	var date := _event()
	date.change_date(2027, 2, 30)
	return date


func _test_text() -> void:
	expect_equal(_event().to_text(60), "2026-12-24T18:30:00+01:00", "REQ-11: the fixed text")
	expect_equal(_event().to_text(DateTime.UTC), "2026-12-24T17:30:00Z", "REQ-11: in UTC")
	expect_equal(str(_event()), _event().to_text(), "REQ-11: print() shows the same")
	expect_equal(DateTime.from_unix_microseconds(EVENT_USEC + 2400).to_text(DateTime.UTC), "2026-12-24T17:30:00.002400Z", "REQ-11: fractions")
	_expect_error(func() -> String: return _event().to_text(1), _event().to_text(), "REQ-11: no zone has 1 minute")
	for text: String in ["2026-12-24T18:30:00+01:00", "2026-12-24T17:30:00Z"]:
		expect_equal(DateTime.from_text(text), _event(), "REQ-12: \"%s\"" % text)
	expect_equal(DateTime.from_text("2026-12-24T18:30", 60), _event(), "REQ-12: no offset, given by offset_minutes")
	expect_equal(DateTime.from_text("2026-12-24 18:30:00.5"), DateTime(2026, 12, 24, 18, 30, 0) + TimeSpan.from_milliseconds(500), "REQ-12: local time with a space")
	expect_equal(DateTime.from_text("2026-12-24"), DateTime(2026, 12, 24), "REQ-12: a day")
	expect_equal(DateTime.from_text(""), DateTime(), "REQ-12: an empty text, no error")
	for text: String in ["24.12.2026", "2026-02-30"]:
		_expect_error(func() -> DateTime: return DateTime.from_text(text), DateTime(), "REQ-12: \"%s\"" % text)


func _test_format() -> void:
	var date := DateTime.from_unix_microseconds(EVENT_USEC + 500000)
	var formats: Dictionary[String, String] = {
		"dddd, d MMMM yyyy, HH:mm": "Thursday, 24 December 2026, 18:30",
		"MMMM d, h:mm tt": "December 24, 6:30 PM",
		"yy MMM MM M ddd dd": "26 Dec 12 12 Thu 24",
		"H hh h mm m ss s": "18 06 6 30 30 00 0",
		"f ffffff zzz": "5 500000 +01:00",
		"HH 'Uhr'": "18 Uhr",
		"HH \\U\\h\\r": "18 Uhr",
	}
	for format: String in formats:
		expect_equal(date.format(format, 60), formats[format], "REQ-13: \"%s\"" % format)
	_expect_error(func() -> String: return date.format("HH:xx"), date.to_text(), "REQ-13: an unknown letter")
	_expect_error(func() -> String: return date.format("HH:mm", 1), date.to_text(), "REQ-13: no zone has 1 minute")

	var translation := Translation.new()
	translation.locale = "de"
	translation.add_message("Thursday", "Donnerstag")
	translation.add_message("December", "Dezember")
	var locale: String = TranslationServer.get_locale()
	TranslationServer.add_translation(translation)
	TranslationServer.set_locale("de")
	expect_equal(date.format("dddd, d MMMM", DateTime.UTC), "Donnerstag, 24 Dezember", "REQ-14: names in the language of the game")
	TranslationServer.set_locale(locale)
	TranslationServer.remove_translation(translation)


func _test_limits() -> void:
	var year: int = 2026
	_expect_error(func() -> DateTime: return DateTime(year, 2, 30), DateTime(), "REQ-16: 30 February")
	_expect_error(func() -> DateTime: return DateTime(year, 2, 1, 25, 0, 0), DateTime(), "REQ-16: hour 25")
	_expect_error(func() -> DateTime: return DateTime.from_parts(year, 2, 30), DateTime(), "REQ-16: from_parts")

	var latest := DateTime.from_text("9999-12-31T23:59:59.999999Z")
	var earliest := DateTime.from_text("0001-01-01T00:00:00Z")
	var day := TimeSpan.from_days(1)
	_expect_error(func() -> DateTime: return latest + day, latest, "REQ-17: too late stays at the latest date")
	_expect_error(func() -> DateTime: return earliest - day, earliest, "REQ-17: too early stays at the earliest date")
	var far: float = 1e20
	_expect_error(func() -> DateTime: return DateTime.from_unix_time(far), latest, "REQ-17: from_unix_time")
	var microseconds: int = 9223372036854775807
	_expect_error(func() -> DateTime: return DateTime.from_unix_microseconds(microseconds), latest, "REQ-17: from_unix_microseconds")
	var invalid: float = NAN
	_expect_error(func() -> DateTime: return DateTime.from_unix_time(invalid), DateTime(), "REQ-17: NAN gives an empty date")

	var today := DateTime.now().start_of_day()
	expect_equal(DateTime.now().start_of_day(), today, "REQ-19: already here today")
	var yesterday := DateTime.now()
	yesterday.subtract_days(1)
	expect(yesterday.start_of_day() < today, "REQ-19: yesterday was another day")
	expect(DateTime().start_of_day() < today, "REQ-19: a first visit counts")
	expect_equal(_event().start_of_day(DateTime.UTC).to_text(DateTime.UTC), "2026-12-24T00:00:00Z", "REQ-19: start_of_day in UTC")
	_expect_error(func() -> DateTime: return _event().start_of_day(1), DateTime(), "REQ-19: no zone has 1 minute")

	expect_equal(_event().unix_time, float(EVENT_UNIX), "REQ-20: unix_time")
	expect_equal(_event().unix_microseconds, EVENT_USEC, "REQ-20: unix_microseconds")
	expect_equal(DateTime.from_unix_microseconds(EVENT_USEC), _event(), "REQ-20: from_unix_microseconds")
	var text: String = Time.get_datetime_string_from_unix_time(EVENT_UNIX)
	expect_equal(DateTime.from_text(text, DateTime.UTC), _event(), "REQ-20: a text of Time")


func _test_save() -> void:
	expect_equal(starts_at, _event(), "REQ-18: the date of this scene")
	expect(birthday.is_empty(), "REQ-18: the empty date of this scene")
	var saved: Resource = load("res://resources/saved_event.tres")
	expect_equal(saved.starts_at, _event(), "REQ-18: the saved event")
	expect(saved.birthday.is_empty(), "REQ-18: its empty date")
	var picker: DateTimePicker = (load("res://scenes/saved_event.tscn") as PackedScene).instantiate()
	expect_equal(picker.value, _event(), "REQ-18: the saved scene")
	picker.free()
	for path: String in ["user://saved_event.tres", "user://saved_event.res"]:
		expect_equal(ResourceSaver.save(saved, path), OK, "REQ-18, REQ-31: save %s" % path)
		var loaded: Resource = ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)
		expect_equal([loaded.starts_at, loaded.birthday], [_event(), DateTime()], "REQ-18: the same moment after loading %s" % path)
		if path.ends_with(".tres"):
			expect(FileAccess.get_file_as_string(path).contains("DateTime(\"2026-12-24T17:30:00Z\")"), "REQ-18: stored in UTC, the same in every time zone")
		DirAccess.remove_absolute(path)
	expect_equal(bytes_to_var(var_to_bytes(_event())), _event(), "REQ-18: bytes")


func _expect_shared_properties(node: Node) -> void:
	var defaults: Dictionary[String, Variant] = {
		"value": DateTime(), "min_value": DateTime(), "max_value": DateTime(), "offset_minutes": DateTime.LOCAL_TIME,
		"first_weekday": Time.WEEKDAY_MONDAY, "twelve_hour_clock": false, "date_visible": true, "time_visible": true,
		"seconds_visible": false, "now_button_visible": true, "clear_button_visible": false,
	}
	for property: String in defaults:
		expect_equal(node.get(property), defaults[property], "%s: %s" % [node.get_class(), property])
	node.set("max_value", _event())
	node.set("value", _event() + TimeSpan.from_days(1))
	expect_equal(node.get("value"), _event(), "%s: a value above the latest" % node.get_class())
	node.set("max_value", DateTime())
	node.set("value", _event())


## One click of the player on the Now button.
func _press_now(picker: DateTimePicker) -> void:
	(picker.find_children("Now", "Button", true, false)[0] as Button).pressed.emit()


func _test_picker() -> void:
	var picker := DateTimePicker.new()
	add_child(picker)
	var changes: Array[DateTime] = []
	picker.value_changed.connect(func(value: DateTime) -> void: changes.append(value))
	_expect_shared_properties(picker)
	expect_equal(picker.editable, true, "DateTimePicker: editable")
	expect_equal(changes.size(), 0, "REQ-26: nothing for changes by the script")
	picker.value = DateTime(2000, 1, 1, 0, 0, 0)  # Another year, so Now is always a change.
	_press_now(picker)
	expect_equal(changes, [picker.value], "REQ-26: a change by the player")
	picker.focus_first_field()
	expect(picker.is_ancestor_of(get_viewport().gui_get_focus_owner()), "focus_first_field")
	expect_equal(picker.get_theme_constant("buttons_height"), 24, "theme constant buttons_height")
	picker.queue_free()
	await get_tree().process_frame


func _test_button() -> void:
	var button := DateTimePickerButton.new()
	add_child(button)
	var changes: Array[DateTime] = []
	var closed: Array[DateTime] = []
	button.value_changed.connect(func(value: DateTime) -> void: changes.append(value))
	button.popup_closed.connect(func() -> void: closed.append(button.value))
	expect_equal(button.placeholder_text, "Pick a date", "DateTimePickerButton: placeholder_text")
	expect_equal(button.text_format, "", "DateTimePickerButton: text_format")
	_expect_shared_properties(button)
	button.offset_minutes = DateTime.UTC
	button.text_format = "d MMM, HH:mm"
	expect_equal(button.text, "24 Dec, 17:30", "DateTimePickerButton: text")
	expect_equal(changes.size(), 0, "REQ-26: the button reports nothing for changes by the script")
	button.get_popup().popup()
	_press_now(button.get_picker())
	var picked: DateTime = button.get_picker().value
	button.get_popup().hide()
	await get_tree().process_frame
	expect_equal(changes, [picked], "REQ-26: the button reports a change by the player")
	expect_equal(closed, [picked], "DateTimePickerButton: popup_closed comes once")
	button.queue_free()


func _test_dialog() -> void:
	var dialog := DateTimeDialog.new()
	add_child(dialog)
	var selected: Array[DateTime] = []
	dialog.value_selected.connect(func(value: DateTime) -> void: selected.append(value))
	expect_equal(dialog.title, "Pick a Date and Time", "DateTimeDialog: title")
	_expect_shared_properties(dialog)
	var next_day := _event() + TimeSpan.from_days(1)
	dialog.popup_centered()
	dialog.get_picker().value = next_day
	expect_equal(dialog.value, _event(), "REQ-26: value keeps the old date until OK")
	dialog.get_cancel_button().pressed.emit()
	await get_tree().process_frame
	expect_equal(selected.size(), 0, "REQ-26: Cancel reports nothing")
	expect_equal(dialog.get_picker().value, _event(), "REQ-26: Cancel brings the calendar back")
	dialog.popup_centered()
	dialog.get_picker().value = next_day
	dialog.get_ok_button().pressed.emit()
	await get_tree().process_frame
	expect_equal(selected, [next_day], "REQ-26: OK reports the date once")
	expect_equal(dialog.value, next_day, "REQ-26: value after OK")
	expect(not dialog.visible, "REQ-26: OK closes the dialog")
	dialog.queue_free()


## For the table of CONCEPT #995: 10,000 local texts of format() and of Time.
func _measure() -> void:
	var date := _event()
	var start: int = Time.get_ticks_usec()
	for i: int in 10000:
		date.format("yyyy-MM-dd'T'HH:mm:ss")
	var format_usec: int = Time.get_ticks_usec() - start
	start = Time.get_ticks_usec()
	for i: int in 10000:
		Time.get_datetime_string_from_unix_time(EVENT_UNIX)
	var time_usec: int = Time.get_ticks_usec() - start
	print("MEASURE GDScript, 10000 calls: format() %d us, Time.get_datetime_string_from_unix_time() %d us" % [format_usec, time_usec])
