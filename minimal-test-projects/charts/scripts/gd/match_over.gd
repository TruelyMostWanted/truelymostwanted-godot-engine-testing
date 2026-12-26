# match_over.gd
extends PanelContainer

@onready var chart: LineChart = %MoneyChart


func show_money(title: String, money: PackedFloat64Array) -> void:
	var line := ChartSeries.new()
	line.title = title
	line.values = money
	chart.add_series(line)
