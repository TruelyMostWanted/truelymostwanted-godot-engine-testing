extends Node2D
## Example of App in the background: the steps of the wiki guide in one scene.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/App-In-Background

var level := 3
var coins := 42
var left_at := 0.0


func _ready() -> void:
	# Steps 3 and 7 before step 1: the name of the signal is printed before the save.
	ApplicationServer.background_entered.connect(on_left)
	ApplicationServer.background_entered.connect(save_game)
	ApplicationServer.background_exited.connect(on_returned)
	ApplicationServer.focus_exited.connect(on_focus_lost)
	ApplicationServer.focus_entered.connect(on_focus_back)
	get_window().minimized.connect(on_minimized)
	get_window().maximized.connect(on_maximized)
	get_window().restored.connect(on_restored)
	$TitleBar/Maximize.pressed.connect(on_maximize_pressed)
	$PauseMenu/Center/Box/Rows/Continue.pressed.connect(on_continue_pressed)
	$PauseMenu/Center/Box/Rows/MainMenu.pressed.connect(on_main_menu_pressed)
	# Only a desktop game in a window of its own can be maximized.
	$TitleBar.visible = OS.has_feature("pc") and not Engine.is_embedded_in_editor()
	print("Level %d started" % level)
	if DisplayServer.get_name() == "headless":
		play_without_window()


# Step 2: closing is not the background, so save here too.
func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST:
		save_game()


# Step 1
func save_game() -> void:
	var file := ConfigFile.new()
	file.set_value("player", "level", level)
	file.set_value("player", "coins", coins)
	file.save("user://savegame.cfg")
	print("Saved: level %d, %d coins" % [level, coins])


# Steps 3, 4 and 7
# No music here: there is no audio file, so only the bus is muted (step 4) and turned down (step 5).
func on_left() -> void:
	print("background_entered")
	left_at = Time.get_unix_time_from_system()
	get_tree().paused = true
	AudioServer.set_bus_mute(0, true)


func on_returned() -> void:
	print("background_exited")
	print("Away for %d seconds" % (Time.get_unix_time_from_system() - left_at))
	$PauseMenu.show()
	AudioServer.set_bus_mute(0, false)


# Step 5
func on_focus_lost() -> void:
	print("focus_exited")
	AudioServer.set_bus_volume_db(0, -12.0)


func on_focus_back() -> void:
	print("focus_entered")
	AudioServer.set_bus_volume_db(0, 0.0)


# Step 6
func on_minimized() -> void:
	print("minimized")


func on_maximized() -> void:
	print("maximized")
	$TitleBar/Maximize.text = "Restore"


func on_restored() -> void:
	print("restored")
	$TitleBar/Maximize.text = "Maximize"


func on_maximize_pressed() -> void:
	var window := get_window()
	window.mode = Window.MODE_WINDOWED if window.mode == Window.MODE_MAXIMIZED else Window.MODE_MAXIMIZED


# Step 8
func friend_comes_online() -> void:
	if not ApplicationServer.is_application_in_background():
		show_hint("A friend is online")


func show_hint(text: String) -> void:
	print("Hint: ", text)


func on_continue_pressed() -> void:
	$PauseMenu.hide()
	get_tree().paused = false
	friend_comes_online()


func on_main_menu_pressed() -> void:
	print("Main Menu")


# Without a window nothing happens by itself: play a click away, leaving and returning.
func play_without_window() -> void:
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_IN)
	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	friend_comes_online() # no hint, nobody would see it
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	$PauseMenu/Center/Box/Rows/Continue.pressed.emit()
	notification(NOTIFICATION_WM_CLOSE_REQUEST)
	get_tree().quit()
