extends VBoxContainer
## Minimal example of Audio Playlist Navigation: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Playlist-Navigation
## Step 1 is the scene: Music plays resources/radio.tres. With a window the radio stays open.

# Step 2: go forward and back.
@onready var music: AudioStreamPlayer = $Music
@onready var songs := music.stream as AudioStreamPlaylist

func _ready() -> void:
	$Buttons/Next.pressed.connect(func() -> void: music.play_next_track())
	$Buttons/Previous.pressed.connect(func() -> void: music.play_previous_track())
	$Buttons/Restart.pressed.connect(func() -> void: music.restart_track())
	$Buttons/Finish.pressed.connect(func() -> void: music.finish_track())
	music.track_changed.connect(_on_track_changed)
	music.position_changed.connect(func(position: float) -> void: $Progress.value = position)
	fill_songs()

	# Without a window: press Next, click a song, switch all radios, then quit.
	if DisplayServer.get_name() == "headless":
		await music.track_changed
		print("Playing: ", $Title.text)
		$Buttons/Next.pressed.emit()
		await music.track_changed
		print("After Next: ", $Title.text)
		$Songs.item_selected.emit(3)
		await music.track_changed
		print("After the click: ", $Title.text)
		_on_station_switched()
		get_tree().quit()

func _on_track_changed(index: int, _stream: AudioStream) -> void:
	$Title.text = songs.get_stream_name(index)
	$Songs.select(index)
	$Progress.max_value = songs.get_stream_length(index)
	$Progress.value = 0.0

# Step 3: let the player choose a song.
func fill_songs() -> void:
	for i in songs.streams.size():
		$Songs.add_item(songs.get_stream_name(i))
	$Songs.item_selected.connect(func(index: int) -> void: music.play_track(index))

# Step 6: reach all radios at once.
func _on_station_switched() -> void:
	AudioStreamPlayerServer.play_next_track("*/Radio")
