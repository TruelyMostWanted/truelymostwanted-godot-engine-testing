extends "res://scripts/gd/TestNative.gd"
## Checks of the charts, one line per requirement of #1295 with the proof "project", then every public name.
## Then the C++ code of the guide (scripts/gd/TestNative.gd). Without it, the same tests as scripts/cs/Test.cs. Each "ERROR" in the console belongs to a line "expected error": the last check counts them.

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
	_test_every_kind()
	await _test_curve()
	_test_range()
	await _test_labels()
	_test_live()
	_test_exact()
	await _test_gaps()
	_test_places()
	_test_sample()
	await _test_edit()
	_test_bars()
	_test_slices()
	_test_radar_places()
	_test_scenes()
	_test_series()
	_test_chart()
	_test_axis()
	_test_kinds_api()
	await _test_legend()
	_test_platform()
	await _run_native_tests()
	await get_tree().process_frame
	expect_equal(_errors.count, _expected_errors, "no other error in the console")
	OS.remove_logger(_errors)


func _expect_error(action: Callable, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _errors.count
	action.call()
	expect_equal(_errors.count, before + 1, "%s: one error in the console" % message)
	_expected_errors += 1


func _near(actual: float, expected: float, tolerance: float = 0.01) -> bool:
	return absf(actual - expected) <= tolerance


func _series(title: String, values: PackedFloat64Array) -> ChartSeries:
	var series := ChartSeries.new()
	series.title = title
	series.values = values
	return series


func _add(chart: Chart) -> void:
	add_child(chart)
	chart.size = Vector2(600, 300)


# Without grid and labels, the edges of the chart stay where they are for every range.
func _add_plain(chart: AxisChart) -> void:
	for axis: ChartAxis in [chart.x_axis, chart.y_axis]:
		axis.grid_visible = false
		axis.labels_visible = false
	_add(chart)


func _kinds() -> Array[Chart]:
	return [LineChart.new(), LineChartEdit.new(), BarChart.new(), ScatterChart.new(), PieChart.new(), RadarChart.new()]


# Where the chart shows the last point, bar or slice of a series.
func _place(chart: Chart, series: ChartSeries) -> Vector2:
	var last: int = series.values.size() - 1
	if chart is BarChart:
		return (chart as BarChart).get_bar_rect(series, last).get_center()
	if chart is PieChart:
		return (chart as PieChart).get_slice_center(series)
	if chart is RadarChart:
		return (chart as RadarChart).chart_to_local(last, series.values[last])
	return (chart as AxisChart).chart_to_local(last, series.values[last])


func _test_every_kind() -> void:
	for chart: Chart in _kinds():
		_add(chart)
		var series := _series("Anna", [100, 120, 90, 160])
		chart.add_series(series)
		expect_equal(chart.get_series_at_position(_place(chart, series)), series, "REQ-1, REQ-42: %s shows points set in code at once" % chart.get_class())
		expect_equal(chart.get_series_at_position(Vector2(-1000, -1000)), null, "REQ-42: no series beside %s" % chart.get_class())
		chart.free()


func _test_curve() -> void:
	var chart := LineChart.new()
	_add_plain(chart)
	var curve := Curve.new()
	curve.max_domain = 10
	curve.max_value = 100
	curve.add_point(Vector2(0, 0), 0, 0, Curve.TANGENT_LINEAR, Curve.TANGENT_LINEAR)
	curve.add_point(Vector2(10, 100), 0, 0, Curve.TANGENT_LINEAR, Curve.TANGENT_LINEAR)
	var series := _series("Volume", [7, 7])
	series.curve = curve
	chart.add_series(series)
	expect(_near(series.sample(5), 50), "REQ-2: the value comes from the curve")
	var edge: float = chart.chart_to_local(10, 0).x
	var draws: Array[int] = [0]
	chart.draw.connect(func() -> void: draws[0] += 1)
	await get_tree().process_frame
	await get_tree().process_frame
	var before: int = draws[0]
	curve.set_point_value(1, 50)
	await get_tree().process_frame
	await get_tree().process_frame
	expect(draws[0] > before, "REQ-2: the chart draws again after the curve changed")
	expect(_near(series.sample(5), 25), "REQ-2: it follows a changed point")
	curve.max_domain = 20
	expect(chart.chart_to_local(10, 0).x < edge - 100, "REQ-2: an automatic axis follows the domain of the curve")
	series.curve = null
	expect_equal(series.sample(0.5), 7.0, "REQ-2: without the curve, the points show again")
	chart.free()


func _test_range() -> void:
	var chart := LineChart.new()
	_add_plain(chart)
	chart.y_axis.auto_min = false
	chart.y_axis.auto_max = false
	chart.y_axis.max_value = 100
	var series := _series("Money", [20, 30, 40])
	chart.add_series(series)
	var bottom: Vector2 = chart.chart_to_local(0, 0)
	var top: Vector2 = chart.chart_to_local(0, 100)
	var right := Vector2(chart.chart_to_local(2, 0).x, bottom.y)
	chart.y_axis.auto_min = true
	chart.y_axis.auto_max = true
	var low: float = chart.local_to_value(bottom)
	var high: float = chart.local_to_value(top)
	expect(low > 0 and low <= 20.01 and high >= 39.99 and high < 100, "REQ-5: both ends follow the data (%s to %s)" % [low, high])
	chart.y_axis.auto_min = false
	expect(_near(chart.local_to_value(bottom), 0), "REQ-5: a fixed lower end")
	high = chart.local_to_value(top)
	expect(high >= 39.99 and high < 100, "REQ-5: with an upper end that follows the data")
	chart.y_axis.auto_min = true
	chart.y_axis.auto_max = false
	chart.y_axis.max_value = 200
	expect(_near(chart.local_to_value(top), 200), "REQ-5: a fixed upper end")
	expect(chart.local_to_value(bottom) <= 20.01, "REQ-5: with a lower end that follows the data")
	chart.y_axis.auto_max = true
	series.add_value(500)
	expect(chart.local_to_value(top) >= 499.99, "REQ-5: an automatic end grows with new data")
	chart.filled = true
	expect(chart.local_to_value(bottom) <= 0.01, "a filled area always has 0 in its range")
	series.values = [20, 30, 40]
	series.x_values = []
	chart.x_axis.auto_min = false
	chart.x_axis.auto_max = false
	chart.x_axis.min_value = -5
	chart.x_axis.max_value = 10
	expect(_near(chart.local_to_x(bottom), -5) and _near(chart.local_to_x(right), 10), "REQ-5: both ends of the x axis fixed")
	chart.free()


func _test_labels() -> void:
	var chart := LineChart.new()
	_add(chart)
	chart.add_series(_series("Anna", [100, 120, 90, 160]))
	chart.y_axis.suffix = " G"
	expect_equal(chart.get_tooltip(chart.chart_to_local(3, 160)), "Anna: 160 G (3)", "REQ-6: a unit after the value")
	chart.y_axis.prefix = "$"
	expect_equal(chart.get_tooltip(chart.chart_to_local(3, 160)), "Anna: $160 G (3)", "REQ-6: a unit before the value")
	var days: Array[float] = []
	chart.x_axis.tick_step = 1
	chart.x_axis.label_callback = func(day: float) -> String:
		days.append(day)
		return "Day %d" % day
	chart.y_axis.label_callback = func(money: float) -> String: return "%d gold" % money
	await get_tree().process_frame
	await get_tree().process_frame
	expect(days.has(1.0) and days.has(2.0), "REQ-6: the script writes the labels")
	expect_equal(chart.get_tooltip(chart.chart_to_local(3, 160)), "Anna: 160 gold (Day 3)", "REQ-6: its text in the tooltip, without the unit")
	chart.tooltip_text = "Money"
	expect_equal(chart.get_tooltip(chart.chart_to_local(3, 160)), "Money", "an own tooltip_text is shown instead")
	chart.free()


func _test_live() -> void:
	var chart := LineChart.new()
	_add_plain(chart)
	var series := _series("Damage", [0, 1])
	chart.add_series(series)
	var left: Vector2 = chart.chart_to_local(0, 0)
	series.clear_points()
	series.max_point_count = 3
	for i: int in 5:
		series.add_value(i + 1)
	expect_equal(series.values, PackedFloat64Array([3, 4, 5]), "REQ-8: one value per call, the oldest leave")
	expect_equal(series.x_values, PackedFloat64Array([2, 3, 4]), "REQ-8: the others keep their x")
	expect(_near(chart.local_to_x(left), 2), "REQ-8: the chart moves on")
	series.add_point(10, 9)
	expect_equal(series.x_values, PackedFloat64Array([3, 4, 10]), "REQ-8: add_point keeps the limit too")
	series.values = [1, 2, 3, 4, 5]
	expect_equal(series.get_point_count(), 5, "a list set by the script is not cut")
	chart.free()


func _test_exact() -> void:
	var big: float = 9007199254740992.0 # 2^53
	var now: float = floorf(Time.get_unix_time_from_system())
	var series := ChartSeries.new()
	series.add_point(now, big - 1)
	series.add_point(now + 60, big)
	expect_equal(series.x_values, PackedFloat64Array([now, now + 60]), "REQ-9: a time of today goes in and comes out equal")
	expect_equal(series.values, PackedFloat64Array([big - 1, big]), "REQ-9: 2^53 goes in and comes out equal")
	expect(series.sample(now) == big - 1 and series.sample(now + 60) == big, "REQ-9: through sample()")
	var chart := LineChart.new()
	chart.y_axis.auto_min = false
	chart.y_axis.auto_max = false
	chart.y_axis.max_value = big
	_add(chart)
	chart.add_series(series)
	var first: Vector2 = chart.chart_to_local(now, 0)
	var last: Vector2 = chart.chart_to_local(now + 60, 0)
	expect(_near(chart.local_to_x(first), now) and _near(chart.local_to_x(last), now + 60), "REQ-9: through local_to_x()")
	expect(_near(chart.local_to_x((first + last) / 2), now + 30), "REQ-9: half a minute between them")
	chart.free()


func _test_gaps() -> void:
	var series := _series("Sensor", [1, NAN, 3, INF, -INF, 6])
	expect(is_nan(series.sample(1)) and is_nan(series.sample(0.5)) and is_nan(series.sample(3.5)), "REQ-10: NAN and INF are gaps")
	expect_equal([series.sample(0), series.sample(2), series.sample(5)], [1.0, 3.0, 6.0], "REQ-10: the points around them stay")
	var charts: Array[Chart] = _kinds()
	var draws: Array[int] = [0]
	for chart: Chart in charts:
		chart.draw.connect(func() -> void: draws[0] += 1)
		_add(chart)
		chart.add_series(series)
	await get_tree().process_frame
	await get_tree().process_frame
	expect(draws[0] >= charts.size(), "REQ-10: every kind draws with gaps")
	expect_equal(_errors.count, _expected_errors, "REQ-10: a gap is no error")
	for chart: Chart in charts:
		chart.free()
	var pie := PieChart.new()
	_add(pie)
	var iron := _series("Iron", [320, NAN])
	pie.add_series(iron)
	pie.add_series(_series("Wood", [180, INF]))
	expect_equal(pie.get_tooltip(pie.get_slice_center(iron)), "Iron: 320 (64%)", "REQ-10: a gap does not count in a pie")
	pie.free()


func _test_places() -> void:
	var chart := LineChart.new()
	_add(chart)
	chart.add_series(_series("Anna", [100, 120, 90, 160]))
	for corner: Corner in [CORNER_BOTTOM_LEFT, CORNER_BOTTOM_RIGHT, CORNER_TOP_LEFT, CORNER_TOP_RIGHT]:
		chart.coordinate_anchor = corner
		var first: Vector2 = chart.chart_to_local(0, 100)
		var last: Vector2 = chart.chart_to_local(3, 160)
		var from_left: bool = corner == CORNER_BOTTOM_LEFT or corner == CORNER_TOP_LEFT
		var from_bottom: bool = corner == CORNER_BOTTOM_LEFT or corner == CORNER_BOTTOM_RIGHT
		expect((last.x > first.x) == from_left and (last.y < first.y) == from_bottom, "REQ-15: x and values run away from corner %d" % corner)
		expect(_near(chart.local_to_x(last), 3) and _near(chart.local_to_value(last), 160), "REQ-15: from the place back to the value in corner %d" % corner)
	var places: Array[Vector2] = []
	var numbers: Array[float] = []
	_expect_error(func() -> void: places.append(chart.chart_to_local(NAN, 1)), "chart_to_local with NAN")
	_expect_error(func() -> void: places.append(chart.chart_to_local(1, INF)), "chart_to_local with INF")
	_expect_error(func() -> void: numbers.append(chart.local_to_x(Vector2(NAN, 0))), "local_to_x with NAN")
	_expect_error(func() -> void: numbers.append(chart.local_to_value(Vector2(0, INF))), "local_to_value with INF")
	expect_equal(places, [Vector2(), Vector2()], "no place for wrong input")
	expect_equal(numbers, [0.0, 0.0], "no value for wrong input")
	chart.free()


func _test_sample() -> void:
	var series := _series("Anna", [100, 120, 90, 160])
	expect(_near(series.sample(0.5), 110), "REQ-16: between two points")
	expect_equal([series.sample(-5), series.sample(10)], [100.0, 160.0], "REQ-16: before the first and after the last point")
	series.add_value(150)
	series.add_point(7, 210)
	expect(_near(series.sample(5.5), 180), "REQ-16: between uneven points")
	series.line_shape = ChartSeries.LINE_SHAPE_STEPS
	expect_equal([series.sample(0.9), series.sample(1)], [100.0, 120.0], "REQ-16: steps hold the value until the next point")
	series.line_shape = ChartSeries.LINE_SHAPE_CURVED
	expect_equal([series.sample(0), series.sample(1)], [100.0, 120.0], "REQ-16: a curved line goes through its points")
	var between: float = series.sample(1.25)
	expect(between >= 90 and between <= 120, "REQ-16: a curved line stays between its two points")
	expect(is_nan(series.sample(NAN)) and is_nan(ChartSeries.new().sample(0)), "REQ-16: NAN without a place or without points")


func _send_button(position: Vector2, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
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


func _send_key(key: Key) -> void:
	for pressed: bool in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = pressed
		get_viewport().push_input(event, true)


func _test_edit() -> void:
	var chart := LineChartEdit.new()
	chart.y_axis.auto_min = false
	chart.y_axis.auto_max = false
	chart.y_axis.max_value = 20
	chart.x_snap = 1
	chart.value_snap = 1
	_add(chart)
	var start := PackedFloat64Array([5, 8, 12, 9])
	var series := _series("Enemies", start)
	chart.add_series(series)
	await get_tree().process_frame
	var heard: Array[String] = []
	var selected: Array[int] = []
	var old_values: Array[PackedFloat64Array] = []
	var old_x: Array[PackedFloat64Array] = []
	chart.edit_started.connect(func() -> void:
		heard.append("start")
		old_values.append(series.values)
		old_x.append(series.x_values))
	chart.points_edited.connect(func() -> void: heard.append("edit"))
	chart.edit_ended.connect(func(changed: bool) -> void: heard.append("end %s" % changed))
	chart.point_selected.connect(func(index: int) -> void: selected.append(index))

	series.set_point(0, 0, 6)
	series.add_point(4, 7)
	series.remove_point(4)
	series.values = start
	series.x_values = []
	chart.select_point(1)
	expect_equal(chart.get_selected_point(), 1, "select_point")
	chart.select_point(LineChartEdit.NO_POINT)
	await get_tree().process_frame
	expect_equal([heard.size(), selected.size()], [0, 0], "REQ-21: a change by a script is silent")

	_send_button(chart.chart_to_local(1, 8), true)
	_send_motion(chart.chart_to_local(1, 11))
	_send_motion(chart.chart_to_local(1, 14))
	_send_button(chart.chart_to_local(1, 14), false)
	expect_equal(series.values, PackedFloat64Array([5, 14, 12, 9]), "REQ-21: the player moves a point")
	expect_equal([heard.count("start"), heard.count("end true")], [1, 1], "REQ-21: one start and one end")
	expect(heard.size() >= 3 and heard[0] == "start" and heard[1] == "edit" and heard[-1] == "end true", "REQ-21: start, changes, end")
	expect_equal(old_values, [start], "REQ-21: at the start, the series has its old points")
	expect_equal(selected, [1], "point_selected for the point of the player")

	var undo := UndoRedo.new()
	undo.create_action("Change waves")
	undo.add_do_property(series, "values", series.values)
	undo.add_do_property(series, "x_values", series.x_values)
	undo.add_undo_property(series, "values", old_values[0])
	undo.add_undo_property(series, "x_values", old_x[0])
	undo.commit_action()
	heard.clear()
	undo.undo()
	expect_equal(series.values, start, "REQ-19: the script takes the move back later")
	expect_equal(heard.size(), 0, "REQ-19, REQ-21: the undo is silent")
	undo.free()

	chart.grab_focus()
	_send_button(chart.chart_to_local(2, 12), true)
	_send_motion(chart.chart_to_local(2, 3))
	expect_equal(series.sample(2), 3.0, "REQ-19: the point moves")
	_send_key(KEY_ESCAPE)
	_send_button(chart.chart_to_local(2, 3), false)
	expect_equal(series.sample(2), 12.0, "REQ-19: Escape puts the point back before letting go")
	expect_equal([heard.count("start"), heard.count("end false")], [1, 1], "REQ-19, REQ-21: the end says that nothing changed")

	chart.x_snap = 0
	chart.value_snap = 0
	chart.select_point(1)
	heard.clear()
	chart.add_point_after_selected()
	expect_equal([series.sample(1.5), series.get_point_count(), chart.get_selected_point()], [10.0, 5, 2], "add_point_after_selected adds halfway and selects")
	expect(not heard.is_empty() and heard[0] == "start" and heard[-1] == "end true", "REQ-21: a button of the game counts as the player")
	heard.clear()
	chart.remove_selected_point()
	expect_equal([series.get_point_count(), chart.get_selected_point(), selected[-1]], [4, LineChartEdit.NO_POINT, LineChartEdit.NO_POINT], "remove_selected_point")
	expect(not heard.is_empty() and heard[0] == "start" and heard[-1] == "end true", "REQ-21: and tells the game too")

	var locked: Dictionary[String, bool] = {"editable": false, "values_only": true}
	for property: String in locked:
		chart.set(property, locked[property])
		chart.select_point(1)
		heard.clear()
		chart.add_point_after_selected()
		chart.remove_selected_point()
		expect_equal([series.get_point_count(), heard.size()], [4, 0], "%s: no adding and no deleting" % property)
		chart.set(property, not locked[property])
	chart.editable = false
	heard.clear()
	_send_button(chart.chart_to_local(1, 8), true)
	_send_motion(chart.chart_to_local(1, 14))
	_send_button(chart.chart_to_local(1, 14), false)
	expect_equal([series.sample(1), heard.size()], [8.0, 0], "not editable: the player only looks")
	chart.free()


func _test_bars() -> void:
	var line := LineChart.new()
	var bars := BarChart.new()
	_add(line)
	_add(bars)
	var anna := _series("Anna", [120, -40, 65])
	var ben := _series("Ben", [80, 30, 95])
	line.add_series(anna)
	line.add_series(ben)
	bars.series = line.series
	expect_equal(bars.series, line.series, "REQ-27: bars take the series of the line")
	expect_equal(anna.values, PackedFloat64Array([120, -40, 65]), "REQ-27: without changing the data")
	anna.set_point(0, 0, 130)
	expect_equal(line.get_series_at_position(line.chart_to_local(0, 130)), anna, "REQ-27: the line follows the data")

	var first: Rect2 = bars.get_bar_rect(anna, 0)
	var second: Rect2 = bars.get_bar_rect(ben, 0)
	var loss: Rect2 = bars.get_bar_rect(anna, 1)
	var zero: float = bars.chart_to_local(0, 0).y
	expect(_near(first.end.y, zero, 1) and _near(first.position.y, bars.chart_to_local(0, 130).y, 1), "REQ-32: a bar from 0 to its value")
	expect(_near(loss.position.y, zero, 1) and _near(loss.end.y, bars.chart_to_local(1, -40).y, 1), "REQ-32: a bar below 0")
	expect(first.size.x > 0 and first.end.x <= second.position.x + 0.5, "REQ-32: two bars side by side, in the order of series")
	expect(_near((first.position.x + second.end.x) / 2, bars.chart_to_local(0, 0).x, 1), "REQ-32: around their x")
	expect_equal(bars.get_series_at_position(second.get_center()), ben, "REQ-42: the bar under a place")

	bars.stacked = true
	first = bars.get_bar_rect(anna, 0)
	second = bars.get_bar_rect(ben, 0)
	expect(_near(second.position.x, first.position.x, 1) and second.end.y <= first.position.y + 0.5, "REQ-32: stacked, the second bar on the first")
	expect(_near(second.position.y, bars.chart_to_local(0, 210).y, 3), "REQ-32: up to the sum")

	anna.values = [130, NAN, 65]
	expect_equal(bars.get_bar_rect(anna, 1), Rect2(), "REQ-32: a gap has no bar")
	var rects: Array[Rect2] = []
	_expect_error(func() -> void: rects.append(bars.get_bar_rect(null, 0)), "get_bar_rect without a series")
	_expect_error(func() -> void: rects.append(bars.get_bar_rect(ChartSeries.new(), 0)), "get_bar_rect of a foreign series")
	_expect_error(func() -> void: rects.append(bars.get_bar_rect(anna, 3)), "get_bar_rect behind the last value")
	expect_equal(rects, [Rect2(), Rect2(), Rect2()], "no bar for wrong input")
	line.free()
	bars.free()


func _test_slices() -> void:
	var chart := PieChart.new()
	_add(chart)
	var first := _series("First", [1])
	var second := _series("Second", [1])
	var empty := _series("Empty", [])
	chart.add_series(first)
	chart.add_series(second)
	chart.add_series(empty)
	var center: Vector2 = chart.size / 2
	expect(chart.get_slice_center(first).x > center.x and chart.get_slice_center(second).x < center.x, "REQ-42: the middle of a slice, clockwise from the top")
	chart.counterclockwise = true
	expect(chart.get_slice_center(first).x < center.x, "counterclockwise turns the order")
	chart.counterclockwise = false
	chart.start_angle_degrees = 90
	expect(chart.get_slice_center(first).y > center.y and chart.get_slice_center(second).y < center.y, "start_angle_degrees turns the start")
	chart.inner_radius_ratio = 0.6
	expect_equal(chart.get_series_at_position(chart.get_slice_center(first)), first, "REQ-42: the slice under a place in a ring")
	expect_equal(chart.get_series_at_position(center), null, "REQ-42: none in the hole")
	expect(chart.get_slice_center(empty).distance_to(center) < 0.5, "a series without a slice gives the middle of the circle")
	var places: Array[Vector2] = []
	_expect_error(func() -> void: places.append(chart.get_slice_center(null)), "get_slice_center without a series")
	_expect_error(func() -> void: places.append(chart.get_slice_center(ChartSeries.new())), "get_slice_center of a foreign series")
	expect_equal(places, [Vector2(), Vector2()], "no slice for wrong input")
	chart.free()


func _test_radar_places() -> void:
	var chart := RadarChart.new()
	_add(chart)
	chart.axis_titles = ["Strength", "Speed", "Armor", "Magic"]
	chart.value_axis.auto_max = false
	chart.value_axis.max_value = 100
	chart.add_series(_series("Mage", [20, 55, 30, 95]))
	var center: Vector2 = chart.chart_to_local(0, 0)
	var up: Vector2 = chart.chart_to_local(0, 100)
	var right: Vector2 = chart.chart_to_local(1, 100)
	var down: Vector2 = chart.chart_to_local(2, 100)
	var left: Vector2 = chart.chart_to_local(3, 100)
	expect(up.y < center.y and _near(up.x, center.x, 0.5), "REQ-42: the first axis of a radar chart points up")
	expect(right.x > center.x and _near(right.y, center.y, 0.5), "REQ-42: the others follow clockwise")
	expect(down.y > center.y and left.x < center.x, "REQ-42: down and left")
	expect(chart.chart_to_local(2, 0).distance_to(center) < 0.5, "REQ-42: 0 is in the center of every axis")
	var places: Array[Vector2] = []
	_expect_error(func() -> void: places.append(chart.chart_to_local(4, 1)), "an axis that does not exist")
	_expect_error(func() -> void: places.append(chart.chart_to_local(-1, 1)), "an axis below 0")
	_expect_error(func() -> void: places.append(chart.chart_to_local(0, NAN)), "a radar value NAN")
	expect_equal(places, [Vector2(), Vector2(), Vector2()], "no place for wrong input")
	chart.free()


func _test_scenes() -> void:
	var radar: RadarChart = (load("res://scenes/radar.tscn") as PackedScene).instantiate()
	add_child(radar)
	expect_equal(radar.axis_titles, PackedStringArray(["Strength", "Speed", "Armor", "Magic"]), "REQ-40: the names of the axes typed in the inspector")
	expect_equal(radar.series.size(), 2, "REQ-1: the series of the scene")
	expect_equal(radar.get_tooltip(radar.chart_to_local(3, 95)), "Mage: 95 (Magic)", "REQ-40: the chart names the axis")
	radar.free()
	var menu: Node = (load("res://scenes/pie.tscn") as PackedScene).instantiate()
	add_child(menu)
	var pie: PieChart = menu.get_node("Income")
	var names: Array[String] = []
	for slice: ChartSeries in pie.series:
		names.append(slice.title)
	expect_equal(names, ["Iron", "Wood", "Wheat", "Fish"], "REQ-40: the names of the slices typed in the inspector")
	expect_equal(pie.get_tooltip(pie.get_slice_center(pie.series[0])), "Iron: 320 G (39%)", "REQ-1: the pie of the scene")
	expect_equal([pie.inner_radius_ratio, pie.slice_label], [0.6, PieChart.SLICE_LABEL_TITLE], "REQ-1: its settings")
	expect_equal((menu.get_node("Legend") as ChartLegend).chart, pie, "the legend has the chart of the inspector")
	menu.free()


func _test_series() -> void:
	var series := ChartSeries.new()
	expect_equal([series.title, series.values.size(), series.x_values.size(), series.curve], ["", 0, 0, null], "a new series is empty")
	expect_equal([series.automatic_color, series.color, series.line_shape, series.marker, series.max_point_count], [true, Color(1, 1, 1, 1), 0, 0, 0], "its look from the start")
	expect_equal([ChartSeries.LINE_SHAPE_LINEAR, ChartSeries.LINE_SHAPE_CURVED, ChartSeries.LINE_SHAPE_STEPS, ChartSeries.LINE_SHAPE_MAX], [0, 1, 2, 3], "enum LineShape")
	expect_equal([ChartSeries.MARKER_AUTOMATIC, ChartSeries.MARKER_NONE, ChartSeries.MARKER_CIRCLE, ChartSeries.MARKER_SQUARE, ChartSeries.MARKER_TRIANGLE, ChartSeries.MARKER_DIAMOND, ChartSeries.MARKER_MAX], [0, 1, 2, 3, 4, 5, 6], "enum Marker")
	series.color = Color.GOLD
	expect_equal([series.automatic_color, series.color], [false, Color.GOLD], "an own color turns automatic_color off")
	series.automatic_color = true
	expect_equal(series.color, Color(1, 1, 1, 1), "automatic_color makes the color white again")
	series.marker = ChartSeries.MARKER_SQUARE
	series.title = "Anna"
	series.add_point(2, 30)
	series.add_point(0, 10)
	series.add_point(1, 20)
	expect_equal([series.x_values, series.values], [PackedFloat64Array([0, 1, 2]), PackedFloat64Array([10, 20, 30])], "add_point sorts by x")
	series.set_point(0, 5, 50)
	expect_equal([series.x_values, series.values], [PackedFloat64Array([5, 1, 2]), PackedFloat64Array([50, 20, 30])], "set_point changes a place of the list")
	series.remove_point(0)
	expect_equal([series.x_values, series.values], [PackedFloat64Array([1, 2]), PackedFloat64Array([20, 30])], "remove_point keeps the other x")
	_expect_error(func() -> void: series.add_point(NAN, 1), "add_point with NAN as x")
	_expect_error(func() -> void: series.set_point(9, 1, 1), "set_point behind the last point")
	_expect_error(func() -> void: series.set_point(0, INF, 1), "set_point with INF as x")
	_expect_error(func() -> void: series.remove_point(9), "remove_point behind the last point")
	_expect_error(func() -> void: series.max_point_count = -1, "a negative max_point_count")
	_expect_error(func() -> void: series.set("line_shape", 9), "a line shape that does not exist")
	_expect_error(func() -> void: series.set("marker", 9), "a marker that does not exist")
	expect_equal([series.get_point_count(), series.max_point_count, series.line_shape, series.marker], [2, 0, 0, ChartSeries.MARKER_SQUARE], "wrong input changes nothing")
	series.clear_points()
	expect_equal([series.get_point_count(), series.title, series.marker], [0, "Anna", ChartSeries.MARKER_SQUARE], "clear_points keeps the title and the look")


func _test_chart() -> void:
	var chart := LineChart.new()
	_add(chart)
	var all: Array[ChartSeries] = []
	for i: int in 9:
		all.append(_series(str(i), [i]))
		chart.add_series(all[i])
	var colors: Array[Color] = []
	var theme_colors: Array[Color] = []
	for i: int in 9:
		colors.append(chart.get_series_color(all[i]))
		theme_colors.append(chart.get_theme_color("series_%d_color" % (i % 8 + 1)))
	expect_equal(colors, theme_colors, "eight theme colors, the ninth series starts again")
	chart.series.append(ChartSeries.new())
	expect_equal(chart.series.size(), 9, "series gives a copy")
	chart.remove_series(all[0])
	expect_equal([chart.series.size(), chart.get_series_color(all[1])], [8, theme_colors[0]], "remove_series: the colors move up")
	expect_equal(all[0].get_point_count(), 1, "the removed series keeps its data")
	chart.add_theme_color_override("series_1_color", Color.GOLD)
	expect_equal(chart.get_series_color(all[1]), Color.GOLD, "the theme gives the color")
	all[1].color = Color.RED
	expect_equal(chart.get_series_color(all[1]), Color.RED, "an own color wins")
	var shown: Array[Color] = []
	var found: Array[ChartSeries] = []
	_expect_error(func() -> void: chart.add_series(null), "add_series without a series")
	_expect_error(func() -> void: chart.add_series(all[1]), "add_series of a series the chart has")
	_expect_error(func() -> void: chart.remove_series(null), "remove_series without a series")
	_expect_error(func() -> void: chart.remove_series(all[0]), "remove_series of a series the chart does not have")
	_expect_error(func() -> void: shown.append(chart.get_series_color(null)), "get_series_color without a series")
	_expect_error(func() -> void: shown.append(chart.get_series_color(all[0])), "get_series_color of a foreign series")
	_expect_error(func() -> void: found.append(chart.get_series_at_position(Vector2(NAN, 0))), "get_series_at_position with NAN")
	expect_equal(shown, [Color.WHITE, Color.WHITE], "white for wrong input")
	expect_equal([found, chart.series.size()], [[null], 8], "wrong input changes nothing")
	chart.series = [null, all[2], all[2]]
	expect_equal(chart.series.size(), 3, "an empty entry and the same series twice are allowed")
	expect(chart.has_theme_stylebox("panel") and chart.has_theme_font("font") and chart.has_theme_color("font_color"), "theme items of Chart")
	expect(chart.has_theme_color("grid_color") and chart.has_theme_color("axis_color") and chart.has_theme_color("title_color"), "theme colors of AxisChart")
	expect_equal([chart.get_theme_constant("marker_size"), chart.get_theme_constant("grid_separation"), chart.get_theme_constant("fill_opacity"), chart.get_theme_constant("line_width")], [8, 44, 25, 2], "theme constants of LineChart")
	chart.free()


func _test_axis() -> void:
	var chart := LineChart.new()
	var axis: ChartAxis = chart.y_axis
	expect_equal([axis.title, axis.prefix, axis.suffix, axis.tick_step], ["", "", "", 0.0], "the texts of a new axis")
	expect_equal([axis.auto_min, axis.auto_max, axis.min_value, axis.max_value, axis.grid_visible, axis.labels_visible], [true, true, 0.0, 1.0, true, true], "the range of a new axis")
	expect(axis.label_callback.is_null(), "no label_callback from the start")
	expect(chart.x_axis != null and chart.x_axis != axis, "a chart makes its two axes itself")
	chart.x_axis = axis
	expect_equal(chart.x_axis, axis, "two axes may be one")
	chart.x_axis = null
	expect(chart.x_axis != null and chart.x_axis != axis, "null gives a new x axis")
	chart.y_axis = null
	expect(chart.y_axis != null and chart.y_axis != axis, "null gives a new y axis")
	expect_equal(chart.coordinate_anchor, CORNER_BOTTOM_LEFT, "the axes start bottom left")
	_expect_error(func() -> void: chart.set("coordinate_anchor", 9), "a corner that does not exist")
	_expect_error(func() -> void: axis.min_value = NAN, "min_value NAN")
	_expect_error(func() -> void: axis.max_value = INF, "max_value INF")
	_expect_error(func() -> void: axis.tick_step = -1, "a negative tick_step")
	expect_equal([chart.coordinate_anchor, axis.min_value, axis.max_value, axis.tick_step], [CORNER_BOTTOM_LEFT, 0.0, 1.0, 0.0], "wrong input changes nothing")
	chart.free()


func _test_kinds_api() -> void:
	var line := LineChart.new()
	var bars := BarChart.new()
	var points := ScatterChart.new()
	var edit := LineChartEdit.new()
	var pie := PieChart.new()
	var radar := RadarChart.new()
	for chart: Chart in [line, bars, points, edit, pie, radar]:
		_add(chart)
	expect_equal([line.filled, bars.stacked], [false, false], "filled and stacked from the start")
	expect_equal([edit.editable, edit.edited_series, edit.value_snap, edit.values_only, edit.x_snap, edit.get_selected_point()], [true, 0, 0.0, false, 0.0, -1], "LineChartEdit from the start")
	expect_equal(LineChartEdit.NO_POINT, -1, "NO_POINT")
	expect_equal([bars.get_theme_constant("bar_separation"), bars.get_theme_constant("group_separation"), bars.get_theme_constant("bar_max_width"), bars.has_theme_color("marker_color")], [2, 12, 64, true], "theme items of BarChart")
	expect_equal(points.get_theme_constant("marker_opacity"), 70, "theme item of ScatterChart")
	expect_equal([edit.get_theme_constant("grab_size"), edit.has_theme_color("selected_color"), edit.has_theme_stylebox("focus")], [32, true, true], "theme items of LineChartEdit")
	edit.edited_series = 1
	_expect_error(func() -> void: edit.edited_series = -1, "a negative edited_series")
	_expect_error(func() -> void: edit.value_snap = -1, "a negative value_snap")
	_expect_error(func() -> void: edit.x_snap = NAN, "x_snap NAN")
	_expect_error(func() -> void: edit.select_point(99), "select_point behind the last point")
	expect_equal([edit.edited_series, edit.value_snap, edit.x_snap, edit.get_selected_point()], [1, 0.0, 0.0, -1], "wrong input changes nothing")

	expect_equal([pie.counterclockwise, pie.inner_radius_ratio, pie.prefix, pie.suffix, pie.slice_label, pie.start_angle_degrees], [false, 0.0, "", "", PieChart.SLICE_LABEL_PERCENT, 0.0], "PieChart from the start")
	expect_equal([PieChart.SLICE_LABEL_NONE, PieChart.SLICE_LABEL_PERCENT, PieChart.SLICE_LABEL_VALUE, PieChart.SLICE_LABEL_TITLE, PieChart.SLICE_LABEL_MAX], [0, 1, 2, 3, 4], "enum SliceLabel")
	expect_equal([pie.get_theme_constant("slice_separation"), pie.has_theme_color("marker_color"), pie.has_theme_color("empty_color")], [2, true, true], "theme items of PieChart")
	pie.prefix = "$"
	pie.suffix = " G"
	pie.slice_label = PieChart.SLICE_LABEL_VALUE
	var iron := _series("Iron", [320])
	pie.add_series(iron)
	expect_equal(pie.get_tooltip(pie.get_slice_center(iron)), "Iron: $320 G (100%)", "prefix and suffix of a pie")
	pie.inner_radius_ratio = 2
	expect_equal(pie.inner_radius_ratio, 0.95, "a hole is at most 0.95")
	pie.inner_radius_ratio = -1
	expect_equal(pie.inner_radius_ratio, 0.0, "a hole is at least 0")
	pie.start_angle_degrees = 450
	expect_equal(pie.start_angle_degrees, 90.0, "450 degrees are 90")
	pie.start_angle_degrees = -90
	expect_equal(pie.start_angle_degrees, 270.0, "-90 degrees are 270")
	_expect_error(func() -> void: pie.inner_radius_ratio = NAN, "inner_radius_ratio NAN")
	_expect_error(func() -> void: pie.start_angle_degrees = INF, "start_angle_degrees INF")
	_expect_error(func() -> void: pie.set("slice_label", 9), "a slice label that does not exist")
	expect_equal([pie.inner_radius_ratio, pie.start_angle_degrees, pie.slice_label], [0.0, 270.0, PieChart.SLICE_LABEL_VALUE], "wrong input changes nothing")

	expect_equal([radar.axis_titles, radar.filled, radar.value_axis != null], [PackedStringArray(), true, true], "RadarChart from the start")
	expect_equal([radar.get_theme_constant("grid_separation"), radar.get_theme_constant("fill_opacity"), radar.get_theme_constant("line_width")], [46, 25, 2], "theme constants of RadarChart")
	expect(radar.has_theme_color("grid_color") and radar.has_theme_color("axis_color") and radar.has_theme_color("title_color"), "theme colors of RadarChart")
	radar.filled = false
	var range_axis := ChartAxis.new()
	radar.value_axis = range_axis
	expect_equal([radar.filled, radar.value_axis], [false, range_axis], "filled and value_axis")
	radar.value_axis = null
	expect(radar.value_axis != null and radar.value_axis != range_axis, "null gives a new value_axis")
	for chart: Chart in [line, bars, points, edit, pie, radar]:
		chart.free()


func _test_legend() -> void:
	var chart := LineChart.new()
	var legend := ChartLegend.new()
	expect_equal([legend.chart, legend.vertical], [null, false], "ChartLegend from the start")
	expect_equal([legend.get_theme_constant("h_separation"), legend.get_theme_constant("v_separation")], [20, 4], "theme constants of ChartLegend")
	_add(chart)
	add_child(legend)
	var anna := _series("Anna", [1])
	var ben := _series("Ben", [2])
	chart.add_series(anna)
	chart.add_series(ben)
	legend.chart = chart
	expect_equal(legend.chart, chart, "chart")
	await get_tree().process_frame
	var row: Vector2 = legend.get_combined_minimum_size()
	legend.vertical = true
	await get_tree().process_frame
	var column: Vector2 = legend.get_combined_minimum_size()
	expect(row.x > column.x and column.y > row.y, "vertical puts the entries below each other")
	ben.title = ""
	await get_tree().process_frame
	expect(legend.get_combined_minimum_size().y < column.y, "a series without a title has no entry")
	chart.free()
	expect_equal(legend.chart, null, "a deleted chart leaves an empty legend")
	legend.free()


# REQ-25: the same checks in C#. REQ-26: the same checks on every export.
func _test_platform() -> void:
	var platform: String = OS.get_name()
	for type: String in ["LineChart", "LineChartEdit", "BarChart", "ScatterChart", "PieChart", "RadarChart", "ChartLegend", "ChartSeries", "ChartAxis"]:
		expect(ClassDB.can_instantiate(type), "REQ-26: %s on %s" % [type, platform])
	for type: String in ["Chart", "AxisChart"]:
		expect(ClassDB.class_exists(type) and not ClassDB.can_instantiate(type), "%s is abstract" % type)
