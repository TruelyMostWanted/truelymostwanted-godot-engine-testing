# bar_numbers.gd
extends Control

@onready var chart: BarChart = get_parent()


func _draw() -> void:
	for series in chart.series:
		for i in series.get_point_count():
			if not is_finite(series.values[i]):
				continue  # a gap has no bar
			var place := chart.get_bar_rect(series, i).get_center()
			draw_string(ThemeDB.fallback_font, place, str(series.values[i]))
