extends FeatureTest
## Checks of the C++ code of the guide: the classes of the GDExtension in native/ (build steps: native/README.md).
## Base of scripts/gd/Test.gd, which calls _run_native_tests(); every name has a native prefix so that Test.gd overrides nothing.
## The classes are made by name, so that this file also parses when the extension is not built.

const NATIVE_WAVES_PATH := "user://charts_waves.tres"


func _run_native_tests() -> void:
	if not ClassDB.class_exists(&"MatchOver"):
		print("  SKIP  the C++ classes of the guide: run native/build.ps1 first")
		return
	_native_test_match_over()
	_native_test_lines()
	_native_test_trade()
	_native_test_weapons()
	_native_test_income()
	_native_test_heroes()
	_native_test_live()
	await _native_test_drawing()
	_native_test_waves()


# A menu of a C++ class with its nodes as %Name, in the tree.
func _native_open(type: StringName, nodes: Dictionary[String, Node]) -> Control:
	var menu: Control = ClassDB.instantiate(type)
	menu.size = Vector2(600, 300)
	for node_name in nodes:
		var node: Node = nodes[node_name]
		node.name = node_name
		menu.add_child(node)
		node.owner = menu
		node.unique_name_in_owner = true
	add_child(menu)
	for node: Node in nodes.values():
		if node is Control:
			(node as Control).size = menu.size # the container does it only in the next frame
	return menu


# The series as the GDScript example makes them.
func _native_series(title: String, values: PackedFloat64Array) -> ChartSeries:
	var series := ChartSeries.new()
	series.title = title
	series.values = values
	return series


# As text, because NAN is not equal to NAN.
func _native_text(all_series: Array[ChartSeries]) -> String:
	var parts: Array = []
	for series in all_series:
		parts.append([series.title, series.values, series.x_values, series.color, series.line_shape])
	return var_to_str(parts)


func _native_expect_same(chart: Chart, expected: Array[ChartSeries], message: String) -> void:
	expect_equal(_native_text(chart.series), _native_text(expected), message)


func _native_test_match_over() -> void:
	var chart := LineChart.new()
	var legend := ChartLegend.new()
	var depth := LineChart.new()
	var menu := _native_open(&"MatchOver", { "MoneyChart": chart, "Legend": legend, "DepthChart": depth })
	menu.show_money("Anna", PackedFloat64Array([100, 120, 90, 160]))
	var anna := _native_series("Anna", [100, 120, 90, 160])
	_native_expect_same(chart, [anna], "REQ-1: C++ shows one line")
	expect(chart.get_series_at_position(chart.chart_to_local(3, 160)) == chart.series[0], "REQ-1: the chart shows the points of C++ at once")
	chart.series = []
	menu.compare_players()
	menu.color_first_line()
	anna.color = Color.GOLD
	_native_expect_same(chart, [anna, _native_series("Ben", [100, 90, 130, 140])], "REQ-1: C++ compares two players, one in gold")
	expect(legend.chart == chart, "C++ sets the chart of the legend")
	menu.fill_area()
	expect(chart.filled, "C++ fills the area below a line")
	menu.set_range_and_titles()
	expect_equal([chart.x_axis.title, chart.y_axis.title, chart.y_axis.suffix, chart.y_axis.auto_min], ["Day", "Money", " G", false], "C++ sets the range, the unit and the titles")
	menu.start_at_the_top()
	expect_equal(depth.coordinate_anchor, CORNER_TOP_LEFT, "C++ starts in another corner")
	menu.hide_grid_and_labels()
	for axis: ChartAxis in [chart.x_axis, chart.y_axis]:
		expect_equal([axis.grid_visible, axis.labels_visible], [false, false], "C++ hides the grid and the labels")
	menu.free()


func _native_test_lines() -> void:
	var chart := LineChart.new()
	var menu := _native_open(&"MatchOver", { "MoneyChart": chart })
	menu.show_money("Price", PackedFloat64Array([100, 120, 90, 160]))
	var line: ChartSeries = chart.series[0]
	var expected := _native_series("Price", [100, 120, 90, 160])
	menu.count_from_one(line)
	expected.x_values = [1]
	_native_expect_same(chart, [expected], "REQ-1: C++ counts the places from 1")
	menu.add_uneven_point(line)
	expected.add_point(7, 210)
	_native_expect_same(chart, [expected], "REQ-1: C++ adds a point at its place")
	menu.show_steps_and_gaps(line)
	expected.line_shape = ChartSeries.LINE_SHAPE_STEPS
	expected.values = [20, 24, 22, NAN, NAN, 30]
	_native_expect_same(chart, [expected], "REQ-1: C++ shows steps with a gap")
	menu.show_times()
	expect_equal(chart.x_axis.tick_step, 30.0, "C++ sets a label every 30 seconds")
	expect_equal(chart.x_axis.label_callback.call(90.0), "01:30", "C++ writes seconds as a time")
	line.clear_points()
	var before: float = Time.get_unix_time_from_system()
	menu.show_today(line)
	expect(line.get_point_count() == 1 and line.x_values[0] >= before and line.x_values[0] <= Time.get_unix_time_from_system(), "C++ adds a point at the time of now")
	expect_equal(chart.x_axis.tick_step, 86400.0, "C++ sets a label for every day")
	expect_equal(chart.x_axis.label_callback.call(86400.0), "02.01.", "C++ writes seconds since 1970 as a date")
	menu.show_curve(line)
	expect(line.curve != null and line.curve == load("res://resources/volume_curve.tres"), "C++ shows a Curve")
	menu.free()


