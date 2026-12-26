extends Node2D
## Minimal example of Screenshot Overlays: the farm of the wiki guide. F12 saves a picture with the bar of the farm,
## P a clean one, R opens the bug form, O the options. Without a window it takes one picture and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Screenshot-Overlays

const KEYS := { "screenshot": KEY_F12, "photo_mode": KEY_P, "report_problem": KEY_R, "show_options": KEY_O }

var world_seed := 48151623


# Only for this example: all examples share one project, so the settings of the guide are made here, before the options are ready.
func _enter_tree() -> void:
	for action: String in KEYS:
		var key := InputEventKey.new()
		key.keycode = KEYS[action]
		InputMap.add_action(action)
		InputMap.action_add_event(action, key)
	ProjectSettings.set_setting("application/config/version", "1.4.2")
	ScreenshotOverlayServer.enabled = true
	ScreenshotServer.screenshot_saved.connect(_on_screenshot_saved)


func _ready() -> void:
	# 3. Add level and seed
	ScreenshotOverlayServer.line_set("Level", "Forest")
	ScreenshotOverlayServer.line_set("Seed", world_seed)
	# 4. Ask for a value that always changes
	ScreenshotOverlayServer.line_set("Position", get_player_position)
	if DisplayServer.get_name() == "headless":
		_take_picture_without_window()
		return
	# 5. Use a scene of your own
	ScreenshotOverlayServer.scene = preload("res://screenshot-overlays/ui/overlay_farm_gd.tscn")


func _exit_tree() -> void:
	ScreenshotOverlayServer.line_remove("Level")
	ScreenshotOverlayServer.line_remove("Seed")
	# Only for this example: the next one starts without an overlay.
	ScreenshotOverlayServer.line_remove("Position")
	ScreenshotOverlayServer.scene = null
	ScreenshotOverlayServer.enabled = false
	ScreenshotServer.screenshot_saved.disconnect(_on_screenshot_saved)
	ProjectSettings.set_setting("application/config/version", "")
	for action: String in KEYS:
		InputMap.erase_action(action)


# 1. Switch it on
func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("screenshot"):
		ScreenshotServer.take_screenshot()
	elif event.is_action_pressed("photo_mode"):
		take_photo()
	elif event.is_action_pressed("report_problem"):
		$Ui/ReportForm.open()
	elif event.is_action_pressed("show_options"):
		$Ui/Options.visible = not $Ui/Options.visible


func get_player_position() -> Vector2:
	return $Player.global_position.round()


# 6. Save a clean picture
func take_photo() -> void:
	var image := ScreenshotServer.capture_viewport()
	ScreenshotServer.save_screenshot(image)


# Only for this example: there is nothing to capture, so the box is drawn on a picture of its own.
func _take_picture_without_window() -> void:
	var image := Image.create_empty(1280, 720, false, Image.FORMAT_RGB8)
	image.fill(Color.DARK_OLIVE_GREEN)
	ScreenshotOverlayServer.draw_overlay(image)
	ScreenshotServer.save_screenshot(image)
	print(ScreenshotOverlayServer.make_overlay_text())
	get_tree().quit()


func _on_screenshot_saved(path: String, _image: Image) -> void:
	print("Saved ", ProjectSettings.globalize_path(path))
