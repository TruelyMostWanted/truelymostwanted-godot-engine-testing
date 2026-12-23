extends FeatureTest
## Full API test of Audio Spectrum Texture: every method, property and enum. Same tests as scripts/cs/Test.cs.
## The tones are made in code. A headless run draws no frames by itself, so the test asks for them.

const MIX_RATE := 44100

var _messages := MessageRecorder.new()


## Keeps the errors and warnings, so that expected ones are checked and not ignored.
class MessageRecorder extends Logger:
	var errors: Array[String] = []
	var warnings: Array[String] = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		var text := rationale if rationale else code
		_mutex.lock()
		if error_type == ERROR_TYPE_WARNING:
			warnings.append(text)
		else:
			errors.append(text)
		_mutex.unlock()


func _run_tests() -> void:
	OS.add_logger(_messages)
	AudioServer.add_bus()
	AudioServer.set_bus_name(1, "Music")
	_test_defaults()
	_test_wrong_values()
	_test_save()
	await _test_bus()
	await _test_pitch()
	await _test_players()
	await _test_player_path()
	await _test_waveform()
	await _test_sides()
	await _test_speed()
	await _test_every_frame()
	await _test_volume()
	await _test_silence()
	await _test_other_threads()
	await _test_wrong_source()
	AudioServer.remove_bus(1)
	expect_equal(_messages.errors.size(), 0, "no other error: %s" % [_messages.errors])
	expect_equal(_messages.warnings.size(), 0, "no other warning: %s" % [_messages.warnings])
	OS.remove_logger(_messages)


## A tone without an end. The frequency is a whole number, so the loop has no click.
func _create_tone(frequency: int, left: float = 1.0, right: float = 1.0) -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(MIX_RATE * 4)
	for i in MIX_RATE:
		var wave := sin(TAU * frequency * i / MIX_RATE) * 32767.0
		data.encode_s16(i * 4, int(wave * left))
		data.encode_s16(i * 4 + 2, int(wave * right))
	var tone := AudioStreamWAV.new()
	tone.format = AudioStreamWAV.FORMAT_16_BITS
	tone.mix_rate = MIX_RATE
	tone.stereo = true
	tone.loop_mode = AudioStreamWAV.LOOP_FORWARD
	tone.loop_end = MIX_RATE
	tone.data = data
	return tone


func _play_tone(player: Node, frequency: int) -> Node:
	player.stream = _create_tone(frequency)
	player.bus = &"Music"
	add_child(player)
	player.play()
	return player


func _draw_frame() -> void:
	await get_tree().process_frame
	if DisplayServer.get_name() == "headless":
		RenderingServer.force_draw(false)


func _draw_seconds(seconds: float) -> void:
	var end := Time.get_ticks_msec() + int(seconds * 1000.0)
	while Time.get_ticks_msec() < end:
		await _draw_frame()


func _get_loudest_pixel(texture: AudioSpectrumTexture) -> int:
	var image := texture.get_image()
	var loudest := 0
	for x in image.get_width():
		if image.get_pixel(x, 0).r > image.get_pixel(loudest, 0).r:
			loudest = x
	return loudest


func _get_loudest_value(texture: AudioSpectrumTexture) -> float:
	return texture.get_image().get_pixel(_get_loudest_pixel(texture), 0).r


## Expects exactly one new error or warning with this text, and forgets it.
func _expect_message(messages: Array[String], text: String, message: String) -> void:
	expect(messages.size() == 1 and messages[0].contains(text), "%s (got %s)" % [message, messages])
	messages.clear()


