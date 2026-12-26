extends Node3D
## Minimal example of Video Commands: the snippets of the wiki guide (steps 2 to 5), in order.
## In a window the TV comes back at the end, so that the remote can be tried.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Commands

@export var scene_end: VideoCommands


func _ready() -> void:
	$TV.track_changed.connect(_show_track)
	_show_track($TV.get_current_track_index(), $TV.get_current_track_stream())
	$Remote/Next.grab_focus(true)

	# 2. Run one command per button
	var commands: Array[VideoCommand] = []
	CSVDeserializer.deserialize_from_file_into("res://video-commands/resources/remote.csv", commands)
	var remote := VideoCommands.new()
	remote.commands = commands
	for pair in [["Restart", &"restart"], ["Back", &"back"], ["Next", &"skip"], ["End", &"end"]]:
		var button: Button = get_node("Remote/" + pair[0])
		button.pressed.connect($TV.execute.bind(remote.find_command(pair[1])))
	for button: Button in $Remote.get_children():
		await get_tree().create_timer(1.0).timeout
		button.pressed.emit()
		await get_tree().create_timer(0.5).timeout
		print("%s: film %d" % [button.name, $TV.get_current_track_index() + 1])

	# 3. Lower the film sound for a voice line
	var voice := VideoCommand.new()
	voice.command = VideoCommand.COMMAND_SET_VOLUME
	voice.volume_db = -12.0
	voice.fade_time = 0.5
	$TV.execute(voice)
	await get_tree().create_timer(1.0).timeout
	print("The film sound is at %.1f dB" % $TV.volume_db)

	# 4. End a cutscene with a list: the AnimationPlayer calls _on_end()
	$TV.stop()
	_show_cutscene(true)
	$Film.play()
	$AnimationPlayer.play("scene")
	await get_tree().create_timer(3.5).timeout
	print("The cutscene shows %s at %.1f dB" % [$Film.stream.resource_path.get_file(), $Film.volume_db])

	# 5. Slow replay
	var slow := VideoCommand.new()
	slow.command = VideoCommand.COMMAND_SET_SPEED
	slow.speed_scale = 0.5
	$Film.execute(slow)
	print("Speed: ", $Film.speed_scale)
	await get_tree().create_timer(1.0).timeout
	slow.speed_scale = 1.0
	$Film.execute(slow)
	print("Speed: ", $Film.speed_scale)

	if DisplayServer.get_name() == "headless":
		get_tree().quit()
		return
	$Film.stop()
	_show_cutscene(false)
	$TV.volume_db = 0.0
	$TV.play()


func _process(_delta: float) -> void:
	$Voice/Volume.value = $Film.volume_db
	$Voice/Decibel.text = "%d dB" % roundi($Film.volume_db)


func _on_end() -> void:
	var error: Error = $Film.execute_commands(scene_end)
	if error != OK:
		push_warning("The cutscene ended with %s." % error_string(error))


func _show_track(index: int, _stream: VideoStream) -> void:
	$Title.text = $TV.stream.get_stream_name(index)
	$Count.text = "%d / %d" % [index + 1, $TV.stream.streams.size()]


func _show_cutscene(shown: bool) -> void:
	$Remote.visible = not shown
	$Voice.visible = shown
	$Caption.visible = shown
	if shown:
		$Title.text = "Ending"
		$Count.text = "1 / 1"
