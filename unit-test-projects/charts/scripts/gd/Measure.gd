extends Node
## Measurement of the charts for #937: one redraw of a chart 600 px wide, the median of 100 frames per row (REQ-24, REQ-43).
## Run it in a window, not by run-checks.ps1: godot --path unit-test-projects/charts res://scenes/measure_gd.tscn
## Expected values: the tables of #1295. Above 10 % they count as accepted, above 15 % as red (exit code 1).

const FRAMES: int = 100
const SIZE := Vector2(600, 300)
const LINE_MS: float = 0.25

var _before := Control.new()
var _after := Control.new()
var _from: int = 0
var _to: int = 0
var _red: bool = false


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		print("Charts measurement: needs a window, nothing measured")
		get_tree().quit()
		return
	seed(937)
	add_child(_before)
	add_child(_after)
	_before.draw.connect(func() -> void: _from = Time.get_ticks_usec())
	_after.draw.connect(func() -> void: _to = Time.get_ticks_usec())
	print("Charts measurement on %s, engine %s" % [OS.get_processor_name(), Engine.get_version_info().string])
	print("| Case | Expected | Measured | Result |")
	print("|---|---|---|---|")
	await _measure_line()
	await _measure_points()
	get_tree().quit(1 if _red else 0)


func _measure_line() -> void:
	var values: PackedFloat64Array = _random(1200)
	var points := PackedVector2Array()
	for i: int in values.size():
		points.append(Vector2(i * SIZE.x / values.size(), values[i] * SIZE.y))
	var native := Control.new()
	native.draw.connect(func() -> void: native.draw_polyline(points, Color.WHITE, 2.0))
	add_child(native)
	var baseline: float = await _median(native)
	_row("draw_polyline(), 1,200 points (baseline)", "0.16 ms", "%.3f ms" % baseline)
	native.free()

	var series := ChartSeries.new()
	series.values = values
	var chart := LineChart.new()
	_add_chart(chart, series)
	_line_row("line of 1,200 points", await _median(chart))
	series.values = _random(100000)
	var unchanged: float = await _median(chart)
	_line_row("line of 100,000 points", unchanged)
	var changed: float = await _median(chart, func() -> void: series.set_point(0, 0, randf()))
	_row("preparing 100,000 points once after a change", "baseline first", "%.3f ms" % (changed - unchanged))

	var draws: Array[int] = [0]
	chart.draw.connect(func() -> void: draws[0] += 1)
	for i: int in 100:
		series.add_value(randf())
	await get_tree().process_frame
	await get_tree().process_frame
	_red = _red or draws[0] != 1
	_row("redraws after 100 add_value() in one frame", "1", str(draws[0]), "met" if draws[0] == 1 else "red")
	chart.free()


func _measure_points() -> void:
	var x: PackedFloat64Array = _random(10000)
	var values: PackedFloat64Array = _random(10000)
	var native := Control.new()
	native.draw.connect(func() -> void:
		for i: int in values.size():
			native.draw_circle(Vector2(x[i] * SIZE.x, values[i] * SIZE.y), 4.0, Color.WHITE))
	add_child(native)
	var baseline: float = await _median(native)
	_row("one draw_circle() per point, 10,000 (baseline)", "13.8 ms", "%.3f ms" % baseline)
	native.free()

	var series := ChartSeries.new()
	series.values = values
	series.x_values = x
	var chart := ScatterChart.new()
	_add_chart(chart, series)
	var measured: float = await _median(chart)
	_red = _red or measured >= baseline
	_row("10,000 single points", "below %.3f ms" % baseline, "%.3f ms" % measured, "met" if measured < baseline else "red")
	chart.free()


func _random(count: int) -> PackedFloat64Array:
	var numbers := PackedFloat64Array()
	for i: int in count:
		numbers.append(randf())
	return numbers


# Without grid and labels, the redraw is the data.
func _add_chart(chart: AxisChart, series: ChartSeries) -> void:
	for axis: ChartAxis in [chart.x_axis, chart.y_axis]:
		axis.grid_visible = false
		axis.labels_visible = false
	chart.add_series(series)
	add_child(chart)
	chart.size = SIZE


# Milliseconds of one redraw of the item, with the change before it. Redraws run in the order they are queued,
# so the item draws between the two markers.
func _median(item: Control, change: Callable = Callable()) -> float:
	var times: Array[int] = []
	# Redraws still queued from adding the nodes would run out of order.
	await get_tree().process_frame
	await get_tree().process_frame
	for i: int in FRAMES:
		_before.queue_redraw()
		var start: int = Time.get_ticks_usec()
		if change.is_valid():
			change.call()
		var spent: int = Time.get_ticks_usec() - start
		item.queue_redraw()
		_after.queue_redraw()
		await _after.draw
		times.append(spent + _to - _from)
		# Inside its draw signal an item cannot be queued again.
		await get_tree().process_frame
	times.sort()
	return times[FRAMES / 2] / 1000.0


func _line_row(label: String, measured: float) -> void:
	var result: String = "met" if measured <= LINE_MS * 1.1 else "accepted" if measured <= LINE_MS * 1.15 else "red"
	_red = _red or result == "red"
	_row(label, "%.1f ms or less" % LINE_MS, "%.3f ms" % measured, result)


func _row(label: String, expected: String, measured: String, result: String = "") -> void:
	print("| %s | %s | %s | %s |" % [label, expected, measured, result])
