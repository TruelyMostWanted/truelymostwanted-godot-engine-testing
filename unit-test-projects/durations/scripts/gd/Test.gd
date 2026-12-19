extends FeatureTest
## Full API test of Durations (TimeSpan): every method, property and operator. Same tests as scripts/cs/Test.cs.

class Chest:
	var wait_time := TimeSpan.from_hours(1)


func _run_tests() -> void:
	_test_create()
	_test_calculate_and_compare()
	_test_parts()
	_test_totals()
	_test_text()
	_test_format()
	_test_from_text()
	_test_add_and_subtract()
	_test_set_a_part()
	_test_another_object()
	_test_type()
	_test_invalid_input()


func _test_create() -> void:
	expect_equal(TimeSpan().total_microseconds, 0, "TimeSpan() is zero")
	expect_equal(TimeSpan(TimeSpan.from_hours(4)), TimeSpan.from_hours(4), "TimeSpan(from) copies")
	expect_equal(TimeSpan(0, 1, 30, 0, 0), TimeSpan(0, 0, 90, 0, 0), "the constructor adds all units")
	expect_equal(TimeSpan.from_days(1.5), TimeSpan.from_hours(36), "from_days")
	expect_equal(TimeSpan.from_minutes(90), TimeSpan(0, 1, 30, 0, 0), "from_minutes")
	expect_equal(TimeSpan.from_seconds(0.5), TimeSpan.from_milliseconds(500), "from_seconds")
	expect_equal(TimeSpan.from_milliseconds(2.4).total_microseconds, 2400, "from_milliseconds")
	expect_equal(TimeSpan.from_microseconds(2400), TimeSpan.from_milliseconds(2.4), "from_microseconds")


func _test_calculate_and_compare() -> void:
	var hour := TimeSpan.from_hours(1)
	var half := TimeSpan.from_minutes(30)
	expect_equal(hour + half, TimeSpan.from_minutes(90), "1 hour + 30 minutes")
	expect_equal(hour - TimeSpan.from_hours(3), TimeSpan.from_hours(-2), "1 hour - 3 hours")
	expect_equal(-hour, TimeSpan.from_hours(-1), "unary minus")
	expect(half < hour, "30 minutes are shorter")
	expect(half <= hour, "30 minutes are shorter or equal")
	expect(hour > half, "1 hour is longer")
	expect(hour >= hour, "1 hour is longer or equal")
	expect(hour == TimeSpan.from_minutes(60), "60 minutes are 1 hour")
	expect(hour != half, "the lengths differ")
	expect(TimeSpan.from_hours(-2) < TimeSpan(), "a negative duration is less than zero")


func _test_parts() -> void:
	var span := TimeSpan(2, 3, 30, 15, 2.4)
	expect_equal(span.days, 2, "days")
	expect_equal(span.hours, 3, "hours")
	expect_equal(span.minutes, 30, "minutes")
	expect_equal(span.seconds, 15, "seconds")
	expect_equal(span.milliseconds, 2, "milliseconds")
	expect_equal(span.microseconds, 400, "microseconds")
	expect_equal(TimeSpan.from_minutes(-150).minutes, -30, "the parts of a negative duration are negative")


func _test_totals() -> void:
	var span := TimeSpan.from_hours(36)
	expect_equal(span.total_days, 1.5, "total_days")
	expect_equal(span.total_hours, 36.0, "total_hours")
	expect_equal(span.total_minutes, 2160.0, "total_minutes")
	expect_equal(span.total_seconds, 129600.0, "total_seconds")
	expect_equal(span.total_milliseconds, 129600000.0, "total_milliseconds")
	expect_equal(span.total_microseconds, 129600000000, "total_microseconds")


func _test_text() -> void:
	expect_equal(TimeSpan.from_minutes(90).to_text(), "01:30:00", "90 minutes")
	expect_equal(TimeSpan(2, 3, 30, 0, 0).to_text(), "2.03:30:00", "days stand in front")
	expect_equal(TimeSpan.from_milliseconds(2.4).to_text(), "00:00:00.002400", "fractions of a second")
	expect_equal(TimeSpan.from_hours(-2).to_text(), "-02:00:00", "a minus in front")
	expect_equal(str(TimeSpan.from_minutes(90)), "01:30:00", "str() gives the same text")


