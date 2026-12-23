extends VBoxContainer
## Menu of the guild event, steps 8 to 11 of the guide Dates and Times: picker, button and dialog.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Dates-And-Times

# 8. Let the player pick a date
@onready var picker: DateTimePicker = $DateTimePicker
@onready var start_button: DateTimePickerButton = $StartButton
@onready var birthday_button: DateTimePickerButton = $BirthdayButton
@onready var dialog: DateTimeDialog = $DateTimeDialog
@onready var event: GuildEvent = $GuildEvent
@onready var label: Label = $Label


func _ready() -> void:
	# 8. Let the player pick a date
	picker.min_value = DateTime.now()
	picker.value = event.starts_at
	picker.value_changed.connect(func(value: DateTime) -> void: event.starts_at = value)
	picker.focus_first_field()  # for players with a gamepad
	print("Picker: ", picker.value)

	# 9. Save room with a button
	start_button.text_format = "d MMM, HH:mm"  # 24 Dec, 18:30
	start_button.value = event.starts_at
	start_button.value_changed.connect(func(value: DateTime) -> void: event.starts_at = value)
	start_button.popup_closed.connect(save_game)  # once, not on every step
	print("Button: ", start_button.text)
	start_button.get_popup().popup()  # As a click on the button and one outside.
	start_button.get_popup().hide()

	# 10. Ask in a dialog
	dialog.value = event.starts_at
	dialog.value_selected.connect(func(value: DateTime) -> void: event.starts_at = value)
	dialog.popup_centered()
	dialog.get_picker().value = DateTime(2026, 12, 31, 20, 0, 0)  # As the player.
	dialog.get_ok_button().pressed.emit()
	print("Event after OK: ", event.starts_at)

	# 11. Ask for a birthday
	birthday_button.time_visible = false
	birthday_button.clear_button_visible = true
	birthday_button.offset_minutes = DateTime.UTC
	birthday_button.placeholder_text = "Your birthday"
	show_birthday(DateTime())
	print(label.text)
	show_birthday(DateTime.from_parts(2000, 12, 24, 0, 0, 0, DateTime.UTC))
	print(label.text)


# 9. Save room with a button
func save_game() -> void:
	print("Saved: ", event.starts_at)


# 11. Ask for a birthday
func show_birthday(birthday: DateTime) -> void:
	label.text = "Unknown" if birthday.is_empty() else birthday.format("d MMMM", DateTime.UTC)