func _test_defaults() -> void:
	var texture := AudioSpectrumTexture.new()
	expect_equal(texture.bus, &"Master", "default bus")
	expect_equal(texture.player_path, ^"", "default player_path")
	expect_equal(texture.mode, AudioSpectrumTexture.MODE_SPECTRUM, "default mode")
	expect_equal(texture.width, 64, "default width")
	expect_equal(texture.fft_size, AudioEffectSpectrumAnalyzer.FFT_SIZE_1024, "default fft_size")
	expect_equal(texture.min_frequency, 20.0, "default min_frequency")
	expect_equal(texture.max_frequency, 16000.0, "default max_frequency")
	expect_equal(texture.min_db, -60.0, "default min_db")
	expect_equal(texture.max_db, -6.0, "default max_db")
	expect(is_equal_approx(texture.rise_time, 0.05), "default rise_time")
	expect(is_equal_approx(texture.fall_time, 0.3), "default fall_time")
	expect(is_equal_approx(texture.waveform_length, 0.02), "default waveform_length")
	expect_equal(texture.get_player(), null, "no player by default")
	expect_equal(texture.get_height(), 1, "one pixel high")
	expect_equal(AudioSpectrumTexture.MODE_WAVEFORM, 1, "MODE_WAVEFORM")
	expect_equal(texture.get_image().get_pixel(0, 0), Color(0, 0, 0, 1), "silence before the first drawn frame")


func _test_wrong_values() -> void:
	# Two wrong values for each setting: one error each, the old value stays.
	var wrong_values := {
		"mode": [-1, 2],
		"width": [0, 4097],
		"fft_size": [-1, 5],
		"min_frequency": [0.0, NAN],
		"max_frequency": [-5.0, INF],
		"min_db": [NAN, INF],
		"max_db": [NAN, INF],
		"rise_time": [-0.1, NAN],
		"fall_time": [-0.1, NAN],
		"waveform_length": [0.0, 0.3],
	}
	var texture := AudioSpectrumTexture.new()
	for property: String in wrong_values:
		var before: Variant = texture.get(property)
		for value: Variant in wrong_values[property]:
			texture.set(property, value)
		expect_equal(texture.get(property), before, "wrong values change nothing: %s" % property)
		expect_equal(_messages.errors.size(), 2, "one error for each wrong value: %s" % property)
		_messages.errors.clear()

	var node := Node.new()
	texture.set_player(node)
	_expect_message(_messages.errors, "AudioStreamPlayer", "set_player() with another node gives an error")
	expect_equal(texture.get_player(), null, "set_player() with another node changes nothing")
	node.free()


func _test_save() -> void:
	var path := "user://audio_spectrum_texture_gd.tres"
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	texture.mode = AudioSpectrumTexture.MODE_WAVEFORM
	texture.width = 32
	texture.fft_size = AudioEffectSpectrumAnalyzer.FFT_SIZE_2048
	texture.min_frequency = 40.0
	texture.max_frequency = 120.0
	texture.min_db = -80.0
	texture.max_db = -20.0
	texture.rise_time = 0.25
	texture.fall_time = 0.5
	texture.waveform_length = 0.125
	expect_equal(ResourceSaver.save(texture, path), OK, "save")
	var loaded: AudioSpectrumTexture = ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)
	for property: String in ["bus", "mode", "width", "fft_size", "min_frequency", "max_frequency", "min_db", "max_db", "rise_time", "fall_time", "waveform_length"]:
		expect_equal(loaded.get(property), texture.get(property), "saved and loaded: %s" % property)
	expect(not FileAccess.get_file_as_string(path).contains("Image"), "the picture is not saved")
	DirAccess.remove_absolute(path)


func _test_bus() -> void:
	AudioServer.add_bus_effect(1, AudioEffectCompressor.new())
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	texture.width = 32
	var other := AudioSpectrumTexture.new()
	other.bus = &"Other"
	AudioServer.add_bus()
	AudioServer.set_bus_name(2, "Other")
	var changes := [0]
	texture.changed.connect(func() -> void: changes[0] += 1)
	var player := _play_tone(AudioStreamPlayer.new(), 1000)
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.5, "the bus is shown")
	expect_equal(_get_loudest_value(other), 0.0, "a bus without sound is exactly 0")
	expect_equal(changes[0], 0, "a frame does not emit changed")
	texture.width = 16
	expect_equal(changes[0], 1, "a new setting emits changed")
	expect_equal(texture.get_image().get_width(), 16, "the picture has the new width")
	expect_equal(AudioServer.bus_count, 3, "no bus is added")
	expect_equal(AudioServer.get_bus_effect_count(1), 1, "no effect is added to the bus")
	player.free()
	AudioServer.remove_bus(2)
	AudioServer.remove_bus_effect(1, 0)


