extends Control
## Minimal example of Charts: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Charts
## A menu opens three scenes as %Page. Each step of the guide is a method and a button, except those of the scripts in the scenes.

const ITEMS = ["Iron", "Wood", "Wheat", "Fish", "Cloth"]

var damage := ChartSeries.new()
var damage_this_second := 0.0


func _ready() -> void:
	damage.max_point_count = 60
	add_gamepad_button(&"ui_accept", JOY_BUTTON_A)
	add_gamepad_button(&"ui_cancel", JOY_BUTTON_B)
	if DisplayServer.get_name() != "headless":
		return
	# Without a window: open every scene, press every button, quit.
	for menu: Callable in [open_match_over, open_heroes, open_wave_editor]:
		menu.call()
		for button: Button in %Steps.get_children():
			print(button.text)
			button.pressed.emit()
			await get_tree().process_frame
	get_tree().quit()


# Step 21: the guide adds both buttons in the Input Map. Here a script does it, so the other examples keep their input map.
func add_gamepad_button(action: StringName, index: JoyButton) -> void:
	var event := InputEventJoypadButton.new()
	event.button_index = index
	event.device = -1  # every gamepad
	InputMap.action_add_event(action, event)


# The fight of step 14: a little damage in every frame.
func _process(_delta: float) -> void:
	damage_this_second += randf_range(0.0, 5.0)


func open_match_over() -> void:
	open(preload("res://charts/scenes/match_over_gd.tscn"), [
		step_01_show_one_line,
		step_02_compare_players,
		step_03_show_bars,
		step_04_stack_bars,
		step_05_fill_the_area,
		step_07_show_a_pie,
		step_08_make_a_ring,
		step_10_set_range_and_titles,
		step_12_steps_and_gaps,
		step_13_say_where_points_are,
		step_15_write_dates,
		step_16_show_a_curve,
		step_17_write_numbers_on_bars,
		step_18_show_a_small_chart,
	])
	# A scene cannot save a function.
	%Page/%TradeChart.x_axis.label_callback = func(x: float) -> String: return ITEMS[int(x)]
	%Page/%IncomeChart.gui_input.connect(_on_income_chart_gui_input)
	%Page/%Close.pressed.connect(close)


func open_heroes() -> void:
	open(preload("res://charts/scenes/heroes_gd.tscn"), [
		step_06_show_single_points,
		step_09_compare_heroes,
		step_11_start_in_another_corner,
		step_15_write_times,
		step_17_mark_the_boss,
		step_14_show_live_data,
	])
	%Page/%DamageChart.x_axis.label_callback = func(seconds: float) -> String:
		return TimeSpan.from_seconds(seconds).format("mm:ss")


func open_wave_editor() -> void:
	open(preload("res://charts/scenes/wave_editor_gd.tscn"), [
		step_19_count_enemies,
		step_20_undo,
		step_20_redo,
		step_22_save,
		step_22_load,
	])


func open(scene: PackedScene, steps: Array[Callable]) -> void:
	close()
	var page := scene.instantiate()
	page.name = "Page"
	%Center.add_child(page)
	page.owner = self
	page.unique_name_in_owner = true
	for step in steps:
		var button := Button.new()
		button.text = step.get_method().capitalize()
		button.pressed.connect(step)
		%Steps.add_child(button)


func close() -> void:
	%SecondTimer.stop()
	for button in %Steps.get_children():
		button.free()
	for page in %Center.get_children():
		%Center.remove_child(page)
		page.queue_free()


# The steps begin with an empty chart, as in the guide.
func empty(chart: AxisChart) -> void:
	chart.series = []
	chart.x_axis = ChartAxis.new()
	chart.y_axis = ChartAxis.new()
	if chart is LineChart:
		(chart as LineChart).filled = false


func step_01_show_one_line() -> void:
	empty(%Page/%MoneyChart)
	%Page.show_money("Anna", [100, 120, 90, 160])


func step_02_compare_players() -> void:
	var chart: LineChart = %Page/%MoneyChart
	empty(chart)
	%Page.show_money("Anna", [100, 120, 90, 160])
	%Page.show_money("Ben", [100, 90, 130, 140])
	%Page/%Legend.chart = chart
	chart.series[0].color = Color.GOLD


func show_trade(title: String, earned: PackedFloat64Array) -> void:
	var bars := ChartSeries.new()
	bars.title = title
	bars.values = earned
	%Page/%TradeChart.add_series(bars)
	%Page/%TradeChart.x_axis.label_callback = func(x: float) -> String: return ITEMS[int(x)]


func step_03_show_bars() -> void:
	empty(%Page/%TradeChart)
	show_trade("Anna", [120, -40, 65])
	%Page/%BarNumbers.queue_redraw()


func step_04_stack_bars() -> void:
	empty(%Page/%TradeChart)
	show_trade("Anna", [120, -40, 65])
	show_trade("Ben", [80, 30, 95])
	%Page/%TradeChart.stacked = true
	%Page/%BarNumbers.queue_redraw()


func step_05_fill_the_area() -> void:
	var chart: LineChart = %Page/%MoneyChart
	chart.filled = true


func show_weapons(title: String, weapons: Array[Vector2i]) -> void:
	var points := ChartSeries.new()
	points.title = title
	for weapon in weapons:
		points.add_point(weapon.x, weapon.y)
	%Page/%WeaponChart.add_series(points)