func _native_test_trade() -> void:
	var chart := BarChart.new()
	var menu := _native_open(&"MatchOver", { "MoneyChart": LineChart.new(), "TradeChart": chart })
	menu.stack_trade()
	_native_expect_same(chart, [_native_series("Anna", [120, -40, 65]), _native_series("Ben", [80, 30, 95])], "REQ-1: C++ shows bars")
	expect(chart.stacked, "C++ stacks the bars")
	expect_equal(chart.x_axis.label_callback.call(1.0), "Wood", "C++ writes the name of the item under each bar")
	menu.free()


func _native_test_weapons() -> void:
	var chart := ScatterChart.new()
	var menu := _native_open(&"WeaponMenu", { "WeaponChart": chart })
	var swords := _native_series("Swords", [14, 22, 35])
	swords.x_values = [120, 300, 310]
	var bows := _native_series("Bows", [24, 31])
	bows.x_values = [150, 420]
	_native_expect_same(chart, [swords, bows], "REQ-1: C++ shows single points")
	menu.free()


func _native_test_income() -> void:
	var chart := PieChart.new()
	var label := Label.new()
	var menu := _native_open(&"IncomeMenu", { "IncomeChart": chart, "Sum": label })
	_native_expect_same(chart, [_native_series("Iron", [320]), _native_series("Wood", [180]), _native_series("Wheat", [240]), _native_series("Fish", [90])], "REQ-1: C++ shows shares as a pie")
	expect_equal(chart.suffix, " G", "C++ sets the unit of the pie")
	menu.show_sum()
	expect_equal([label.text, chart.inner_radius_ratio], ["830 G", 0.6], "C++ makes a ring with a sum in the middle")
	# Prints "Iron". The console is all it changes, so only an error would show here.
	var click := InputEventMouseButton.new()
	click.pressed = true
	click.position = chart.get_slice_center(chart.series[0])
	menu.on_chart_gui_input(click)
	menu.free()


func _native_test_heroes() -> void:
	var chart := RadarChart.new()
	var menu := _native_open(&"HeroMenu", { "HeroChart": chart })
	_native_expect_same(chart, [_native_series("Mage", [20, 55, 30, 95, 60, 45]), _native_series("Knight", [90, 40, 85, 10, 50, 80])], "REQ-1: C++ compares heroes in a radar chart")
	expect_equal(chart.axis_titles, PackedStringArray(["Strength", "Speed", "Armor", "Magic", "Luck", "Health"]), "C++ names the axes of the radar chart")
	expect_equal([chart.value_axis.auto_max, chart.value_axis.max_value], [false, 100.0], "C++ sets the range of the radar chart")
	menu.free()


func _native_test_live() -> void:
	var chart := LineChart.new()
	var timer := Timer.new()
	var menu := _native_open(&"DamageOverlay", { "DamageChart": chart, "SecondTimer": timer })
	var expected := ChartSeries.new()
	expected.max_point_count = 60
	for second: int in 70:
		menu.add_damage(second)
		timer.timeout.emit()
		expected.add_value(second)
	_native_expect_same(chart, [expected], "REQ-8: C++ adds one value per second, the oldest leave")
	expect_equal(chart.series[0].get_point_count(), 60, "REQ-8: the limit of C++ holds")
	menu.free()


func _native_test_drawing() -> void:
	var line := LineChart.new()
	line.add_series(_native_series("Damage", [10, 40, 20]))
	var bars := BarChart.new()
	bars.add_series(_native_series("Anna", [120, NAN, 65]))
	for entry: Array in [[line, &"BossMark"], [bars, &"BarNumbers"]]:
		var chart: Chart = entry[0]
		var mark: Control = ClassDB.instantiate(entry[1])
		var draws: Array[int] = [0]
		mark.draw.connect(func() -> void: draws[0] += 1)
		chart.add_child(mark)
		add_child(chart)
		chart.size = Vector2(600, 300)
		await get_tree().process_frame
		await get_tree().process_frame
		expect(draws[0] > 0, "%s of C++ draws on the chart" % entry[1])
		chart.free()


func _native_test_waves() -> void:
	var chart := LineChartEdit.new()
	var add := Button.new()
	var remove := Button.new()
	var menu := _native_open(&"WaveEditor", { "WaveChart": chart, "Add": add, "Remove": remove })
	var expected := _native_series("", [5, 8, 12, 9, 18, 22, 14, 30])
	expected.x_values = [1]
	_native_expect_same(chart, [expected], "REQ-1: C++ shows the waves")
	expect_equal([chart.x_snap, chart.value_snap, chart.y_axis.auto_min, chart.y_axis.auto_max, chart.y_axis.max_value], [1.0, 1.0, false, false, 40.0], "C++ sets the steps and the range")
	expect_equal(menu.get_enemy_count(5), 18, "C++ reads the enemies of a wave")
	menu.connect_buttons()
	expect_equal(chart.get_theme_constant("grab_size"), 44, "C++ makes the area around a point larger")
	chart.point_selected.emit(LineChartEdit.NO_POINT)
	expect(add.disabled and remove.disabled, "without a point, both buttons are off")
	chart.point_selected.emit(2)
	expect(not add.disabled and not remove.disabled, "with a point, both buttons are on")
	expect(add.pressed.is_connected(chart.add_point_after_selected), "the button Add adds a point")
	var enemies: ChartSeries = chart.series[0]
	var values: PackedFloat64Array = enemies.values
	chart.select_point(2)
	remove.pressed.emit()
	expect_equal(enemies.values, PackedFloat64Array([5, 8, 9, 18, 22, 14, 30]), "the button Remove deletes the point")
	menu.undo_change()
	expect_equal(enemies.values, values, "C++ takes the change back")
	menu.save_waves()
	enemies.values = [1, 2, 3]
	menu.load_waves()
	expect_equal(enemies.values, values, "C++ saves the points and loads them")
	DirAccess.remove_absolute(NATIVE_WAVES_PATH)
	menu.free()
