extends Node
## Measures how long the mixer needs for one second of sound: without speakers, and 1, 8 and 32 speakers against as many players.
## Run it in a debug build with --debug, that switches on the time measuring of the audio server:
## godot --headless --debug --path . res://scenes/measure_gd.tscn
## The engine without the speakers runs it too and skips them: that is the baseline.
## Expected and measured values: the Measurements section of the wiki guide and issue #1460.

const COUNTS: Array[int] = [1, 8, 32]
const ROUNDS: int = 5
const ROUND_MSEC: int = 1000


## Adds up what the audio server reports once per frame.
class MixTime extends EngineProfiler:
	var seconds: float = 0.0

	func _add_frame(data: Array) -> void:
		if data[0] == "audio_thread":
			seconds += data[data.find("audio_server") + 1]


var _time := MixTime.new()
var _capture := AudioEffectCapture.new()


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build(), ", audio driver: ", AudioServer.get_driver_name())
	EngineDebugger.register_profiler(&"servers", _time)
	EngineDebugger.profiler_enable(&"servers", true)
	if not EngineDebugger.is_profiling(&"servers"):
		printerr("No time measuring: run a debug build with --debug.")
		get_tree().quit(1)
		return
	AudioServer.bus_count = 2
	AudioServer.set_bus_name(1, "DJ")
	AudioServer.add_bus_effect(0, _capture) # Counts the frames. Its own time is not part of the result.
	var camera := Camera3D.new()
	add_child(camera)
	camera.make_current()

	print("no sound: ", await _best(func(_parent: Node) -> void: pass), " us per second of sound")
	print("one song, no speakers: ", await _best(_add_song), " us per second of sound")
	for count: int in COUNTS:
		print(count, " AudioStreamPlayer3D: ", await _best(_add_players.bind(count)), " us per second of sound")
		if ClassDB.class_exists(&"AudioSpeaker3D"):
			print("one song, ", count, " AudioSpeaker3D: ", await _best(_add_speakers.bind(count)), " us per second of sound")
	EngineDebugger.unregister_profiler(&"servers")
	get_tree().quit()


## The fastest of some rounds: the least disturbed one.
func _best(fill: Callable) -> float:
	var parent := Node.new()
	add_child(parent)
	fill.call(parent)
	await get_tree().create_timer(0.5).timeout
	var best: float = INF
	for _i: int in ROUNDS:
		best = minf(best, await _measure())
	parent.free()
	await get_tree().create_timer(0.5).timeout
	return snappedf(best, 0.1)


func _measure() -> float:
	await get_tree().process_frame
	_time.seconds = 0.0
	var first: int = _capture.get_pushed_frames()
	var end: int = Time.get_ticks_msec() + ROUND_MSEC
	while Time.get_ticks_msec() < end:
		_capture.clear_buffer() # A full buffer does not count.
		await get_tree().process_frame
	var sound: float = (_capture.get_pushed_frames() - first) / AudioServer.get_mix_rate()
	return _time.seconds * 1000000.0 / sound


func _add_song(parent: Node) -> void:
	var song := AudioStreamPlayer.new()
	song.stream = _create_stream()
	song.bus = &"DJ"
	parent.add_child(song)
	song.play()


func _add_players(parent: Node, count: int) -> void:
	var stream: AudioStreamWAV = _create_stream()
	for i: int in count:
		var player := AudioStreamPlayer3D.new()
		player.stream = stream
		player.bus = &"DJ"
		player.position = _get_place(i, count)
		parent.add_child(player)
		player.play()


## Without static types, so that the engine without speakers loads the script.
func _add_speakers(parent: Node, count: int) -> void:
	_add_song(parent)
	for i: int in count:
		var speaker: Node3D = ClassDB.instantiate(&"AudioSpeaker3D")
		speaker.set(&"bus", &"DJ")
		speaker.position = _get_place(i, count)
		parent.add_child(speaker)


## A circle around the listener.
func _get_place(index: int, count: int) -> Vector3:
	return Vector3(20, 0, 0).rotated(Vector3.UP, TAU * index / count)


## Ten seconds of a tone in stereo that repeats, as a WAV file has it.
func _create_stream() -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(441000 * 4)
	for i: int in 441000:
		var sample: int = roundi(sin(i * TAU / 100.0) * 8000.0)
		data.encode_s16(i * 4, sample)
		data.encode_s16(i * 4 + 2, sample)
	var stream := AudioStreamWAV.new()
	stream.format = AudioStreamWAV.FORMAT_16_BITS
	stream.stereo = true
	stream.mix_rate = 44100
	stream.data = data
	stream.loop_mode = AudioStreamWAV.LOOP_FORWARD
	stream.loop_end = 441000
	return stream
