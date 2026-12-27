extends Control
## Minimal example of Specific errors: a crafting menu and a save menu with steps 1 and 3 to 6 of the wiki guide. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Specific-Errors

var recipe_unlocked := false
var wood := 0
var items: Array[String] = []

@onready var craft_failed: PanelContainer = $CraftFailed
@onready var message: Label = $CraftFailed/VBoxContainer/Cause
@onready var craft_close: Button = $CraftFailed/VBoxContainer/Buttons/Close
@onready var save_failed: PanelContainer = $SaveFailed
@onready var save_title: Label = $SaveFailed/VBoxContainer/Title
@onready var save_cause: Label = $SaveFailed/VBoxContainer/Cause
@onready var try_again: Button = $SaveFailed/VBoxContainer/Buttons/TryAgain
@onready var save_close: Button = $SaveFailed/VBoxContainer/Buttons/Close


func _ready() -> void:
	craft_close.pressed.connect(craft_failed.hide)
	save_close.pressed.connect(save_failed.hide)
	try_again.pressed.connect(_on_save_pressed)
	clean_up() # A stopped run leaves its files.
	# 1. Return a fitting error from your own function
	await craft()
	recipe_unlocked = true
	await craft()
	wood = 3
	items.resize(10)
	await craft()
	items.clear()
	await craft()
	# 3. to 5. Saving fails, because the file is protected. "Try again" works, because the protection is gone by then.
	save_game("{}")
	protect_save(true)
	_on_save_pressed()
	protect_save(false)
	await closed(save_failed)
	# 6. Load a save from a newer version
	write_newer_save()
	load_newer_save()
	await closed(save_failed)
	clean_up()
	if DisplayServer.get_name() == "headless":
		get_tree().quit()


func craft() -> void:
	_on_craft_pressed()
	print(message.text)
	await closed(craft_failed)


func craft_item() -> Error:
	if not recipe_unlocked:
		return ERR_LOCKED
	if wood < 3:
		return ERR_NOT_ENOUGH
	if items.size() >= 10:
		return ERR_FULL
	wood -= 3
	items.append("chair")
	return OK


func _on_craft_pressed() -> void:
	craft_failed.show()
	craft_close.grab_focus()
	match craft_item():
		OK:
			message.text = "You made a chair."
			craft_failed.hide()
		ERR_LOCKED:
			message.text = "You do not know this recipe yet."
		ERR_NOT_ENOUGH:
			message.text = "You need 3 wood."
		ERR_FULL:
			message.text = "Your inventory is full."
		var other:
			message.text = "That did not work."
			push_error("Crafting failed: ", error_string(other))


func save_game(text: String) -> Error:
	var file := FileAccess.open("user://save.json", FileAccess.WRITE)
	if file == null:
		return FileAccess.get_open_error()
	file.store_string(text)
	file.flush()
	return file.get_error()


func _on_save_pressed() -> void:
	var error := save_game("{}")
	if error == OK:
		save_failed.hide()
		return
	show_save_failed("The game was not saved", error)
	if error_base(error) == ERR_FILE_CANT_WRITE:
		print("Writing failed.") # Also for a full disk.


func load_newer_save() -> void:
	# The engine prints why loading failed. Here that is expected, so it stays out of the output.
	Engine.print_error_messages = false
	var result := ResourceLoader.load_result("user://save.tres")
	Engine.print_error_messages = true
	if result.error == ERR_TOO_NEW:
		show_save_failed("The game was not loaded", result.error) # The file is fine, do not delete it.


func show_save_failed(title: String, error: Error) -> void:
	save_title.text = title
	save_cause.text = explain(error)
	print(save_cause.text)
	try_again.visible = error != ERR_TOO_NEW # Trying again does not help there.
	save_failed.show()
	if try_again.visible:
		try_again.grab_focus()
	else:
		save_close.grab_focus()


func explain(error: Error) -> String:
	match error:
		ERR_FILE_DISK_FULL:
			return "The disk is full. Free some space and try again."
		ERR_FILE_NO_PERMISSION:
			return "The game may not write to its folder."
		ERR_FILE_ALREADY_IN_USE:
			return "Another program uses the save file. Close it and try again."
		ERR_TOO_NEW:
			return "This save was made with a newer version of the game."
		_:
			push_error("Saving failed: ", error_string(error))
			return "Saving failed."


# Waits until the player closes the panel. Without a window, the button with the focus is pressed instead.
func closed(panel: PanelContainer) -> void:
	if not panel.visible:
		return
	if DisplayServer.get_name() == "headless":
		get_viewport().gui_get_focus_owner().pressed.emit.call_deferred()
	await panel.hidden
	await get_tree().process_frame # A panel shown again from inside its own signal stays empty.


func protect_save(on: bool) -> void:
	if OS.get_name() == "Windows":
		FileAccess.set_read_only_attribute("user://save.json", on)
	elif on:
		FileAccess.set_unix_permissions("user://save.json", FileAccess.UNIX_READ_OWNER)
	else:
		FileAccess.set_unix_permissions("user://save.json", FileAccess.UNIX_READ_OWNER | FileAccess.UNIX_WRITE_OWNER)


func write_newer_save() -> void:
	var file := FileAccess.open("user://save.tres", FileAccess.WRITE)
	file.store_string("[gd_resource type=\"Resource\" format=999]\n\n[resource]\n")


func clean_up() -> void:
	if FileAccess.file_exists("user://save.json"):
		protect_save(false)
		DirAccess.remove_absolute("user://save.json")
	if FileAccess.file_exists("user://save.tres"):
		DirAccess.remove_absolute("user://save.tres")
