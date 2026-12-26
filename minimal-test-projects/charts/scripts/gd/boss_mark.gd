# boss_mark.gd
extends Control

@onready var chart: AxisChart = get_parent()


func _draw() -> void:
	var place := chart.chart_to_local(42, chart.series[0].sample(42))
	draw_circle(place, 6, Color.RED)  # the boss died after 42 seconds