func _test_pitch() -> void:
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	var bass := AudioSpectrumTexture.new()
	bass.bus = &"Music"
	bass.width = 1
	bass.min_frequency = 40.0
	bass.max_frequency = 120.0
	var pixels := {}
	for frequency: int in [80, 500, 1000, 2000, 8000]:
		var player := _play_tone(AudioStreamPlayer.new(), frequency)
		await _draw_seconds(0.8)
		pixels[frequency] = _get_loudest_pixel(texture)
		if frequency == 80:
			expect(_get_loudest_value(bass) > 0.9, "a lamp can pulse with the bass")
		elif frequency == 8000:
			expect(_get_loudest_value(bass) < 0.1, "a high tone is not in the bass")
		player.free()
	expect(pixels[80] < 20, "a deep tone is left (pixel %d)" % pixels[80])
	expect(pixels[8000] > 50, "a high tone is right (pixel %d)" % pixels[8000])
	expect(absi(pixels[1000] - pixels[500] - 7) <= 1, "one octave is 6.6 pixels, from 500 Hz (%d)" % (pixels[1000] - pixels[500]))
	expect(absi(pixels[2000] - pixels[1000] - 7) <= 1, "one octave is 6.6 pixels, from 1000 Hz (%d)" % (pixels[2000] - pixels[1000]))


func _test_players() -> void:
	var other := _play_tone(AudioStreamPlayer.new(), 8000)
	var camera := Camera3D.new()
	add_child(camera)
	var far_away := AudioStreamPlayer3D.new()
	far_away.position = Vector3(0, 0, -200)
	for player: Node in [AudioStreamPlayer.new(), AudioStreamPlayer2D.new(), far_away]:
		var texture := AudioSpectrumTexture.new()
		texture.set_player(player)
		_play_tone(player, 500)
		await _draw_seconds(0.8)
		expect_equal(texture.get_player(), player, "get_player(): %s" % player.get_class())
		expect(absi(_get_loudest_pixel(texture) - 30) <= 2, "only the own tone: %s (pixel %d)" % [player.get_class(), _get_loudest_pixel(texture)])
		expect(_get_loudest_value(texture) > 0.9, "the own tone is loud: %s" % player.get_class())
		expect(texture.get_image().get_pixel(57, 0).r < 0.3, "the other player is not shown: %s" % player.get_class())
		texture.set_player(null)
		expect_equal(texture.get_player(), null, "set_player(null) goes back to the bus: %s" % player.get_class())
		player.free()
	camera.free()
	other.free()


## A radio with a player and a picture that shows it, as a scene.
func _create_radio(path: NodePath) -> PackedScene:
	var radio := Node3D.new()
	var player := AudioStreamPlayer3D.new()
	player.name = "Player"
	player.stream = _create_tone(500)
	radio.add_child(player)
	player.owner = radio
	var table := Node3D.new()
	table.name = "Table"
	radio.add_child(table)
	table.owner = radio
	var display := Sprite3D.new()
	display.name = "Display"
	var texture := AudioSpectrumTexture.new()
	texture.player_path = path
	expect(texture.resource_local_to_scene, "player_path turns on resource_local_to_scene")
	display.texture = texture
	radio.add_child(display)
	display.owner = radio
	var scene := PackedScene.new()
	scene.pack(radio)
	radio.free()
	return scene


