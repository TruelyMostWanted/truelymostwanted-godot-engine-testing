extends Node2D
## The farm of the guide Toasts, steps 2 to 9, 11 and 12. Same as scripts/cs/Farm.cs.
## The buttons of the scene call these methods, see the signals in the Node dock.

# 3. Say more
@export var friend_icon: Texture2D

# 4. Let important messages through
var _lost: ToastMessage

# 5. Change a message while it shows
var _progress: ToastMessage

# 8. Play a sound, keep a list
var old_messages: Array[ToastMessage] = []


func _ready() -> void:
	# 8. Play a sound, keep a list
	ToastServer.toast_shown.connect(_on_toast_shown)
	ToastServer.toast_closed.connect(_on_toast_closed)
	# 11. Let the player decide
	$HUD/SpeakToasts.toggled.connect(AccessibilitySettingsServer.set_speak_toasts)
	$HUD/SlowToasts.toggled.connect(_on_slow_toasts_toggled)


# 2. Send a message
func save() -> void:
	ToastServer.push_text("Game saved", ToastMessage.KIND_SUCCESS)


func harvest() -> void:
	ToastServer.push_text("Carrot harvested")


# 3. Say more
func greet(friend_name: String) -> void:
	var toast := ToastMessage.new()
	toast.text = "%s is online" % friend_name
	toast.icon = friend_icon
	toast.color = Color.ORCHID
	toast.duration = TimeSpan.from_seconds(6)
	ToastServer.push_toast(toast)


func warn_storage() -> void:
	ToastServer.push_toast(preload("res://toasts/resources/storage_full.tres"))


# 4. Let important messages through
func _on_connection_lost() -> void:
	_lost = ToastMessage.new()
	_lost.title = "Connection lost"
	_lost.text = "Trying again..."
	_lost.kind = ToastMessage.KIND_ERROR
	_lost.priority = ToastMessage.PRIORITY_HIGH
	_lost.persistent = true
	ToastServer.push_toast(_lost)


func _on_connection_back() -> void:
	ToastServer.close_toast(_lost)


# 5. Change a message while it shows
func _on_download_started() -> void:
	_progress = ToastServer.push_text("Loading the map")
	_progress.persistent = true


func _on_download_progress(percent: int) -> void:
	_progress.text = "Loading the map, %d %%" % percent


func _on_download_finished() -> void:
	_progress.text = "The map is ready"
	_progress.kind = ToastMessage.KIND_SUCCESS
	_progress.persistent = false


# 6. Hold messages in a cutscene
func play_cutscene() -> void:
	ToastServer.paused = true
	$AnimationPlayer.play(&"intro")
	await $AnimationPlayer.animation_finished
	ToastServer.paused = false


# 7. Choose what a click does
func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed(&"close_messages"):
		ToastServer.close_all_toasts()


# 8. Play a sound, keep a list
func _on_toast_shown(toast: ToastMessage) -> void:
	if toast.kind == ToastMessage.KIND_ERROR:
		$ErrorSound.play()


func _on_toast_closed(toast: ToastMessage, reason: ToastServer.CloseReason) -> void:
	old_messages.append(toast)


# 11. Let the player decide
func _on_slow_toasts_toggled(on: bool) -> void:
	ToastServer.default_duration = TimeSpan.from_seconds(8 if on else 4)


# 12. Send from a thread
func _load_level() -> void:  # runs in a Thread
	var level := load("res://toasts/levels/winter.tscn")
	ToastServer.push_text("The winter level is ready", ToastMessage.KIND_SUCCESS)
