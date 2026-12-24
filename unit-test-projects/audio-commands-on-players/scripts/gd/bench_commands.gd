extends SceneTree
## Measurements of audio commands on players and speakers (#1589, REQ-18 and REQ-23, "Measurement" of #1592), five runs each, median.
## The rows without execute() also run on the engine before this feature: that is the baseline.
##
## Run with nothing else running (headless, dummy audio driver, from the repository folder of the test project):
##   godot --headless --audio-driver Dummy --path unit-test-projects/audio-commands-on-players -s res://scripts/gd/bench_commands.gd

const RUNS := 5
const CALLS := 10000
const FRAMES := 2000
const SPEAKERS := 64

var _has_execute: bool = ClassDB.class_has_method("AudioStreamPlayer", "execute")
var _failed: bool = false
## Row -> one value per run.
var _values: Dictionary[String, Array] = {}


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	for _run_number: int in RUNS:
		await _measure_chain()
		_measure_calls()
		await _measure_frames("one frame without a speaker (us)", 0)
		await _measure_frames("one frame with %d speakers, nothing moves (us)" % SPEAKERS, SPEAKERS)
	print("| Row | Median | Minimum | Maximum |")
	print("|---|---|---|---|")
	for row: String in _values:
		var sorted: Array = _values[row]
		sorted.sort()
		@warning_ignore("integer_division")
		print("| %s | %.3f | %.3f | %.3f |" % [row, sorted[sorted.size() / 2], sorted[0], sorted[-1]])
	quit(1 if _failed else 0)


## REQ-18: player +6 dB, bus -3 dB and speaker +2 dB, the peak of a 0 dB sine on Master. Expected +5 dB, within 0.1 dB.
func _measure_chain() -> void:
	var capture := AudioEffectCapture.new()
	AudioServer.add_bus_effect(0, capture)
	var bus: int = AudioServer.get_bus_index(&"Radio")
	AudioServer.set_bus_volume_db(bus, -3.0)
	var speaker := AudioSpeaker.new()
	speaker.bus = &"Radio"
	speaker.volume_db = 2.0
	root.add_child(speaker)
	var player := AudioStreamPlayer.new()
	player.bus = &"Radio"
	player.volume_db = 6.0
	player.stream = _sine()
	root.add_child(player)
	player.play()
	await create_timer(0.5).timeout # The start fades in over a mix block.
	capture.clear_buffer()
	await create_timer(0.2).timeout
	var peak: float = 0.0
	for frame: Vector2 in capture.get_buffer(capture.get_frames_available()):
		peak = maxf(peak, absf(frame.x))
	if peak == 0.0:
		_failed = true
		printerr("REQ-18: nothing was heard on Master.")
	else:
		_add_value("REQ-18: peak of player +6, bus -3 and speaker +2 (dB)", linear_to_db(peak))
	player.free()
	speaker.free()
	AudioServer.set_bus_volume_db(bus, 0.0)
	AudioServer.remove_bus_effect(0, 0)


## The same command on one player: by the player itself and by the server.
func _measure_calls() -> void:
	var player := AudioStreamPlayer.new()
	player.name = "Radio"
	root.add_child(player)
	var command := AudioCommand.new()
	command.command = AudioCommand.COMMAND_SET_PITCH
	command.channel = &"Radio"
	command.pitch_scale = 1.5
	var start: int = Time.get_ticks_usec()
	for _i: int in CALLS:
		AudioStreamPlayerServer.execute(command)
	_add_value("one execute() through AudioStreamPlayerServer (us)", float(Time.get_ticks_usec() - start) / CALLS)
	if _has_execute:
		start = Time.get_ticks_usec()
		for _i: int in CALLS:
			player.call("execute", command)
		_add_value("one execute() on a player (us)", float(Time.get_ticks_usec() - start) / CALLS)
	player.free()


## REQ-23: the frames of an empty scene, as fast as they come.
func _measure_frames(row: String, count: int) -> void:
	var parent := Node.new()
	root.add_child(parent)
	for _i: int in count:
		var speaker := AudioSpeaker.new()
		speaker.bus = &"Radio"
		parent.add_child(speaker)
	OS.low_processor_usage_mode = false
	Engine.max_fps = 0
	await create_timer(0.2).timeout
	var start: int = Time.get_ticks_usec()
	for _i: int in FRAMES:
		await process_frame
	_add_value(row, float(Time.get_ticks_usec() - start) / FRAMES)
	parent.free()


## One second of a sine at 0 dB that repeats without a step: 441 Hz at 44100 Hz.
func _sine() -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(44100 * 2)
	for i: int in 44100:
		data.encode_s16(i * 2, roundi(sin(i * TAU / 100.0) * 32767.0))
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	wav.data = data
	wav.loop_mode = AudioStreamWAV.LOOP_FORWARD
	wav.loop_end = 44100
	return wav


func _add_value(row: String, value: float) -> void:
	if not _values.has(row):
		_values[row] = []
	_values[row].append(value)
