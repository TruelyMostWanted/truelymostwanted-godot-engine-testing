extends SceneTree
## Measurements of moving through a playlist (#1577, REQ-25, "Measurement" of #1580), five runs each, median.
## The baseline comes from the engine before this feature: the same script runs there and leaves out the new rows.
##
## Run with nothing else running (headless, dummy audio driver, from the repository folder of the test project):
##   godot --headless --audio-driver Dummy --path unit-test-projects/audio-playlist-navigation -s res://scripts/gd/bench_playlist_jump.gd

const RUNS := 5
const TRACKS := 64
const BLOCKS := 1000
const BLOCK_FRAMES := 512

var _has_calls: bool = ClassDB.class_has_method("AudioStreamPlayer", "play_next_track")
var _changed_at: int = 0
## Row -> one time in microseconds per run.
var _times: Dictionary[String, Array] = {}


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	for _run_number: int in RUNS:
		await _measure_mix()
		if _has_calls:
			await _measure_cut()
			await _measure_call()
	print("| REQ-25 row | Median (us) | Minimum (us) | Maximum (us) |")
	print("|---|---|---|---|")
	for row: String in _times:
		var sorted: Array = _times[row]
		sorted.sort()
		@warning_ignore("integer_division")
		print("| %s | %.2f | %.2f | %.2f |" % [row, sorted[sorted.size() / 2], sorted[0], sorted[-1]])
	quit()


## Cut: from the call to the start of the next song, without a fade. Expected at most 25000 us.
func _measure_cut() -> void:
	var player: AudioStreamPlayer = await _play(_playlist(2, false))
	player.connect("track_changed", _on_track_changed)
	_changed_at = 0
	var start: int = Time.get_ticks_usec()
	player.call("play_next_track")
	while _changed_at == 0 and Time.get_ticks_usec() - start < 1000000:
		await process_frame
	if _changed_at == 0:
		printerr("The next song did not start.")
	else:
		_add_time("cut: from the call to the next song", _changed_at - start)
	player.free()


## A playing list without a jump. A paused player is not mixed by the server, so this thread can mix the blocks.
func _measure_mix() -> void:
	var player: AudioStreamPlayer = await _play(_playlist(2, false))
	player.stream_paused = true
	await create_timer(0.2).timeout
	var playback: AudioStreamPlayback = player.get_stream_playback()
	var start: int = Time.get_ticks_usec()
	for _i: int in BLOCKS:
		playback.mix_audio(1.0, BLOCK_FRAMES)
	_add_time("playing list without a jump, per mix block", float(Time.get_ticks_usec() - start) / BLOCKS)
	player.free()


func _measure_call() -> void:
	var player: AudioStreamPlayer = await _play(_playlist(TRACKS, true))
	var start: int = Time.get_ticks_usec()
	player.call("play_next_track")
	_add_time("one call with 64 songs in a random order", Time.get_ticks_usec() - start)
	player.free()


func _play(playlist: AudioStreamPlaylist) -> AudioStreamPlayer:
	var player := AudioStreamPlayer.new()
	player.stream = playlist
	root.add_child(player)
	player.play()
	await create_timer(0.2).timeout # The start is not part of the measurement.
	return player


func _playlist(tracks: int, shuffle: bool) -> AudioStreamPlaylist:
	var playlist := AudioStreamPlaylist.new()
	playlist.fade_time = 0.0
	playlist.shuffle = shuffle
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	var data := PackedByteArray()
	data.resize(30 * 44100 * 2)
	wav.data = data
	for i: int in tracks:
		playlist.add_stream(wav)
	return playlist


func _on_track_changed(_index: int, _stream: AudioStream) -> void:
	_changed_at = Time.get_ticks_usec()


func _add_time(row: String, time: float) -> void:
	if not _times.has(row):
		_times[row] = []
	_times[row].append(time)