func step_06_show_single_points() -> void:
	empty(%Page/%WeaponChart)
	show_weapons("Swords", [Vector2i(120, 14), Vector2i(300, 22), Vector2i(310, 35)])
	show_weapons("Bows", [Vector2i(150, 24), Vector2i(420, 31)])


func show_income(income: Dictionary[String, float]) -> void:
	for item in income:
		var slice := ChartSeries.new()
		slice.title = item
		slice.values = [income[item]]
		%Page/%IncomeChart.add_series(slice)
	%Page/%IncomeChart.suffix = " G"


func step_07_show_a_pie() -> void:
	%Page/%IncomeChart.series = []
	%Page/%IncomeChart.inner_radius_ratio = 0.0
	%Page/%Sum.visible = false
	show_income({"Iron": 320.0, "Wood": 180.0, "Wheat": 240.0, "Fish": 90.0})


func _on_income_chart_gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed:
		var slice: ChartSeries = %Page/%IncomeChart.get_series_at_position(event.position)
		if slice:
			print(slice.title)


func step_08_make_a_ring() -> void:
	var sum := 0.0
	for slice: ChartSeries in %Page/%IncomeChart.series:
		sum += slice.values[0]
	%Page/%IncomeChart.inner_radius_ratio = 0.6
	%Page/%Sum.text = "%d G" % sum
	%Page/%Sum.visible = true


func step_09_compare_heroes() -> void:
	%Page/%HeroChart.series = []
	%Page/%HeroChart.axis_titles = ["Strength", "Speed", "Armor", "Magic", "Luck", "Health"]
	%Page/%HeroChart.value_axis.auto_max = false
	%Page/%HeroChart.value_axis.max_value = 100
	show_hero("Mage", [20, 55, 30, 95, 60, 45])
	show_hero("Knight", [90, 40, 85, 10, 50, 80])


func show_hero(title: String, abilities: PackedFloat64Array) -> void:
	var hero := ChartSeries.new()
	hero.title = title
	hero.values = abilities
	%Page/%HeroChart.add_series(hero)


func step_10_set_range_and_titles() -> void:
	var chart: LineChart = %Page/%MoneyChart
	chart.x_axis.title = "Day"
	chart.y_axis.title = "Money"
	chart.y_axis.suffix = " G"
	chart.y_axis.auto_min = false  # starts at min_value, which is 0


func step_11_start_in_another_corner() -> void:
	# The screen shows the four charts of the MOCKUP. The dive takes the place of the ring.
	%Page/Income.visible = false
	%Page/Dive.visible = true
	%Page/%DepthChart.coordinate_anchor = CORNER_TOP_LEFT


# An empty chart with one line, for the steps that change a line.
func new_line() -> ChartSeries:
	empty(%Page/%MoneyChart)
	%Page.show_money("Price", [100, 120, 90, 160])
	return %Page/%MoneyChart.series[0]


func step_12_steps_and_gaps() -> void:
	var line := new_line()
	line.line_shape = ChartSeries.LINE_SHAPE_STEPS
	line.values = [20, 24, 22, NAN, NAN, 30]  # shop closed on two days


func step_13_say_where_points_are() -> void:
	var line := new_line()
	line.x_values = [1]  # 1, 2, 3, 4
	line.add_point(7, 210)


# The scene connects the timer. The limit of 60 points is set in _ready().
func step_14_show_live_data() -> void:
	%Page/%BossMark.visible = false
	empty(%Page/%DamageChart)
	damage.clear_points()
	%Page/%DamageChart.add_series(damage)
	_on_second_timer_timeout()
	%SecondTimer.start()


func _on_second_timer_timeout() -> void:
	damage.add_value(damage_this_second)
	damage_this_second = 0.0


func step_15_write_times() -> void:
	var chart: LineChart = %Page/%DamageChart
	chart.x_axis.tick_step = 30
	chart.x_axis.label_callback = func(seconds: float) -> String:
		return TimeSpan.from_seconds(seconds).format("mm:ss")


func step_15_write_dates() -> void:
	var line := new_line()
	var chart: LineChart = %Page/%MoneyChart
	line.clear_points()
	line.add_point(Time.get_unix_time_from_system() - 3 * 86400, 100)
	line.add_point(Time.get_unix_time_from_system(), 120)
	chart.x_axis.tick_step = 86400
	chart.x_axis.label_callback = func(time: float) -> String:
		return DateTime.from_unix_time(time).format("dd.MM.")


func step_16_show_a_curve() -> void:
	var line := new_line()
	line.curve = preload("res://charts/resources/volume_curve.tres")


func step_17_mark_the_boss() -> void:
	%Page/%BossMark.visible = true


func step_17_write_numbers_on_bars() -> void:
	%Page/%BarNumbers.visible = true
	%Page/%BarNumbers.queue_redraw()


func step_18_show_a_small_chart() -> void:
	var chart: LineChart = %Page/%MoneyChart
	for axis: ChartAxis in [chart.x_axis, chart.y_axis]:
		axis.grid_visible = false
		axis.labels_visible = false


func step_19_count_enemies() -> void:
	print("Enemies in wave 5: ", %Page.get_enemy_count(5))


func step_20_undo() -> void:
	%Page.undo.undo()


func step_20_redo() -> void:
	%Page.undo.redo()


func step_22_save() -> void:
	%Page.save_waves()


func step_22_load() -> void:
	if ResourceLoader.exists("user://charts_waves.tres"):
		%Page.load_waves()