func _test_player_path() -> void:
	var camera := Camera3D.new()
	add_child(camera)
	var scene := _create_radio(^"Player")
	var first: Node = scene.instantiate()
	var second: Node = scene.instantiate()
	add_child(first)
	add_child(second)
	var first_texture: AudioSpectrumTexture = first.get_node("Display").texture
	var second_texture: AudioSpectrumTexture = second.get_node("Display").texture
	expect_equal(first_texture.get_player(), first.get_node("Player"), "the first radio shows its own player")
	expect_equal(second_texture.get_player(), second.get_node("Player"), "the second radio shows its own player")
	first.get_node("Player").play()
	await _draw_seconds(0.5)
	expect(_get_loudest_value(first_texture) > 0.9, "the radio that plays moves")
	expect_equal(_get_loudest_value(second_texture), 0.0, "the other radio is silent")
	first.free()
	second.free()

	var broken: Node = _create_radio(^"Table").instantiate()
	add_child(broken)
	await _draw_seconds(0.2)
	_expect_message(_messages.errors, "Table", "a path to another node gives one error with the path")
	var broken_texture: AudioSpectrumTexture = broken.get_node("Display").texture
	expect_equal(broken_texture.get_player(), null, "a path to another node gives no player")
	expect_equal(_get_loudest_value(broken_texture), 0.0, "a path to another node is silence")
	broken.free()
	camera.free()


func _test_waveform() -> void:
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	texture.mode = AudioSpectrumTexture.MODE_WAVEFORM
	texture.width = 256
	await _draw_seconds(0.1)
	expect_equal(texture.get_image().get_pixel(128, 0), Color(0.5, 0.5, 0.5, 1), "silence is a line in the middle")
	var player := _play_tone(AudioStreamPlayer.new(), 100)
	await _draw_seconds(0.5)
	var image := texture.get_image()
	var crossings := 0
	var lowest := 1.0
	for x in range(1, 256):
		var value := image.get_pixel(x, 0).r
		lowest = minf(lowest, value)
		if (value > 0.5) != (image.get_pixel(x - 1, 0).r > 0.5):
			crossings += 1
	expect(_get_loudest_value(texture) > 0.95 and lowest < 0.05, "a loud tone goes from 0 to 1")
	expect(crossings >= 3 and crossings <= 5, "0.02 seconds show two waves of 100 Hz (%d crossings)" % crossings)
	player.free()


func _test_sides() -> void:
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	var player := AudioStreamPlayer.new()
	player.stream = _create_tone(1000, 1.0, 0.0)
	player.bus = &"Music"
	add_child(player)
	player.play()
	await _draw_seconds(0.5)
	var color := texture.get_image().get_pixel(_get_loudest_pixel(texture), 0)
	expect(color.g > 0.9, "green is the left side")
	expect_equal(color.b, 0.0, "blue is the right side")
	expect_equal(color.r, color.g, "red is the louder side")
	expect_equal(color.a, 1.0, "alpha is 1")
	player.free()


## The change of the first pixel per second, measured between 0.2 and 0.8.
func _measure_speed(texture: AudioSpectrumTexture) -> float:
	var first := -1.0
	var seconds := 0.0
	for i in 1000:
		await _draw_frame()
		var value := texture.get_image().get_pixel(0, 0).r
		if first >= 0.0:
			seconds += get_process_delta_time()
			if absf(value - first) > 0.5:
				return (value - first) / seconds
		elif value > 0.02 and value < 0.98:
			first = value
	return 0.0


func _test_speed() -> void:
	for fps: int in [30, 144]:
		Engine.max_fps = fps
		var texture := AudioSpectrumTexture.new()
		texture.bus = &"Music"
		texture.width = 1
		texture.max_db = -20.0
		texture.rise_time = 1.0
		texture.fall_time = 2.0
		var player := _play_tone(AudioStreamPlayer.new(), 1000)
		var rise := await _measure_speed(texture)
		expect(absf(rise - 1.0) < 0.1, "rise_time 1.0 at %d frames per second (%.3f per second)" % [fps, rise])
		await _draw_seconds(0.8)
		player.free()
		var fall := await _measure_speed(texture)
		expect(absf(fall + 0.5) < 0.05, "fall_time 2.0 at %d frames per second (%.3f per second)" % [fps, fall])
	Engine.max_fps = 0


