extends VBoxContainer
## Minimal example of Durations: a chest that opens after 4 hours and a menu for that time, the snippets of the wiki guide in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Durations


# 1. Give the chest a duration
class Chest extends Node:
	@export var wait_time := TimeSpan.from_hours(4)


var chest := Chest.new()
var left := TimeSpan.from_hours(4)

@onready var picker: TimeSpanPicker = $TimeSpanPicker
@onready var button: TimeSpanPickerButton = $TimeSpanPickerButton
@onready var dialog: TimeSpanDialog = $TimeSpanDialog


func _ready() -> void:
	add_child(chest)
	print("Chest: ", chest.wait_time)
	var big_chest := TimeSpan(0, 1, 30, 0, 0)
	print("Big chest: ", big_chest)

	# 2. Count down and compare: see _process()
	await get_tree().process_frame
	await get_tree().process_frame
	print("The countdown runs: ", left < TimeSpan.from_hours(4))
	var lunch := TimeSpan(0, 1, 10, 0, 0)  # 01:10:00
	lunch.minutes = 90                     # 02:30:00
	lunch.hours += 1                       # 03:30:00
	print("Lunch: ", lunch)

	# 3. Change the duration of another node
	chest.wait_time.hours = 4
	chest.wait_time -= TimeSpan.from_minutes(10)
	print("Chest, 10 minutes less: ", chest.wait_time)

	# 4. Show it to the player
	var shown := TimeSpan.from_minutes(90)
	print(shown)                                             # 01:30:00
	print("%d h %d min" % [shown.hours, shown.minutes])      # 1 h 30 min
	print(shown.total_minutes)                               # 90.0
	print(shown.format("hh:mm"))                             # 01:30
	print(TimeSpan(0, 0, 1, 23, 456).format("mm:ss.fff"))    # 01:23.456

	# 5. Save it as text
	var json := JSON.stringify({"wait_time": chest.wait_time.to_text()})
	print(json)
	var data: Dictionary = JSON.parse_string(json)
	chest.wait_time = TimeSpan.from_text(data["wait_time"])

	# 6. Measure a function
	var start := Time.get_ticks_usec()
	load_level()
	var took := TimeSpan.from_microseconds(Time.get_ticks_usec() - start)
	print("Milliseconds: ", took.total_milliseconds)

	# 7. Work with .NET in C#: see Example.cs

	# 8. Let the player set a duration
	picker.min_value = TimeSpan.from_minutes(1)
	picker.max_value = TimeSpan.from_hours(8)
	picker.value = chest.wait_time
	picker.days_visible = false
	picker.seconds_visible = false
	picker.milliseconds_visible = false
	picker.value_changed.connect(func(value: TimeSpan) -> void: chest.wait_time = value)
	picker.focus_first_field()  # for players with a gamepad
	print("Picker: ", picker.value)

	# 9. Save room with a button
	button.value = chest.wait_time
	button.value_changed.connect(func(value: TimeSpan) -> void: chest.wait_time = value)
	button.popup_closed.connect(save_game)  # once, not on every step
	print("Button: ", button.text)
	button.get_popup().popup()  # As a click on the button and one outside.
	button.get_popup().hide()

	# 10. Ask in a dialog
	dialog.value = chest.wait_time
	dialog.value_selected.connect(func(value: TimeSpan) -> void: chest.wait_time = value)
	dialog.popup_centered()
	dialog.get_picker().value = TimeSpan.from_minutes(25)  # As the player.
	dialog.get_ok_button().pressed.emit()
	print("Chest after OK: ", chest.wait_time)
	get_tree().quit()


func _process(delta: float) -> void:
	if left <= TimeSpan():
		return  # The chest is open.
	left.subtract_seconds(delta)


func load_level() -> void:
	OS.delay_usec(2400)


func save_game() -> void:
	print("Saved: ", chest.wait_time)
