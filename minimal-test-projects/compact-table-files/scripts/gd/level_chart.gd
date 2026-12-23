class_name LevelChart
extends PanelContainer
## 3. Draw a chart from one column: how many drops have which level. Same as scripts/cs/LevelChart.cs.
## The four states of the mockup: filled, values missing, nothing yet, broken file.

const PATH := "user://drops.parquet"
const BAR_HEIGHT := 138.0
const BAR_COLOR := Color("7fb4e6")

@onready var bars: HBoxContainer = %Bars
@onready var note: VBoxContainer = %Note
@onready var headline: Label = %Headline
@onready var message: Label = %Message
@onready var new_log: Button = %NewLog


func _ready() -> void:
	new_log.pressed.connect(_on_new_log_pressed)


func show_levels() -> void:
	draw_chart([])
	headline.hide()
	new_log.hide()
	var reader := ParquetReader.open(PATH)
	if reader.get_result().get_error() == ERR_FILE_NOT_FOUND or (reader.is_open() and reader.get_record_count() == 0):
		show_note("Your first drop shows up here.", true)
		return
	if not reader.is_open():
		show_error(reader.get_result().get_error_message())
		return
	var missing := reader.get_missing_records("level")
	var levels: PackedInt64Array = reader.read_column_values("level")
	if not reader.get_result().is_ok():
		show_error(reader.get_result().get_error_message())
		return
	for index in missing:
		levels[index] = -1 # so that it is not counted as level 0
	var text := "%s drops" % group_digits(reader.get_record_count())
	if not missing.is_empty():
		text += ", %s without a level" % group_digits(missing.size())
	show_note(text, false)
	draw_chart(levels)


func draw_chart(levels: PackedInt64Array) -> void:
	var counts: Array[int] = []
	for level in levels:
		if level < 1:
			continue
		if level > counts.size():
			counts.resize(level)
		counts[level - 1] += 1
	for column in bars.get_children():
		column.free()
	for index in counts.size():
		var column := VBoxContainer.new()
		column.alignment = BoxContainer.ALIGNMENT_END
		column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		var bar := ColorRect.new()
		bar.color = BAR_COLOR
		bar.custom_minimum_size.y = BAR_HEIGHT * counts[index] / counts.max()
		column.add_child(bar)
		var number := Label.new()
		number.text = str(index + 1)
		number.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		number.modulate.a = 0.73
		number.add_theme_font_size_override("font_size", 13)
		column.add_child(number)
		bars.add_child(column)
	bars.visible = not counts.is_empty()


func show_note(text: String, centered: bool) -> void:
	message.text = text
	message.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER if centered else HORIZONTAL_ALIGNMENT_LEFT
	note.size_flags_vertical = Control.SIZE_EXPAND_FILL if centered else Control.SIZE_SHRINK_END


func show_error(error_message: String) -> void:
	# `Reading "user://drops.parquet": the end of the file is missing.` The player does not need the path.
	var reason := error_message.trim_prefix("Reading \"%s\": " % PATH)
	show_note(reason.left(1).to_upper() + reason.substr(1), true)
	headline.show()
	new_log.show()


func group_digits(number: int) -> String:
	var text := str(number)
	for place in range(text.length() - 3, 0, -3):
		text = text.insert(place, ",")
	return text


func _on_new_log_pressed() -> void:
	DirAccess.remove_absolute(PATH)
	show_levels()
