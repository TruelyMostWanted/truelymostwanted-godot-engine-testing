extends FeatureTest
## Full API test of Audio Speakers: the three nodes and the output mode of a bus. Same tests as scripts/cs/Test.cs, and the web on top.
## The songs are constant, so their level says exactly what the mixer did. The bus "DJ" goes to the bus "Stage", which is recorded.

const SONG := Vector2(0.5, 0.25) # Left and right level.
const BOTH_SIDES: float = 0.375 # Both sides of the song as one signal.
const TOLERANCE: float = 0.005
const SETTLE_SEC: float = 0.2
const FRAMES: int = 512
const LAYOUT_PATH: String = "user://audio_speakers_layout.tres"


class MessageCounter extends Logger:
	var errors: int = 0
	var warnings: int = 0
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, _code: String, _rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		if error_type == ERROR_TYPE_WARNING:
			warnings += 1
		else:
			errors += 1
		_mutex.unlock()


var _capture := AudioEffectCapture.new()
var _messages := MessageCounter.new()
var _expected_errors: int = 0
var _expected_warnings: int = 0
var _dj: int = 0


func _run_tests() -> void:
	OS.add_logger(_messages)
	AudioServer.bus_count = 3
	AudioServer.set_bus_name(1, "Stage")
	AudioServer.set_bus_name(2, "DJ")
	AudioServer.set_bus_send(2, &"Stage")
	AudioServer.add_bus_effect(1, _capture)
	_dj = AudioServer.get_bus_index(&"DJ")

	_test_api()
	_test_wrong_input()
	await _test_many_places()
	await _test_whole_bus()
	await _test_same_as_player_3d()
	await _test_same_as_player_2d()
	await _test_without_place()
	await _test_output_modes()
	await _test_range()
	await _test_speakers_gone()
	await _test_stereo()
	await _test_missing_bus()
	if OS.has_feature("web"):
		await _test_web()

	expect_equal(_messages.errors, _expected_errors, "no other error in the console")
	expect_equal(_messages.warnings, _expected_warnings, "no other warning in the console")
	OS.remove_logger(_messages)


func _test_api() -> void:
	var common: Dictionary = {"bus": [&"Master", &"DJ"], "enabled": [true, false], "volume_db": [0.0, -6.0]}
	var place_2d: Dictionary = {"stereo_side": [0, 2], "max_distance": [2000.0, 600.0], "attenuation": [1.0, 2.0], "panning_strength": [1.0, 0.5]}
	var place_3d: Dictionary = {
		"stereo_side": [0, 1], "max_distance": [0.0, 40.0], "unit_size": [10.0, 5.0], "max_db": [3.0, 0.0], "panning_strength": [1.0, 0.5],
		"attenuation_model": [0, 2], "attenuation_filter_cutoff_hz": [5000.0, 20500.0], "attenuation_filter_db": [-24.0, -12.0],
		"emission_angle_enabled": [false, true], "emission_angle_degrees": [45.0, 30.0], "emission_angle_filter_attenuation_db": [-12.0, -6.0],
	}
	_expect_properties(AudioSpeaker.new(), common)
	_expect_properties(AudioSpeaker2D.new(), common.merged(place_2d))
	_expect_properties(AudioSpeaker3D.new(), common.merged(place_3d))

	var speaker := AudioSpeaker.new()
	speaker.volume_linear = 0.5
	expect(absf(speaker.volume_db - linear_to_db(0.5)) < 0.001, "REQ-23: volume_linear sets volume_db")
	speaker.free()
	expect_equal([AudioServer.BUS_OUTPUT_MODE_AUTO, AudioServer.BUS_OUTPUT_MODE_DIRECT_AND_SPEAKERS, AudioServer.BUS_OUTPUT_MODE_SPEAKERS_ONLY], [0, 1, 2], "REQ-23: BusOutputMode")
	expect_equal([AudioServer.STEREO_SIDE_BOTH, AudioServer.STEREO_SIDE_LEFT, AudioServer.STEREO_SIDE_RIGHT], [0, 1, 2], "REQ-23: StereoSide")


