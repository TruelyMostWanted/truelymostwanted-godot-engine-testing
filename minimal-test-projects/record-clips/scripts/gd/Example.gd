extends VBoxContainer
## Example of Record clips: the jump game records itself, steps 1 to 6 of the wiki guide.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Record-Clips
## Step 1: the action record_clip with the key R is in the Input Map of this project.
## Step 2: the game is in the SubViewport Game/View, so the bar is not in the clip.

# Step 3: show what happens.
@onready var status: Label = $Bar/Status
@onready var show_button: Button = $Bar/Show
@onready var download_button: Button = $Bar/Download
@onready var record_button: Button = $Bar/Record

var clip_path := ""


func _ready() -> void:
	status.text = "Press R to record"
	show_button.hide()
	download_button.hide()
	show_button.pressed.connect(_on_show_pressed)
	download_button.pressed.connect(_on_download_pressed)
	record_button.pressed.connect(_on_record_pressed)
	ClipRecorderServer.state_changed.connect(_on_state_changed)
	ClipRecorderServer.recording_saved.connect(_on_recording_saved)
	ClipRecorderServer.recording_failed.connect(_on_recording_failed)
	# Step 5: show every saved clip.
	ClipRecorderServer.recording_saved.connect(show_clip)
	# As in the mockup: the text of a failed clip is red.
	ClipRecorderServer.recording_failed.connect(_color_failed_text)
	ClipRecorderServer.state_changed.connect(_clear_last_clip)
	# A headless run has no picture, so nothing can be recorded: print how things are and end.
	if DisplayServer.get_name() == "headless":
		print_without_picture()
		get_tree().quit()


# Step 1: record with one key.
func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("record_clip"):
		_on_record_pressed()


func _process(_delta: float) -> void:
	if ClipRecorderServer.is_recording():
		var seconds := int(ClipRecorderServer.get_recording_length())
		status.text = "Recording %d:%02d" % [seconds / 60, seconds % 60]


func _on_record_pressed() -> void:
	if ClipRecorderServer.is_recording():
		ClipRecorderServer.stop_recording()
		return
	show_button.hide()
	download_button.hide()
	# Step 2: only the game. A browser records no SubViewport as WebM, so the web starts the GIF of step 4.
	var error: Error = start_chat_gif() if OS.has_feature("web") else ClipRecorderServer.start_recording($Game/View)
	if error != OK:
		status.text = "No clip possible"


func _on_state_changed(state: ClipRecorderServer.State) -> void:
	record_button.disabled = state == ClipRecorderServer.STATE_SAVING
	record_button.text = "Stop" if state == ClipRecorderServer.STATE_RECORDING else "Record"
	if state == ClipRecorderServer.STATE_SAVING:
		status.text = "Saving clip..."


func _on_recording_saved(path: String) -> void:
	clip_path = path
	status.text = "Clip saved"
	show_button.visible = not OS.has_feature("web")
	download_button.visible = OS.has_feature("web")


func _on_recording_failed(_path: String, error: Error) -> void:
	status.text = "No clip: " + error_string(error)


func _on_show_pressed() -> void:
	OS.shell_show_in_file_manager(ProjectSettings.globalize_path(clip_path))


# Step 4: a small GIF for the chat.
func start_chat_gif() -> Error:
	var chat_gif: ClipRecordingOptions = load("res://record-clips/resources/chat_gif.tres")
	return ClipRecorderServer.start_recording($Game/View, chat_gif)


# Step 5: show the clip in the game.
func show_clip(path: String) -> void:
	if path.get_extension() == "gif":
		$Preview.texture = AnimatedImageTexture.create_from_animated_image(AnimatedImage.load_from_file(path))
	else:
		$Player.stream = load(path)
		$Player.play()


# Step 6: in a web export.
func _on_download_pressed() -> void:
	JavaScriptBridge.download_buffer(FileAccess.get_file_as_bytes(clip_path), clip_path.get_file())


func print_without_picture() -> void:
	print("Ready: ", ClipRecorderServer.get_state() == ClipRecorderServer.STATE_IDLE)
	print("Next clip: ", ClipRecorderServer.make_recording_path(ClipRecordingOptions.FORMAT_WEBM))
	var chat_gif: ClipRecordingOptions = load("res://record-clips/resources/chat_gif.tres")
	print("chat_gif.tres is a GIF: ", chat_gif.format == ClipRecordingOptions.FORMAT_GIF)


func _color_failed_text(_path: String, _error: Error) -> void:
	status.add_theme_color_override("font_color", Color("ff9d9d"))


## A new clip takes the red color and the preview of the last one away.
func _clear_last_clip(state: ClipRecorderServer.State) -> void:
	if state == ClipRecorderServer.STATE_RECORDING:
		status.remove_theme_color_override("font_color")
		$Preview.texture = null
		$Player.stream = null
