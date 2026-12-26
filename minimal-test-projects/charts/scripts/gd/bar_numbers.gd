# bar_numbers.gd
extends Control

@onready var chart: BarChart = get_parent()


func _draw() -> void:
	for series in chart.series:
		for i in series.get_point_count():
			if not is_finite(series.values[i]):
				continue  # a gap has no bar
			var bar := chart.get_bar_rect(series, i)
			var font := ThemeDB.fallback_font
			var text := str(series.values[i]).trim_suffix(".0")
			var place := Vector2(bar.get_center().x - font.get_string_size(text).x / 2, bar.position.y + font.get_ascent() + 3)
			if chart.series.size() > 1:
				place.y += 12  # below the marker of the series
			draw_string(font, place, text, HORIZONTAL_ALIGNMENT_LEFT, -1, 16, chart.get_theme_color("marker_color"))