func _test_wrong_input() -> void:
	var speaker_2d := AudioSpeaker2D.new()
	_expect_rejected(speaker_2d, "max_distance", 0.0)
	_expect_rejected(speaker_2d, "attenuation", NAN)
	_expect_rejected(speaker_2d, "panning_strength", -1.0)
	speaker_2d.free()

	var speaker := AudioSpeaker3D.new()
	_expect_rejected(speaker, "volume_db", NAN)
	_expect_rejected(speaker, "volume_linear", -1.0)
	_expect_rejected(speaker, "stereo_side", 3)
	_expect_rejected(speaker, "max_distance", -1.0)
	_expect_rejected(speaker, "unit_size", 0.0)
	_expect_rejected(speaker, "max_db", NAN)
	_expect_rejected(speaker, "attenuation_model", 4)
	_expect_rejected(speaker, "panning_strength", -1.0)
	_expect_rejected(speaker, "attenuation_filter_cutoff_hz", 0.0)
	_expect_rejected(speaker, "attenuation_filter_db", NAN)
	_expect_rejected(speaker, "emission_angle_degrees", 91.0)
	_expect_rejected(speaker, "emission_angle_filter_attenuation_db", NAN)
	speaker.free()

	_expect_error(func() -> void: AudioServer.call("set_bus_output_mode", _dj, 3), "REQ-19: an unknown output mode")
	_expect_error(func() -> void: AudioServer.set_bus_output_mode(99, AudioServer.BUS_OUTPUT_MODE_SPEAKERS_ONLY), "REQ-19: the output mode of a bus that is not there")
	expect_equal(AudioServer.get_bus_output_mode(_dj), AudioServer.BUS_OUTPUT_MODE_AUTO, "REQ-19: the output mode did not change")
	_expect_error(func() -> void: AudioServer.get_bus_output_mode(99), "REQ-19: reading the mode of a bus that is not there")


func _test_many_places() -> void:
	var song := _play_song(SONG)
	await _expect_level(SONG, "REQ-7: without a speaker the bus is heard directly")
	var first := _add_speaker(0.5)
	await _expect_level(SONG * 0.5, "REQ-7: with a speaker the bus is heard only through it")
	var second := _add_speaker(0.25)
	await _expect_level(SONG * 0.75, "REQ-1: one song is heard from two speakers")
	first.enabled = false
	await _expect_level(SONG * 0.25, "REQ-7: one speaker is switched off")
	second.enabled = false
	await _expect_level(SONG, "REQ-7: all speakers are switched off, the bus is heard directly")
	first.free()
	second.free()
	song.free()


func _test_whole_bus() -> void:
	var speaker := _add_speaker(1.0)
	var first := _play_song(Vector2(0.25, 0.125))
	var second := _play_song(Vector2(0.125, 0.25))
	await _expect_level(Vector2(0.375, 0.375), "REQ-3: a speaker plays two songs of its bus")
	var amplify := AudioEffectAmplify.new()
	amplify.volume_db = linear_to_db(0.5)
	AudioServer.add_bus_effect(_dj, amplify)
	await _expect_level(Vector2(0.1875, 0.1875), "REQ-3: a speaker plays its bus behind the effects")
	AudioServer.remove_bus_effect(_dj, 0)
	first.free()
	second.free()
	await _expect_level(Vector2.ZERO, "REQ-3: nothing plays on the bus")

	var film := VideoStreamPlayer.new()
	film.stream = load("res://resources/film.webm")
	film.loop = true
	film.bus = &"DJ"
	add_child(film)
	film.play()
	var peak: float = 0.0
	var end: int = Time.get_ticks_msec() + 3000
	while peak < 0.01 and Time.get_ticks_msec() < end:
		peak = maxf(peak, await _record_peak())
	expect(peak >= 0.01, "REQ-3: a speaker plays the sound of a film (peak %.3f)" % peak)
	film.free()
	speaker.free()


func _test_same_as_player_3d() -> void:
	var camera := Camera3D.new()
	add_child(camera)
	camera.make_current()
	for place: Vector3 in [Vector3(12, 0, -16), Vector3(-30, 5, 10)]:
		var player := AudioStreamPlayer3D.new()
		player.stream = _constant_stream(Vector2(BOTH_SIDES, BOTH_SIDES))
		player.playback_type = AudioServer.PLAYBACK_TYPE_STREAM
		player.bus = &"Stage"
		player.position = place
		add_child(player)
		player.play()
		var expected: Vector2 = await _level()
		player.free()
		expect(expected.length() > 0.05, "REQ-4: the player at %s is heard" % place)

		var song := _play_song(SONG)
		var speaker := AudioSpeaker3D.new()
		speaker.bus = &"DJ"
		speaker.position = place
		add_child(speaker)
		await _expect_level(expected, "REQ-4: AudioSpeaker3D at %s sounds like a player there" % place)
		speaker.free()
		song.free()
	camera.free()


func _test_same_as_player_2d() -> void:
	var place: Vector2 = get_viewport().get_visible_rect().size / 2.0 + Vector2(200, 100)
	var player := AudioStreamPlayer2D.new()
	player.stream = _constant_stream(Vector2(BOTH_SIDES, BOTH_SIDES))
	player.playback_type = AudioServer.PLAYBACK_TYPE_STREAM
	player.bus = &"Stage"
	player.position = place
	add_child(player)
	player.play()
	var expected: Vector2 = await _level()
	player.free()
	expect(expected.length() > 0.05, "REQ-4: the player in 2D is heard")

	var song := _play_song(SONG)
	var speaker := AudioSpeaker2D.new()
	speaker.bus = &"DJ"
	speaker.position = place
	add_child(speaker)
	await _expect_level(expected, "REQ-4: AudioSpeaker2D sounds like a player at its place")
	speaker.free()
	song.free()


