extends Node
## Measurements of the stream transitions (#952), five runs each, median. Run it headless with nothing else running:
##   godot --headless --path unit-test-projects/stream-transitions res://scenes/measure_gd.tscn
## The baseline comes from the engine before this feature: the same scene runs there and leaves out the new rows.
## Expected and measured values: the Measurements section of the wiki guide and issue #1337.
## Frame: 200 players, plain, with crossfade_to() and with transition_to() (REQ-24).
## Start: play() of a playlist with 64 tracks, without and with a list of 200 rules (REQ-42).
## Mix: one block of a playlist while no change runs, without and with a list (REQ-42).

const RUNS := 5
const PLAYERS := 200
const FRAMES := 300
const TRACKS := 64
const RULES := 200
const BLOCKS := 1000
const BLOCK_FRAMES := 512
## Longer than one measurement, so every frame is in the middle of the change.
const FADE_SECONDS := 60.0

var _has_transitions: bool = ClassDB.class_exists("AudioStreamTransitions")
var _first := Probe.new()
var _last := Probe.new()
## Row -> one time in microseconds per run.
var _times: Dictionary[String, Array] = {}


## Writes down when its turn in the frame comes. The players come between the first and the last one.
class Probe extends Node:
	var time: int = 0

	func _process(_delta: float) -> void:
		time = Time.get_ticks_usec()


func _ready() -> void:
	_first.process_priority = -1000
	_last.process_priority = 1000
	add_child(_first)
	add_child(_last)
	for _run: int in RUNS:
		await _measure_frames("frame: 200 players", "")
		await _measure_frames("frame: 200 players, crossfade_to", "crossfade_to")
		if _has_transitions:
			await _measure_frames("frame: 200 players, transition_to", "transition_to")
		await _measure_playlist("no list", false)
		if _has_transitions:
			await _measure_playlist("list with 200 rules", true)
	print("| Row | Median (us) | Minimum (us) | Maximum (us) |")
	print("|---|---|---|---|")
	for row: String in _times:
		var sorted: Array = _times[row]
		sorted.sort()
		print("| %s | %.2f | %.2f | %.2f |" % [row, _median(sorted), sorted[0], sorted[-1]])
	get_tree().quit()


func _measure_frames(row: String, change: String) -> void:
	var calm: AudioStreamWAV = _silence(60.0)
	var fight: AudioStreamWAV = _silence(60.0)
	var transition: Resource = _new_transition() if change == "transition_to" else null
	var players: Array[AudioStreamPlayer] = []
	for _i: int in PLAYERS:
		var player := AudioStreamPlayer.new()
		player.stream = calm
		add_child(player)
		player.play()
		players.append(player)
		if change == "crossfade_to":
			player.crossfade_to(fight, FADE_SECONDS, AudioMixerServer.FADE_CURVE_LINEAR)
		elif change == "transition_to":
			player.call("transition_to", fight, transition)
	for _i: int in 10: # The start is not part of the measurement.
		await get_tree().process_frame
	var times: Array = []
	for _i: int in FRAMES:
		await get_tree().process_frame
		times.append(_last.time - _first.time) # Of the frame before.
	times.sort()
	_add_time(row, _median(times))
	for player: AudioStreamPlayer in players:
		player.free()


func _measure_playlist(row: String, with_list: bool) -> void:
	var playlist := AudioStreamPlaylist.new()
	for i: int in TRACKS:
		var track: AudioStreamWAV = _silence(15.0 if i == 0 else 1.0) # No change while the blocks are mixed.
		track.take_over_path(_track_path(i))
		playlist.add_stream(track)
	var player := AudioStreamPlayer.new()
	player.stream = playlist
	if with_list:
		player.set("transitions", _new_list())
	add_child(player)
	var start: int = Time.get_ticks_usec()
	player.play()
	_add_time("start: 64 tracks, " + row, Time.get_ticks_usec() - start)

	# A paused player is not mixed by the server, so this thread can mix the blocks.
	player.stream_paused = true
	await get_tree().create_timer(0.2).timeout
	var playback: AudioStreamPlayback = player.get_stream_playback()
	start = Time.get_ticks_usec()
	for _i: int in BLOCKS:
		playback.mix_audio(1.0, BLOCK_FRAMES)
	_add_time("mix: one block, " + row, float(Time.get_ticks_usec() - start) / BLOCKS)
	if player.get_current_track_index() != 0:
		printerr("The first track ended while the blocks were mixed.")
	player.free()


## The new classes only by name, so that this script also runs on the engine before them.
func _new_transition() -> Resource:
	var transition: Resource = ClassDB.instantiate("AudioStreamTransition")
	transition.set("curve", AudioMixerServer.FADE_CURVE_LINEAR)
	transition.set("fade_out_duration", FADE_SECONDS)
	transition.set("fade_in_duration", FADE_SECONDS)
	return transition


## Each rule names two tracks of the playlist.
func _new_list() -> Resource:
	var list: Resource = ClassDB.instantiate("AudioStreamTransitions")
	var transition: Resource = _new_transition()
	for i: int in RULES:
		var rule: Resource = ClassDB.instantiate("AudioStreamTransitionRule")
		rule.set("from_path", _track_path(i % TRACKS))
		rule.set("to_path", _track_path((i * 7 + 1) % TRACKS))
		rule.set("transition", transition)
		list.call("add_rule", rule)
	return list


func _track_path(index: int) -> String:
	return "res://music/track_%d.wav" % index


func _silence(seconds: float) -> AudioStreamWAV:
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	var data := PackedByteArray()
	data.resize(int(seconds * 44100.0) * 2)
	wav.data = data
	return wav


func _add_time(row: String, time: float) -> void:
	if not _times.has(row):
		_times[row] = []
	_times[row].append(time)


func _median(sorted: Array) -> float:
	@warning_ignore("integer_division")
	return sorted[sorted.size() / 2]