func _test_every_frame() -> void:
	# Without a sound card the mixer makes one step in about 0.09 seconds. 5 frames per second: always a new step between two frames.
	Engine.max_fps = 5
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	texture.mode = AudioSpectrumTexture.MODE_WAVEFORM
	var player := _play_tone(AudioStreamPlayer.new(), 441)
	await _draw_seconds(0.8)
	var same := 0
	var before := texture.get_image().get_data()
	for i in 10:
		await _draw_frame()
		var now := texture.get_image().get_data()
		if now == before:
			same += 1
		before = now
	expect_equal(same, 0, "a new picture in every drawn frame")
	player.free()
	Engine.max_fps = 0


func _test_volume() -> void:
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	var player := _play_tone(AudioStreamPlayer.new(), 1000)
	AudioServer.set_bus_volume_db(1, -60.0)
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "the volume of the bus does not change its picture")
	AudioServer.set_bus_mute(1, true)
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "a muted bus keeps its picture")
	AudioServer.set_bus_mute(1, false)
	AudioServer.set_bus_volume_db(1, 0.0)
	texture.set_player(player)
	player.volume_db = -60.0
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "the volume of the player does not change its picture")
	player.free()


func _test_silence() -> void:
	var texture := AudioSpectrumTexture.new()
	var player := _play_tone(AudioStreamPlayer.new(), 1000)
	texture.set_player(player)
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "the player is shown")
	player.stream_paused = true
	await _draw_seconds(1.0)
	expect_equal(_get_loudest_value(texture), 0.0, "a paused player is silence")
	player.stream_paused = false
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "the player goes on")
	player.stop()
	await _draw_seconds(1.0)
	expect_equal(_get_loudest_value(texture), 0.0, "a stopped player is silence")
	player.play()
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "the player starts again")
	player.free()
	await _draw_seconds(1.0)
	expect_equal(_get_loudest_value(texture), 0.0, "a deleted player is silence")
	expect_equal(texture.get_player(), null, "a deleted player is null")


## Another thread makes, changes and frees textures, and loads one from a file, while frames are drawn.
func _test_other_threads() -> void:
	var made := [0]
	var thread := Thread.new()
	thread.start(func() -> void:
		for i in 1000:
			var unused := AudioSpectrumTexture.new()
			unused.bus = &"Music"
			unused.width = 1 + i
			unused.set("fft_size", i % 5)
			unused.mode = AudioSpectrumTexture.MODE_WAVEFORM
			made[0] += 1)
	while thread.is_alive():
		await _draw_frame()
	thread.wait_to_finish()
	expect_equal(made[0], 1000, "another thread makes and frees textures while frames are drawn")

	var path := "user://audio_spectrum_texture_threads_gd.tres"
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Music"
	texture.width = 500
	texture.fft_size = AudioEffectSpectrumAnalyzer.FFT_SIZE_4096
	ResourceSaver.save(texture, path)
	var loaded_well := 0
	for i in 20:
		ResourceLoader.load_threaded_request(path, "", false, ResourceLoader.CACHE_MODE_IGNORE)
		while ResourceLoader.load_threaded_get_status(path) == ResourceLoader.THREAD_LOAD_IN_PROGRESS:
			await _draw_frame()
		var loaded: AudioSpectrumTexture = ResourceLoader.load_threaded_get(path)
		await _draw_frame()
		if loaded and loaded.width == 500 and loaded.get_image().get_width() == 500:
			loaded_well += 1
	expect_equal(loaded_well, 20, "loaded in the background while frames are drawn")
	DirAccess.remove_absolute(path)


func _test_wrong_source() -> void:
	var texture := AudioSpectrumTexture.new()
	texture.bus = &"Musik"
	await _draw_seconds(0.2)
	_expect_message(_messages.warnings, "Musik", "an unknown bus gives one warning with its name")
	expect_equal(_get_loudest_value(texture), 0.0, "an unknown bus is silence")
	AudioServer.add_bus()
	AudioServer.set_bus_name(2, "Musik")
	var player := _play_tone(AudioStreamPlayer.new(), 1000)
	player.bus = &"Musik"
	await _draw_seconds(0.5)
	expect(_get_loudest_value(texture) > 0.9, "the picture starts when the bus appears")
	player.free()
	AudioServer.remove_bus(2)
