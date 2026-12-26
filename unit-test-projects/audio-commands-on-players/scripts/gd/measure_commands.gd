extends SceneTree
## Measurement of audio commands on players and speakers (REQ-18, REQ-23), the table "Measurement" of #1592. Prints Expected | Measured.
## Needs no scene, no window and no sound. Run it with nothing else running, from the repository folder:
##   godot --headless --audio-driver Dummy --path unit-test-projects/audio-commands-on-players --script res://scripts/gd/measure_commands.gd
## Exit code 1: a value is outside its limit.

const RUNS := 5
const CALLS := 10000
const FRAMES := 2000
const SPEAKERS := 64
## One execute() on a player costs at most as much as the same command through the server, plus this share for the noise.
const CALL_NOISE := 0.1
## A frame with speakers whose move is over is at most this share longer than with speakers that never got a command.
const FRAME_NOISE := 0.1

var _failed: bool = false


func _initialize() -> void:
	_measure.call_deferred()


func _measure() -> void:
	print("%s, %s, %s build" % [OS.get_name(), OS.get_processor_name(), "debug" if OS.is_debug_build() else "release"])
	print("| Case | Expected | Measured |")
	print("|---|---|---|")
	await _measure_chain()
	_measure_calls()
	await _measure_idle()
	quit(1 if _failed else 0)


## REQ-18: the peak on Master of a 0 dB sine through a player, a bus and a speaker. The speaker gets its volume by a command.
func _measure_chain() -> void:
	var capture := AudioEffectCapture.new()
	AudioServer.add_bus_effect(0, capture)
	var bus: int = AudioServer.get_bus_index(&"Radio")
	AudioServer.set_bus_volume_db(bus, -3.0)
	var speaker: AudioSpeaker = _add_speaker(root)
	speaker.execute(_volume_command(2.0, 0.0))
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
	var measured: float = linear_to_db(peak)
	if not absf(measured - 5.0) <= 0.1:
		_failed = true
	print("| Peak of a 0 dB sine: player +6 dB, bus -3 dB, speaker +2 dB | +5 dB, within 0.1 dB | %.3f dB |" % measured)
	player.free()
	speaker.free()
	AudioServer.set_bus_volume_db(bus, 0.0)
	AudioServer.remove_bus_effect(0, 0)


## The same command on one player: through the server, which finds the player by its name, and by the player itself.
func _measure_calls() -> void:
	var player := AudioStreamPlayer.new()
	player.name = "Radio"
	root.add_child(player)
	var command := AudioCommand.new()
	command.command = AudioCommand.COMMAND_SET_PITCH
	command.channel = &"Radio"
	var by_server: Array[float] = []
	var by_player: Array[float] = []
	for _run: int in RUNS:
		player.pitch_scale = 1.0
		command.pitch_scale = 1.5
		var start: int = Time.get_ticks_usec()
		for _i: int in CALLS:
			AudioStreamPlayerServer.execute(command)
		by_server.append(float(Time.get_ticks_usec() - start) / CALLS)
		if not is_equal_approx(player.pitch_scale, 1.5):
			_failed = true
			printerr("The server did not reach the player.")
		command.pitch_scale = 1.2
		start = Time.get_ticks_usec()
		for _i: int in CALLS:
			player.execute(command)
		by_player.append(float(Time.get_ticks_usec() - start) / CALLS)
		if not is_equal_approx(player.pitch_scale, 1.2):
			_failed = true
			printerr("The player did not run the command.")
	var expected: float = _median(by_server)
	var measured: float = _median(by_player)
	if measured > expected * (1.0 + CALL_NOISE):
		_failed = true
	print("| One execute() on a player | at most as AudioStreamPlayerServer.execute(): %.3f us | %.3f us |" % [expected, measured])
	player.free()


## REQ-23: the length of a frame with speakers that never got a command, and with speakers whose move is over.
func _measure_idle() -> void:
	OS.low_processor_usage_mode = false
	OS.low_processor_usage_mode_sleep_usec = 0 # Without a window each frame would sleep 6.9 ms.
	Engine.max_fps = 0
	var empty: Array[float] = []
	var untouched: Array[float] = []
	var finished: Array[float] = []
	for _run: int in RUNS:
		empty.append(await _measure_frames(0, false))
		untouched.append(await _measure_frames(SPEAKERS, false))
		finished.append(await _measure_frames(SPEAKERS, true))
	var expected: float = _median(untouched)
	var measured: float = _median(finished)
	if measured > expected * (1.0 + FRAME_NOISE):
		_failed = true
	print("| %d speakers, nothing moves, length of a frame | as speakers that never got a command: %.2f us (no speaker: %.2f us) | %.2f us |" % [SPEAKERS, expected, _median(empty), measured])


func _measure_frames(count: int, with_command: bool) -> float:
	var parent := Node.new()
	root.add_child(parent)
	for _i: int in count:
		var speaker: AudioSpeaker = _add_speaker(parent)
		if with_command:
			speaker.execute(_volume_command(-6.0, 0.1))
	await create_timer(0.3).timeout
	if with_command and not is_equal_approx((parent.get_child(0) as AudioSpeaker).volume_db, -6.0):
		_failed = true
		printerr("The move of the speakers is not over.")
	var start: int = Time.get_ticks_usec()
	for _i: int in FRAMES:
		await process_frame
	var length: float = float(Time.get_ticks_usec() - start) / FRAMES
	parent.free()
	return length


func _add_speaker(parent: Node) -> AudioSpeaker:
	var speaker := AudioSpeaker.new()
	speaker.bus = &"Radio"
	parent.add_child(speaker)
	return speaker


func _volume_command(volume_db: float, fade_time: float) -> AudioCommand:
	var command := AudioCommand.new()
	command.command = AudioCommand.COMMAND_SET_VOLUME
	command.volume_db = volume_db
	command.fade_time = fade_time
	return command


func _median(values: Array[float]) -> float:
	values.sort()
	@warning_ignore("integer_division")
	return values[values.size() / 2]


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