func _test_format() -> void:
	expect_equal(TimeSpan.from_hours(4).format("hh:mm"), "04:00", "hh:mm")
	expect_equal(TimeSpan.from_hours(4).format("hh\\:mm"), "04:00", "a backslash from C# is allowed")
	expect_equal(TimeSpan.from_seconds(83.456).format("mm:ss.fff"), "01:23.456", "a lap time")
	expect_equal(TimeSpan.from_hours(-2).format("hh:mm"), "-02:00", "a minus in front")
	expect_equal(TimeSpan(0, 3, 5, 0, 0).format("h' h 'mm' min'"), "3 h 05 min", "text in quotes")
	expect_equal(TimeSpan.from_milliseconds(42).format("ss.FFFF"), "00.042", "F drops zeros at the end")


func _test_from_text() -> void:
	expect_equal(TimeSpan.from_text("04:00:00"), TimeSpan.from_hours(4), "4 hours")
	expect_equal(TimeSpan.from_text("2.03:30:00"), TimeSpan(2, 3, 30, 0, 0), "with days")
	expect_equal(TimeSpan.from_text("-02:00:00"), TimeSpan.from_hours(-2), "negative")
	expect_equal(TimeSpan.from_text("00:00:00.5"), TimeSpan.from_milliseconds(500), "a fraction")


func _test_add_and_subtract() -> void:
	var span := TimeSpan()
	span.add_days(1)
	span.add_hours(2)
	span.add_minutes(3)
	span.add_seconds(4)
	span.add_milliseconds(5)
	span.add_microseconds(6)
	expect_equal(span, TimeSpan(1, 2, 3, 4, 5.006), "every add_ method")
	span.subtract_days(1)
	span.subtract_hours(2)
	span.subtract_minutes(3)
	span.subtract_seconds(4)
	span.subtract_milliseconds(5)
	span.subtract_microseconds(6)
	expect_equal(span, TimeSpan(), "every subtract_ method")


func _test_set_a_part() -> void:
	var span := TimeSpan(0, 1, 10, 0, 0)
	span.minutes = 90
	expect_equal(span, TimeSpan.from_minutes(150), "90 minutes carry over")
	span.hours = -1
	expect_equal(span, TimeSpan.from_minutes(-30), "a negative part counts backwards")
	span = TimeSpan()
	span.days = 1
	span.hours = 2
	span.minutes = 3
	span.seconds = 4
	span.milliseconds = 5
	span.microseconds = 6
	expect_equal(span, TimeSpan(1, 2, 3, 4, 5.006), "every part can be set")


func _test_another_object() -> void:
	var chest := Chest.new()
	chest.wait_time.hours = 4
	expect_equal(chest.wait_time, TimeSpan.from_hours(4), "setting a part changes the chest")
	chest.wait_time -= TimeSpan.from_minutes(10)
	expect_equal(chest.wait_time, TimeSpan.from_minutes(230), "-= changes the chest")


func _test_type() -> void:
	var span: Variant = TimeSpan.from_hours(1)
	expect_equal(typeof(span), TYPE_TIME_SPAN, "typeof")
	expect_equal(type_string(typeof(span)), "TimeSpan", "type_string")
	expect(span != null, "a duration is not null")
	expect(not TimeSpan(), "zero counts as false")
	var names := { TimeSpan.from_minutes(60): "hour" }
	expect_equal(names[span], "hour", "the same length is the same key")
	var list: Array[TimeSpan] = [TimeSpan.from_hours(1)]
	expect(span in list, "found in an Array")


## Each line prints one error, and the script goes on.
func _test_invalid_input() -> void:
	var span := TimeSpan.from_hours(4)
	expect_equal(span.format("hh:xx"), "04:00:00", "a wrong format gives the fixed text")
	expect_equal(TimeSpan.from_text("4 hours"), TimeSpan(), "a wrong text gives zero")
	expect_equal(TimeSpan.from_minutes(NAN), TimeSpan(), "NAN gives zero")
	span.add_minutes(-10)
	expect_equal(span, TimeSpan.from_hours(4), "add_ takes only positive numbers")
	span.total_hours = 5
	expect_equal(span, TimeSpan.from_hours(4), "a total is read-only")
	var largest := TimeSpan.from_days(1e9)
	expect_equal(largest.total_microseconds, 9223372036854775807, "too large stays at the largest value")
	expect_equal(TimeSpan.from_days(-1e9).total_microseconds, -9223372036854775807 - 1, "too small stays at the smallest value")
