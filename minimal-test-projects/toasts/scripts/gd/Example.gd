extends Node
## Minimal example of Toasts: opens the farm of the wiki guide. Each button is a step of the guide, M closes all messages.
## With a window the farm stays open. Headless it presses the buttons itself and quits. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Toasts

const CARROTS: Array[int] = [0, 1, 4, 9, 13, 14, 20, 27, 28, 33]

var _thread: Thread


func _ready() -> void:
	_plant_field()
	# 7. Choose what a click does: the button of the game
	var key := InputEventKey.new()
	key.keycode = KEY_M
	InputMap.add_action(&"close_messages")
	InputMap.action_add_event(&"close_messages", key)
	# 9. Show achievements in the same queue: the popup of the scene has Show As Toast on
	var green_thumb := Achievement.new()
	green_thumb.id = &"green_thumb"
	green_thumb.display_name = "Green Thumb"
	green_thumb.description = "Harvest 100 plants"
	green_thumb.icon = preload("res://toasts/ui/trophy.svg")
	var achievements := Achievements.new()
	achievements.id = &"farm"
	achievements.entries = [green_thumb]
	AchievementsServer.add_achievements(achievements)
	if DisplayServer.get_name() == "headless":
		_play()


func _exit_tree() -> void:
	if _thread:
		_thread.wait_to_finish()


func _plant_field() -> void:
	for i: int in 36:
		var plot := ColorRect.new()
		plot.color = Color("6b5036")
		plot.custom_minimum_size = Vector2(58, 57)
		$Farm/Ground/Field.add_child(plot)
		if CARROTS.has(i):
			var leaf := ColorRect.new()
			leaf.color = Color("5f9a4a")
			leaf.position = Vector2(26, 15)
			leaf.size = Vector2(6, 9)
			plot.add_child(leaf)
			var carrot := TextureRect.new()
			carrot.texture = preload("res://toasts/ui/carrot.svg")
			carrot.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			carrot.position = Vector2(21, 22)
			carrot.size = Vector2(16, 16)
			plot.add_child(carrot)


# 5. The download is played: it takes 3 seconds.
func _on_download_pressed() -> void:
	$Farm/HUD/Right/Download.disabled = true
	$Farm._on_download_started()
	for percent: int in range(0, 101, 5):
		$Farm._on_download_progress(percent)
		await get_tree().create_timer(0.15).timeout
	$Farm._on_download_finished()
	$Farm/HUD/Right/Download.disabled = false


# 8. The list of the farm, in the box of the subtitles
func _on_old_messages_pressed() -> void:
	var texts := PackedStringArray()
	for toast: ToastMessage in $Farm.old_messages.slice(-3):
		texts.append(toast.text)
	$Farm/HUD/Subtitles/Text.text = "Old messages: %s" % ", ".join(texts)


# 12. Without threads, for example in a web export, the level loads on the main thread.
func _on_level_pressed() -> void:
	if OS.has_feature("nothreads"):
		$Farm._load_level()
		return
	if _thread:
		_thread.wait_to_finish()
	_thread = Thread.new()
	_thread.start($Farm._load_level)


func _play() -> void:
	for path: String in ["Left/Save", "Left/Harvest", "Left/Harvest", "Left/Greet", "Left/Storage", "Left/Lost", "Left/Back", "Right/Achievement", "Right/Level", "Right/Download"]:
		get_node("Farm/HUD/%s" % path).pressed.emit()
	await get_tree().create_timer(0.5).timeout
	for toast: ToastMessage in ToastServer.get_shown_toasts():
		print("on the screen: ", toast.title, " ", toast.text, " x", ToastServer.get_repeat_count(toast))
	for toast: ToastMessage in ToastServer.get_waiting_toasts():
		print("waits: ", toast.title, " ", toast.text)
	$Farm/HUD/Right/OwnLook.button_pressed = true
	$Farm/HUD/Right/Closable.button_pressed = false
	$Farm/SlowToasts.button_pressed = true
	print("default duration: ", ToastServer.default_duration.total_seconds, " s")
	$Farm/HUD/Right/Cutscene.pressed.emit()
	print("held: ", ToastServer.paused)
	await get_tree().create_timer(4.0).timeout
	print("held: ", ToastServer.paused)
	var close := InputEventAction.new()
	close.action = &"close_messages"
	close.pressed = true
	Input.parse_input_event(close)
	await get_tree().create_timer(0.2).timeout
	$Farm/HUD/Right/OldMessages.pressed.emit()
	print($Farm/HUD/Subtitles/Text.text)
	get_tree().quit()
