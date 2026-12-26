# wave_editor.gd
extends PanelContainer

@onready var chart: LineChartEdit = %WaveChart
var enemies := ChartSeries.new()

# Step 20: the lists before a change.
var undo := UndoRedo.new()
var old_values: PackedFloat64Array
var old_x: PackedFloat64Array


func _ready() -> void:
	# Step 19: let the player change points.
	enemies.values = [5, 8, 12, 9, 18, 22, 14, 30]
	enemies.x_values = [1]
	chart.add_series(enemies)
	chart.x_snap = 1
	chart.value_snap = 1
	chart.y_axis.auto_min = false
	chart.y_axis.auto_max = false
	chart.y_axis.max_value = 40

	# Step 21: make it fit for touch and gamepad.
	chart.add_theme_constant_override("grab_size", 44)
	%Add.pressed.connect(chart.add_point_after_selected)
	%Remove.pressed.connect(chart.remove_selected_point)
	chart.point_selected.connect(func(index: int) -> void:
		%Add.disabled = index == LineChartEdit.NO_POINT
		%Remove.disabled = index == LineChartEdit.NO_POINT)


func get_enemy_count(wave: int) -> int:
	return roundi(enemies.sample(wave))


# Step 20: add undo. The scene connects both signals of the chart.
func _on_wave_chart_edit_started() -> void:
	old_values = enemies.values
	old_x = enemies.x_values


func _on_wave_chart_edit_ended(changed: bool) -> void:
	if not changed:
		return
	undo.create_action("Change waves")
	undo.add_do_property(enemies, "values", enemies.values)
	undo.add_do_property(enemies, "x_values", enemies.x_values)
	undo.add_undo_property(enemies, "values", old_values)
	undo.add_undo_property(enemies, "x_values", old_x)
	undo.commit_action()


func _exit_tree() -> void:
	undo.free()


# Step 22: save the points.
func save_waves() -> void:
	ResourceSaver.save(enemies, "user://charts_waves.tres")


func load_waves() -> void:
	enemies.values = load("user://charts_waves.tres").values
