extends Node
## Minimal example of Toasts: opens the farm of the wiki guide. Each button is a step of the guide, M closes all messages.
## A window that is higher than wide gets the layout of a phone. There, "Steps" shows the buttons.
## With a window the farm stays open. Headless it presses the buttons itself and quits. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Toasts

const CARROTS: Array[int] = [0, 1, 4, 9, 13, 14, 20, 27, 28, 33]
const PHONE_CARROTS: Array[int] = [0, 3, 6, 12]
const PHONE_SIZE := Vector2(360, 680)
const NOTCH_HEIGHT := 22.0  # The places below leave so much room.

# The places on a phone: anchors and offsets, each left, top, right, bottom. Those of the desktop are in the scene.
const PHONE_PLACES: Dictionary[String, Array] = {
	"Ground/Field": [Vector4(0.5, 0, 0.5, 0), Vector4(-157, 295, 157, 478)],
	"HUD/Coins": [Vector4(0, 0, 0.5, 0), Vector4(10, 33, -8, 80)],
	"HUD/Storage": [Vector4(0.5, 0, 1, 0), Vector4(8, 33, -10, 80)],
	"HUD/Toasts": [Vector4(0, 0, 1, 0), Vector4(10, 90, -10, 278)],
	"HUD/FarmToasts": [Vector4(0, 0, 1, 0), Vector4(10, 90, -10, 278)],
	"HUD/Subtitles": [Vector4(0, 1, 1, 1), Vector4(10, -57, -10, -10)],
	"HUD/Left": [Vector4(0, 0, 0.5, 0), Vector4(10, 290, -4, 496)],
	"HUD/Right": [Vector4(0.5, 0, 1, 0), Vector4(4, 290, -10, 531)],
	"HUD/SpeakToasts": [Vector4(0, 0, 0, 0), Vector4(10, 536, 250, 567)],
	"HUD/SlowToasts": [Vector4(0, 0, 0, 0), Vector4(10, 569, 250, 600)],
}

var _desktop_places: Dictionary[String, Array] = {}
var _thread: Thread


func _ready() -> void:
	for path: String in PHONE_PLACES:
		var control: Control = $Farm.get_node(path)
		var anchors := Vector4()
		var offsets := Vector4()
		for side: int in 4:
			anchors[side] = control.get_anchor(side)
			offsets[side] = control.get_offset(side)
		_desktop_places[path] = [anchors, offsets]
	_update_layout()
	get_window().size_changed.connect(_update_layout, CONNECT_DEFERRED)
	if OS.has_feature("mobile"):
		DisplayServer.screen_set_orientation(DisplayServer.SCREEN_SENSOR)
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


# The place of the HUD: between the blocks on the desktop, below them on a phone.
func _update_layout() -> void:
	var window := get_window()
	var window_size := Vector2(window.size)
	var phone := window_size.y > window_size.x
	var factor := minf(window_size.x / PHONE_SIZE.x, window_size.y / PHONE_SIZE.y) if phone else 1.0
	window.content_scale_factor = factor
	var notch := 0.0
	if phone and OS.has_feature("mobile"):
		notch = maxf(DisplayServer.get_display_safe_area().position.y / factor - NOTCH_HEIGHT, 0.0)

	var places := PHONE_PLACES if phone else _desktop_places
	for path: String in places:
		var control: Control = $Farm.get_node(path)
		var anchors: Vector4 = places[path][0]
		var offsets: Vector4 = places[path][1]
		if anchors.y == 0.0:
			offsets += Vector4(0, notch, 0, notch)
		for side: int in 4:
			control.set_anchor_and_offset(side, anchors[side], offsets[side], true)

	var steps: bool = not phone or $Farm/HUD/Steps.button_pressed
	for path: String in ["HUD/Left", "HUD/Right", "HUD/SpeakToasts", "HUD/SlowToasts"]:
		$Farm.get_node(path).visible = steps
	$Farm/Ground/Field.visible = not phone or not steps
	$Farm/HUD/Steps.visible = phone
	$Farm/HUD/Storage.visible = phone
	$Farm/HUD/Map.visible = not phone
	$Farm/HUD/Coins/Text.text = "Coins 340" if phone else "Coins 340\nStorage 92 / 100"
	if phone:
		_plant_field(5, 15, PHONE_CARROTS)
	else:
		_plant_field(9, 36, CARROTS)


func _plant_field(columns: int, count: int, carrots: Array[int]) -> void:
	if $Farm/Ground/Field.get_child_count() == count:
		return
	for plot: Node in $Farm/Ground/Field.get_children():
		plot.free()
	$Farm/Ground/Field.columns = columns
	for i: int in count:
		var plot := ColorRect.new()
		plot.color = Color("6b5036")
		plot.custom_minimum_size = Vector2(58, 57)
		$Farm/Ground/Field.add_child(plot)
		if carrots.has(i):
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
	get_window().size = Vector2i(360, 780)
	await get_tree().create_timer(0.1).timeout
	print("phone: ", $Farm/HUD/Toasts.get_rect(), ", ", $Farm/Ground/Field.get_child_count(), " plots")
	get_window().size = Vector2i(1152, 648)
	await get_tree().create_timer(0.1).timeout
	print("desktop: ", $Farm/HUD/Toasts.get_rect(), ", ", $Farm/Ground/Field.get_child_count(), " plots")
	$Farm/HUD/Right/OwnLook.button_pressed = true
	$Farm/HUD/Right/Closable.button_pressed = false
	$Farm/HUD/SlowToasts.button_pressed = true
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