func _test_without_place() -> void:
	var camera := Camera3D.new()
	add_child(camera)
	camera.make_current()
	var song := _play_song(SONG)
	var speaker := _add_speaker(1.0)
	await _expect_level(SONG, "REQ-5: AudioSpeaker keeps both sides")
	camera.position = Vector3(1000, 0, 0)
	await _expect_level(SONG, "REQ-5: AudioSpeaker is equally loud far away")
	speaker.free()
	song.free()
	camera.free()


func _test_output_modes() -> void:
	var song := _play_song(SONG)
	var speaker := _add_speaker(0.5)
	AudioServer.set_bus_output_mode(_dj, AudioServer.BUS_OUTPUT_MODE_DIRECT_AND_SPEAKERS)
	await _expect_level(SONG * 1.5, "REQ-8: directly and through the speaker")
	AudioServer.set_bus_output_mode(_dj, AudioServer.BUS_OUTPUT_MODE_SPEAKERS_ONLY)
	await _expect_level(SONG * 0.5, "REQ-8: only through the speaker")

	expect_equal(ResourceSaver.save(AudioServer.generate_bus_layout(), LAYOUT_PATH), OK, "REQ-8: the layout is saved")
	var layout: AudioBusLayout = ResourceLoader.load(LAYOUT_PATH, "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(layout.get("bus/%d/output_mode" % _dj), AudioServer.BUS_OUTPUT_MODE_SPEAKERS_ONLY, "REQ-8: the mode is in the file")
	expect(not FileAccess.get_file_as_string(LAYOUT_PATH).contains("bus/1/output_mode"), "REQ-8: an automatic bus writes nothing")
	DirAccess.remove_absolute(LAYOUT_PATH)

	AudioServer.set_bus_output_mode(_dj, AudioServer.BUS_OUTPUT_MODE_AUTO)
	expect_equal(AudioServer.get_bus_output_mode(_dj), AudioServer.BUS_OUTPUT_MODE_AUTO, "REQ-8: automatic again")
	speaker.free()
	song.free()


func _test_range() -> void:
	var camera := Camera3D.new()
	add_child(camera)
	camera.make_current()
	var song := _play_song(SONG)
	var speaker := AudioSpeaker3D.new()
	speaker.bus = &"DJ"
	speaker.max_distance = 20.0
	speaker.position = Vector3(0, 0, -5)
	add_child(speaker)
	var near: Vector2 = await _level()
	expect(near.length() > 0.05, "REQ-9: in range the speaker is heard")
	camera.position = Vector3(0, 0, 100)
	await _expect_level(Vector2.ZERO, "REQ-9: out of range it is silent, the bus is not heard directly")
	camera.position = Vector3.ZERO
	await _expect_level(near, "REQ-9: back in range")
	speaker.free()
	song.free()
	camera.free()


func _test_speakers_gone() -> void:
	var song := _play_song(SONG)
	var level := Node.new()
	add_child(level)
	var speaker := AudioSpeaker.new()
	speaker.bus = &"DJ"
	speaker.volume_linear = 0.5
	level.add_child(speaker)
	await _expect_level(SONG * 0.5, "REQ-11: the scene with the speaker")
	level.free()
	await _expect_level(SONG, "REQ-11: the scene is gone, the bus is heard directly")
	AudioServer.set_bus_output_mode(_dj, AudioServer.BUS_OUTPUT_MODE_SPEAKERS_ONLY)
	await _expect_level(Vector2.ZERO, "REQ-11: with speakers only it stays silent")
	AudioServer.set_bus_output_mode(_dj, AudioServer.BUS_OUTPUT_MODE_AUTO)
	song.free()


func _test_stereo() -> void:
	var camera := Camera3D.new()
	add_child(camera)
	camera.make_current()
	var song := _play_song(SONG)
	var speaker := AudioSpeaker3D.new()
	speaker.bus = &"DJ"
	speaker.position = Vector3(20, 0, 0)
	add_child(speaker)
	var both: Vector2 = await _level()
	expect(both.y > 0.05, "REQ-14: the speaker on the right is heard on the right")
	speaker.stereo_side = AudioServer.STEREO_SIDE_LEFT
	await _expect_level(both * SONG.x / BOTH_SIDES, "REQ-14: only the left side, also on the right")
	speaker.stereo_side = AudioServer.STEREO_SIDE_RIGHT
	await _expect_level(both * SONG.y / BOTH_SIDES, "REQ-14: only the right side")
	speaker.free()
	song.free()
	camera.free()


func _test_missing_bus() -> void:
	var song := _play_song(SONG)
	print("  expected warning: the bus \"Radoi\" does not exist")
	var before: int = _messages.warnings
	var speaker := AudioSpeaker.new()
	speaker.bus = &"Radoi"
	add_child(speaker)
	await _expect_level(SONG, "REQ-17: a speaker of a missing bus plays nothing")
	expect_equal(_messages.warnings, before + 1, "REQ-17: one message for the missing bus")
	_expected_warnings += 1
	speaker.free()
	song.free()


## Only in a web export: there, a song of the type "Default" starts as a sample, which the mixer does not see.
func _test_web() -> void:
	var song := _play_song(SONG, AudioServer.PLAYBACK_TYPE_DEFAULT)
	await _expect_level(Vector2.ZERO, "REQ-25: without a speaker the song is a sample")
	var position: float = song.get_playback_position()
	var speaker := _add_speaker(1.0)
	await _expect_level(SONG, "REQ-24, REQ-25: the song goes on through the speaker that came later")
	expect(song.get_playback_position() > position, "REQ-25: the song does not start again")
	song.free()

	print("  expected warning: the sound is a sample and is heard directly")
	var before: int = _messages.warnings
	var sample := _play_song(SONG, AudioServer.PLAYBACK_TYPE_SAMPLE)
	await _expect_level(Vector2.ZERO, "REQ-26: a sound of the type Sample is not in the speaker")
	expect(sample.playing, "REQ-26: it plays")
	expect_equal(_messages.warnings, before + 1, "REQ-26: one message")
	_expected_warnings += 1
	sample.free()
	speaker.free()


func _play_song(level: Vector2, type: AudioServer.PlaybackType = AudioServer.PLAYBACK_TYPE_STREAM) -> AudioStreamPlayer:
	var song := AudioStreamPlayer.new()
	song.stream = _constant_stream(level)
	song.playback_type = type
	song.bus = &"DJ"
	add_child(song)
	song.play()
	return song


## Ten seconds that repeat, always at the same level.
func _constant_stream(level: Vector2) -> AudioStreamWAV:
	var samples := PackedInt32Array()
	samples.resize(80000)
	samples.fill(roundi(level.x * 32768) | (roundi(level.y * 32768) << 16)) # One frame: 16 bits left, 16 bits right.
	var stream := AudioStreamWAV.new()
	stream.format = AudioStreamWAV.FORMAT_16_BITS
	stream.stereo = true
	stream.mix_rate = 8000
	stream.data = samples.to_byte_array()
	stream.loop_mode = AudioStreamWAV.LOOP_FORWARD
	stream.loop_end = samples.size()
	return stream


func _add_speaker(volume: float) -> AudioSpeaker:
	var speaker := AudioSpeaker.new()
	speaker.bus = &"DJ"
	speaker.volume_linear = volume
	add_child(speaker)
	return speaker


func _record() -> PackedVector2Array:
	_capture.clear_buffer()
	while _capture.get_frames_available() < FRAMES:
		await get_tree().process_frame
	return _capture.get_buffer(FRAMES)


func _record_peak() -> float:
	var peak: float = 0.0
	for frame: Vector2 in await _record():
		peak = maxf(peak, absf(frame.x))
	return peak


## What the bus "Stage" gets, after the change before it has settled.
func _level() -> Vector2:
	await get_tree().create_timer(SETTLE_SEC).timeout
	var frames: PackedVector2Array = await _record()
	return frames[FRAMES - 1]


func _expect_level(expected: Vector2, message: String) -> void:
	var level: Vector2 = await _level()
	var difference: Vector2 = (level - expected).abs()
	expect(maxf(difference.x, difference.y) < TOLERANCE, "%s (expected %s, got %s)" % [message, expected, level])


func _expect_properties(node: Node, properties: Dictionary) -> void:
	for property: String in properties:
		expect_equal(node.get(property), properties[property][0], "REQ-23: %s.%s, default" % [node.get_class(), property])
		node.set(property, properties[property][1])
		expect_equal(node.get(property), properties[property][1], "REQ-23: %s.%s, set" % [node.get_class(), property])
	node.free()


func _expect_error(action: Callable, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _messages.errors
	action.call()
	expect_equal(_messages.errors, before + 1, "%s: one error in the console" % message)
	_expected_errors += 1


func _expect_rejected(node: Node, property: String, value: Variant) -> void:
	var before: Variant = node.get(property)
	var message: String = "REQ-19: %s.%s = %s" % [node.get_class(), property, value]
	_expect_error(func() -> void: node.set(property, value), message)
	expect_equal(node.get(property), before, "%s: nothing changed" % message)
