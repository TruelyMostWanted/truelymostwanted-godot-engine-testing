extends Node2D
## Minimal example of Stream Transitions: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Stream-Transitions
## Step 8, music across scenes, comes with #927.

const RES := "res://stream-transitions/resources/"
const LIST_SETTING := "audio/transitions/default_list"

@export var music: AudioStreamPlayer
@export var calm: AudioStream
@export var fight: AudioStream
@export var victory: AudioStream
@export var news: AudioStream
@export var to_fight: AudioStreamTransition
@export var to_calm: AudioStreamTransition


func _ready() -> void:
	# 1. Make the files.
	print("To fight: %.1f s out, %.1f s in" % [to_fight.fade_out_duration, to_fight.fade_in_duration])
	print("To calm: %.1f s out, then %.1f s in" % [to_calm.fade_out_duration, to_calm.fade_in_duration])

	# 2. Start the fight music (the player walks into the arena and out again).
	$Arena.body_entered.connect(_on_body_entered)
	$Arena.body_exited.connect(_on_body_exited)
	music.stream = calm
	music.play()
	$Player.position = $Arena.position
	await $Arena.body_entered
	print("In the arena: ", music.stream.resource_path.get_file())
	await music.fade_finished
	$Player.position = Vector2.ZERO
	await music.fade_finished
	print("Outside again: ", music.stream.resource_path.get_file())

	# 3. Let the first drum hit through.
	var drum_hit: AudioStreamTransition = to_fight.duplicate()
	drum_hit.mode = AudioStreamTransition.MODE_FADE_OUT_IN
	drum_hit.fade_in_duration = 0.0
	music.transition_to(fight, drum_hit)
	await music.fade_finished
	print("Drum hit: ", music.stream.resource_path.get_file())

	# 4. Change without a file.
	music.transition_to(calm)
	print("Crossfade without a file: ", music.is_fading())
	_on_boss_defeated()
	print("Boss defeated: ", music.stream.resource_path.get_file())

	# 5. One list for the whole game (all guides share one project, so the script sets it instead of the Project Settings).
	var old_list: String = ProjectSettings.get_setting(LIST_SETTING)
	ProjectSettings.set_setting(LIST_SETTING, RES + "transitions.tres")
	music.transition_to(calm) # Finds the rule from any stream to calm.
	await music.fade_finished
	music.transition_to(fight) # Finds the rule from calm to fight.
	await music.fade_finished
	print("With the list: ", music.stream.resource_path.get_file())
	$Radio.transitions = load(RES + "radio_transitions.tres")

	# 6. Let the songs of a playlist flow into each other.
	var playlist := AudioStreamPlaylist.new()
	playlist.add_stream(load(RES + "forest.ogg"))
	playlist.add_stream(load(RES + "river.ogg"))
	music.track_changed.connect(_on_track_changed)
	music.stream = playlist
	# The default transition of the list. Start 2 s before its crossfade, so that the example is short.
	var gentle: AudioStreamTransition = load(RES + "gentle.tres")
	var start_at: float = playlist.get_stream_length(0) - gentle.fade_out_duration - 2.0
	music.play(start_at)
	await music.track_changed
	var started: int = Time.get_ticks_msec()
	await music.track_changed
	var next_at: float = start_at + (Time.get_ticks_msec() - started) / 1000.0
	print("The next song started at %.1f s of %.1f s" % [next_at, playlist.get_stream_length(0)])
	await get_tree().create_timer(gentle.fade_in_duration).timeout # Hear the whole crossfade.

	# 7. Know when it is done.
	music.stream_changed.connect(_on_stream_changed)
	music.fade_finished.connect(_on_fade_finished)
	music.transition_to(calm)
	await music.fade_finished

	# 9. Change a sound at a place.
	$Radio.stream = victory
	$Radio.play()
	$Radio.transition_to(news, to_calm)
	await $Radio.stream_changed
	print("Radio: ", $Radio.stream.resource_path.get_file())

	# 10. Pause and stop.
	get_tree().paused = true
	# The music stops with the next mix of the audio server. A timer alone can end before it, if a frame was slow.
	var paused_at: int = Time.get_ticks_usec()
	while AudioServer.get_time_since_last_mix() > (Time.get_ticks_usec() - paused_at) / 1000000.0:
		await get_tree().process_frame
	await get_tree().create_timer(0.1).timeout
	var position_in_pause: float = music.get_playback_position()
	await get_tree().create_timer(0.3).timeout
	print("Stands still in a pause: ", music.get_playback_position() == position_in_pause)
	get_tree().paused = false
	$Radio.stop()
	music.fade_out(0.5)
	await music.fade_finished
	print("Playing: ", music.playing, ", radio: ", $Radio.playing)

	ProjectSettings.set_setting(LIST_SETTING, old_list)
	print("List of the project as before: ", ProjectSettings.get_setting(LIST_SETTING) == old_list)
	get_tree().quit()


func _on_body_entered(_body: Node2D) -> void:
	music.transition_to(fight, to_fight)


func _on_body_exited(_body: Node2D) -> void:
	music.transition_to(calm, to_calm)


func _on_boss_defeated() -> void:
	var cut := AudioStreamTransition.new()
	cut.mode = AudioStreamTransition.MODE_CUT
	music.transition_to(victory, cut)


func _on_track_changed(_index: int, stream: AudioStream) -> void:
	$NowPlaying.text = stream.resource_path.get_file()
	print("Now playing: ", $NowPlaying.text)


func _on_stream_changed(stream: AudioStream) -> void:
	$NowPlaying.text = stream.resource_path.get_file()
	print("Now playing: ", $NowPlaying.text)


func _on_fade_finished() -> void:
	$Gate.hide()
	print("Gate open")
