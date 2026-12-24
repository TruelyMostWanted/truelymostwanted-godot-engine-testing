extends FeatureTest
## Changes between films (#1417): VideoStreamTransition and VideoStreamPlayer.transition_to(). Same tests as scripts/cs/Test.cs.
## A headless run checks state, signals, sound and errors, then starts this scene in a window once per renderer to check the pixels.
## The project has a list of its own and one for the web and phones (project.godot). They are read at the start and cleared,
## so the other checks run without a list. A second run with "++ missing" checks a broken list, the export runs "++ exported".
## Each film has its own tone, so the sound says which films are audible and how loud.
## Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.

const LIST_SETTING := "video/transitions/default_list"
const SCENE := "res://scenes/test_gd.tscn"
const RENDERERS: Array[String] = ["forward_plus", "mobile", "gl_compatibility"]
const FILM_A := "res://resources/film_a.webm"
const FILM_B := "res://resources/film_b.webm"
const FILM_WIDE := "res://resources/film_wide.webm"
const FILM_OGV := "res://resources/film_a.ogv"
const SUBTITLE := "res://resources/film_b.srt"
const FILM_ALPHA := "res://resources/film_alpha.webm"
const PRESET := "Windows Desktop"
## The tones of film_a, film_b and film_wide in Hz.
const TONES: Array[float] = [440.0, 1000.0, 1700.0]
const NULL_ERROR := "Cannot change to a null stream; use stop() to end the video."
const OPEN_ERROR := "The film res://resources/missing.webm cannot be opened. The old film goes on."
const SHADER_ERROR := "The material of the transition is missing or has no texture_blit shader. A crossfade is used."

var _log: ErrorLog = ErrorLog.new()
var _time: float = 0.0
var _capture: AudioEffectCapture = AudioEffectCapture.new()
## The strength of one tone at full volume.
var _full: float = 1.0
## The files that the checks wrote into user://.
var _saved: Array[String] = []


## Keeps the text of every error and warning.
class ErrorLog extends Logger:
	var _lines: Array[String] = []
	var _mutex: Mutex = Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		_lines.append(code if rationale.is_empty() else rationale)
		_mutex.unlock()

	func take() -> String:
		_mutex.lock()
		var text: String = "\n".join(_lines)
		_lines.clear()
		_mutex.unlock()
		return text


## Writes down what the signals of one player say.
class Watch extends RefCounted:
	var events: Array[String] = []
	var streams: Array[VideoStream] = []
	var finished: int = 0
	var playing_changes: int = 0

	func _init(player: VideoStreamPlayer) -> void:
		player.stream_changed.connect(_on_stream_changed)
		player.transition_finished.connect(func() -> void: events.append("transition_finished"))
		player.finished.connect(func() -> void: finished += 1)
		player.playing_changed.connect(func(_playing: bool) -> void: playing_changes += 1)

	func _on_stream_changed(stream: VideoStream) -> void:
		streams.append(stream)
		events.append("stream_changed")


## A format of an extension: one green picture, no sound.
class SolidStream extends VideoStream:
	func _instantiate_playback() -> VideoStreamPlayback:
		return SolidPlayback.new()


class SolidPlayback extends VideoStreamPlayback:
	var _texture: ImageTexture
	var _playing: bool = false
	var _paused: bool = false
	var _position: float = 0.0

	func _init() -> void:
		var image: Image = Image.create_empty(320, 180, false, Image.FORMAT_RGBA8)
		image.fill(Color.GREEN)
		_texture = ImageTexture.create_from_image(image)

	func _play() -> void:
		_playing = true

	func _stop() -> void:
		_playing = false
		_position = 0.0

	func _is_playing() -> bool:
		return _playing

	func _set_paused(paused: bool) -> void:
		_paused = paused

	func _is_paused() -> bool:
		return _paused

	func _get_length() -> float:
		return 30.0

	func _get_playback_position() -> float:
		return _position

	func _seek(time: float) -> void:
		_position = time

	func _set_audio_track(_idx: int) -> void:
		pass

	func _get_texture() -> Texture2D:
		return _texture

	func _update(delta: float) -> void:
		if _playing and not _paused:
			_position += delta

	func _get_channels() -> int:
		return 0

	func _get_mix_rate() -> int:
		return 0


func _process(delta: float) -> void:
	_time += delta


func _run_tests() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS # Goes on while a test pauses the game.
	OS.add_logger(_log)
	var args: PackedStringArray = OS.get_cmdline_user_args()
	var run: String = "" if args.is_empty() else args[0]
	var lists: Array = _read_lists()
	if run == "exported":
		_test_exported_list(lists[0])
		expect_equal(_log.take(), "", "no other error or warning")
		OS.remove_logger(_log)
		return
	_use_lists(["", null, null])
	if run == "missing":
		await _test_missing_list()
	elif DisplayServer.get_name() != "headless":
		print("  renderer: %s" % RenderingServer.get_current_rendering_method())
		await _test_picture_in_every_frame()
		await _test_picture_through_color()
		await _test_shader_pictures()
		await _test_no_jump()
		await _test_old_picture_stays()
		await _test_every_surface()
		await _test_half_transparent()
	else:
		_add_bus()
		await _measure_full_volume()
		_test_files()
		await _test_call()
		await _test_cut()
		await _test_sound_of_a_change()
		await _test_through_color()
		await _test_same_film()
		await _test_third_film()
		await _test_turned_around()
		await _test_pause()
		await _test_other_calls()
		await _test_old_film_ends_early()
		await _test_nothing_plays()
		await _test_signals()
		await _test_subtitles()
		await _test_size()
		await _test_errors()
		await _test_formats()
		await _test_saved_transition()
		await _test_project_lists(lists)
		await _test_order_of_the_lists()
		_test_films_by_path()
		_test_second_run_with_broken_list()
		_test_export()
		_test_in_windows()
		AudioServer.remove_bus(AudioServer.get_bus_index("Film"))
		for path: String in _saved:
			DirAccess.remove_absolute(path)
	expect_equal(_log.take(), "", "no other error or warning")
	OS.remove_logger(_log)


# REQ-47
func _test_files() -> void:
	var modes: Dictionary[String, VideoStreamTransition.Mode] = {
		"cut": VideoStreamTransition.MODE_CUT,
		"crossfade": VideoStreamTransition.MODE_CROSSFADE,
		"black": VideoStreamTransition.MODE_FADE_OUT_IN,
		"wipe": VideoStreamTransition.MODE_SHADER,
	}
	for file_name: String in modes:
		expect_equal(_file(file_name).mode, modes[file_name], "REQ-47: %s.tres loads with its mode" % file_name)
	var material: ShaderMaterial = _file("wipe").material
	expect(material != null and material.shader.get_mode() == Shader.MODE_TEXTURE_BLIT, "REQ-47: wipe.tres has a texture_blit shader")


# REQ-15, REQ-16
func _test_call() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var watch := Watch.new(player)
	var film: VideoStream = load(FILM_B)
	var ticks: int = Time.get_ticks_msec()
	var start: float = _time
	player.transition_to(film)
	expect(Time.get_ticks_msec() - ticks < 500, "REQ-15: one line changes the film, the script does not wait")
	expect(player.is_transitioning(), "REQ-15: the change runs after the call")
	await _wait_until(func() -> bool: return not player.is_transitioning())
	var seconds: float = _time - start
	expect(seconds > 0.8 and seconds < 1.4, "REQ-16: without a transition and a list it takes one second (measured %.2f)" % seconds)
	expect(player.stream == film and watch.events.has("transition_finished"), "REQ-15: the new film is there at the end")
	player.stream = load(FILM_A)
	player.play()
	player.transition_to(film)
	await _wait(0.45)
	var tones: Array[float] = await _tones()
	expect(_is_crossfade(tones[0], tones[1]), "REQ-16: it is a crossfade (%.2f and %.2f in the middle)" % [tones[0], tones[1]])
	player.free()


# REQ-10
func _test_cut() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var watch := Watch.new(player)
	var film: VideoStream = load(FILM_B)
	await _wait(0.2)
	player.transition_to(film, _file("cut"))
	expect(player.stream == film and player.is_playing(), "REQ-10: a cut starts the new film at once")
	await _wait(0.2)
	expect(not player.is_transitioning(), "REQ-10: and is over at once")
	expect_equal(watch.events.count("transition_finished"), 1, "REQ-10: transition_finished comes once")
	var tones: Array[float] = await _tones()
	expect(tones[0] < 0.1 and tones[1] > 0.8, "REQ-10: only the new film is heard, at full volume (%.2f and %.2f)" % [tones[0], tones[1]])
	player.free()


# REQ-11, REQ-13
func _test_sound_of_a_change() -> void:
	for file_name: String in ["crossfade", "wipe"]:
		var requirement: String = "REQ-11" if file_name == "crossfade" else "REQ-13"
		var player: VideoStreamPlayer = _add_player(FILM_A)
		await _wait(0.2)
		var start: float = _time
		player.transition_to(load(FILM_B), _transition(_file(file_name), 1.0))
		var tones: Array[float] = await _tones()
		expect(tones[0] > 0.8 and tones[1] < 0.35, "%s: %s, the old film is loud at the start (%.2f and %.2f)" % [requirement, file_name, tones[0], tones[1]])
		await _wait(0.45 - (_time - start))
		tones = await _tones()
		expect(_is_crossfade(tones[0], tones[1]), "%s: %s, both sounds are equally loud together in the middle (%.2f and %.2f)" % [requirement, file_name, tones[0], tones[1]])
		await _wait_until(func() -> bool: return not player.is_transitioning())
		var seconds: float = _time - start
		expect(seconds > 0.8 and seconds < 1.4, "%s: %s, picture and sound take the duration (measured %.2f)" % [requirement, file_name, seconds])
		await _wait(0.15)
		tones = await _tones()
		expect(tones[0] < 0.1 and tones[1] > 0.8, "%s: %s, only the new film is heard at the end (%.2f and %.2f)" % [requirement, file_name, tones[0], tones[1]])
		player.free()


# REQ-12
func _test_through_color() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var old: VideoStream = player.stream
	var watch := Watch.new(player)
	var film: VideoStream = load(FILM_B)
	await _wait(0.2)
	var start: float = _time
	player.transition_to(film, _file("black"))
	expect(player.stream == old and watch.streams.is_empty(), "REQ-12: the old film goes on until only the color is visible")
	var together: int = 0
	var changed_after: float = -1.0
	while player.is_transitioning() and _time - start < 3.0:
		var tones: Array[float] = await _tones(0.05)
		if tones[0] > 0.25 and tones[1] > 0.25:
			together += 1
		if changed_after < 0.0 and not watch.streams.is_empty():
			changed_after = _time - start
	expect_equal(together, 0, "REQ-12: both films are never heard together")
	expect(changed_after > 0.35 and changed_after < 0.8, "REQ-12: the new film starts after the fade out (measured %.2f)" % changed_after)
	var seconds: float = _time - start
	expect(seconds > 0.8 and seconds < 1.6, "REQ-12: then it comes out of the color (measured %.2f)" % seconds)
	expect(player.stream == film, "REQ-12: the new film is there at the end")
	player.free()


# REQ-17
func _test_same_film() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var watch := Watch.new(player)
	await _wait(0.5)
	var position_before: float = player.stream_position
	player.transition_to(player.stream)
	expect(not player.is_transitioning(), "REQ-17: the same film again is no change")
	await _wait(0.2)
	expect(player.stream_position > position_before, "REQ-17: it goes on and does not start again")
	expect(watch.events.is_empty(), "REQ-17: no signal comes")
	var film: VideoStream = load(FILM_B)
	player.transition_to(film, _transition(_file("crossfade"), 1.0))
	await _wait(0.5)
	position_before = player.stream_position
	player.transition_to(film, _transition(_file("crossfade"), 1.0))
	await _wait(0.1)
	expect(player.stream_position > position_before, "REQ-17: asked for twice, the new film does not start again")
	await _wait_until(func() -> bool: return not player.is_transitioning(), 0.7)
	expect(not player.is_transitioning(), "REQ-17: and the change does not start again")
	expect_equal(watch.streams.size(), 1, "REQ-17: stream_changed came once")
	player.free()


# REQ-18
func _test_third_film() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var third: VideoStream = load(FILM_WIDE)
	await _wait(0.2)
	player.transition_to(load(FILM_B), _transition(_file("crossfade"), 1.0))
	await _wait(0.4)
	player.transition_to(third, _transition(_file("crossfade"), 1.0))
	expect(player.stream == third and player.is_transitioning(), "REQ-18: a third film starts a new change")
	await _wait(0.2)
	var tones: Array[float] = await _tones()
	expect(tones[0] < 0.1 and tones[1] < 0.1, "REQ-18: both films before are silent (%.2f and %.2f)" % [tones[0], tones[1]])
	expect(tones[2] > 0.15, "REQ-18: the third film is heard (%.2f)" % tones[2])
	await _wait_until(func() -> bool: return not player.is_transitioning())
	expect(player.stream == third and not player.is_transitioning(), "REQ-18: the change ends at the third film")
	player.free()


# REQ-19
func _test_turned_around() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var old: VideoStream = player.stream
	await _wait(0.2)
	player.transition_to(load(FILM_B), _transition(_file("crossfade"), 1.0))
	await _wait(0.6)
	var start: float = _time
	player.transition_to(old, _transition(_file("crossfade"), 1.0))
	var tones: Array[float] = await _tones(0.05)
	expect(tones[0] < 0.85 and tones[1] > 0.5, "REQ-19: the sound goes back from where it is (%.2f and %.2f)" % [tones[0], tones[1]])
	await _wait_until(func() -> bool: return not player.is_transitioning())
	var seconds: float = _time - start
	expect(seconds > 0.35 and seconds < 0.85, "REQ-19: it runs backwards as long as it ran (measured %.2f)" % seconds)
	expect(player.stream == old and player.stream_position > 0.9, "REQ-19: the old film was never stopped (at %.2f s)" % player.stream_position)
	player.free()


# REQ-20
func _test_pause() -> void:
	for kind: String in ["the player", "the game"]:
		var player: VideoStreamPlayer = _add_player(FILM_A)
		await _wait(0.2)
		player.transition_to(load(FILM_B), _transition(_file("crossfade"), 1.0))
		await _wait(0.4)
		_pause(player, kind, true)
		await _wait(0.2)
		var position_paused: float = player.stream_position
		await _wait(0.6)
		var tones: Array[float] = await _tones()
		expect(player.is_transitioning(), "REQ-20: the change stands still while %s is paused" % kind)
		expect_equal(player.stream_position, position_paused, "REQ-20: the film too, %s" % kind)
		expect(tones[0] < 0.05 and tones[1] < 0.05, "REQ-20: and both sounds, %s" % kind)
		var start: float = _time
		_pause(player, kind, false)
		await _wait(0.1)
		tones = await _tones(0.05)
		expect(tones[0] > 0.3 and tones[1] > 0.3, "REQ-20: both sounds go on, %s (%.2f and %.2f)" % [kind, tones[0], tones[1]])
		await _wait_until(func() -> bool: return not player.is_transitioning())
		var seconds: float = _time - start
		expect(seconds > 0.35 and seconds < 0.9, "REQ-20: the change goes on from the same point, %s (rest %.2f s)" % [kind, seconds])
		player.free()
	var always: VideoStreamPlayer = _add_player(FILM_A)
	always.process_mode = Node.PROCESS_MODE_ALWAYS
	get_tree().paused = true
	always.transition_to(load(FILM_B), _transition(_file("crossfade"), 0.5))
	await _wait(0.8)
	expect(not always.is_transitioning(), "REQ-20: a player that always runs plays on in a paused game")
	get_tree().paused = false
	always.free()


# REQ-22
func _test_other_calls() -> void:
	for call_name: String in ["stop()", "play()", "stream_position", "stream", "leaving the scene"]:
		var player: VideoStreamPlayer = _add_player(FILM_A)
		await _wait(0.2)
		player.transition_to(load(FILM_B), _transition(_file("crossfade"), 1.0))
		await _wait(0.3)
		match call_name:
			"stop()":
				player.stop()
			"play()":
				player.play()
			"stream_position":
				player.stream_position = 0.5
			"stream":
				player.stream = load(FILM_WIDE)
			"leaving the scene":
				remove_child(player)
		await _wait(0.2)
		var tones: Array[float] = await _tones()
		expect(not player.is_transitioning(), "REQ-22: %s ends the change" % call_name)
		expect(tones[0] < 0.05, "REQ-22: after %s no sound of the old film stays (%.2f)" % [call_name, tones[0]])
		if call_name == "play()" or call_name == "stream_position":
			expect(tones[1] > 0.8, "REQ-22: after %s only the new film counts, at full volume (%.2f)" % [call_name, tones[1]])
		else:
			expect(tones[1] < 0.05, "REQ-22: after %s no sound of the new film stays (%.2f)" % [call_name, tones[1]])
		player.free()


# REQ-23
func _test_old_film_ends_early() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	player.loop = false
	var watch := Watch.new(player)
	await _wait_until(func() -> bool: return player.stream_position >= 1.7)
	var start: float = _time
	player.transition_to(load(FILM_B), _transition(_file("crossfade"), 1.0))
	await _wait(0.6)
	expect(player.is_transitioning() and player.is_playing(), "REQ-23: the change goes on after the old film ended")
	await _wait_until(func() -> bool: return not player.is_transitioning())
	var seconds: float = _time - start
	expect(seconds > 0.8 and seconds < 1.4, "REQ-23: it takes its whole duration (measured %.2f)" % seconds)
	expect_equal(watch.finished, 0, "REQ-23: finished is not emitted for the old film")
	player.free()


# REQ-24
func _test_nothing_plays() -> void:
	var player: VideoStreamPlayer = _add_player("")
	var watch := Watch.new(player)
	var film: VideoStream = load(FILM_B)
	player.transition_to(film, _file("black"))
	expect(player.stream == film and player.is_playing(), "REQ-24: with nothing playing the new film starts without a wait")
	expect_equal(watch.streams, [film], "REQ-24: stream_changed comes at once")
	await _wait_until(func() -> bool: return not player.is_transitioning())
	expect(not player.is_transitioning(), "REQ-24: the change ends")
	player.free()


# REQ-25
func _test_signals() -> void:
	for file_name: String in ["cut", "crossfade", "black"]:
		var player: VideoStreamPlayer = _add_player(FILM_A)
		var watch := Watch.new(player)
		await _wait(0.2)
		player.transition_to(load(FILM_B), _file(file_name))
		var always_playing: bool = player.is_playing()
		var end: float = _time + 3.0
		while player.is_transitioning() and _time < end:
			await get_tree().process_frame
			always_playing = always_playing and player.is_playing()
		await _wait(0.1)
		expect_equal(watch.events, ["stream_changed", "transition_finished"], "REQ-25: %s, the start of the new film and the end of the change, once each" % file_name)
		expect(always_playing and watch.playing_changes == 0 and watch.finished == 0, "REQ-25: %s, the player counts as playing all the time" % file_name)
		player.free()


# REQ-7
func _test_subtitles() -> void:
	var film: VideoStream = load(FILM_B)
	film.subtitle_path = SUBTITLE
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var texts: Array[String] = []
	var subtitles := SubtitlePlayer.new()
	subtitles.segment_started.connect(func(segment: SubtitleSegment) -> void: texts.append(segment.text))
	add_child(subtitles)
	subtitles.sync_node = subtitles.get_path_to(player)
	await _wait(0.2)
	player.transition_to(film, _file("black"))
	await _wait(0.2)
	expect(texts.is_empty(), "REQ-7: no subtitle of the new film during the fade out")
	await _wait_until(func() -> bool: return player.stream == film)
	await _wait(0.1)
	expect(player.is_transitioning(), "REQ-7: the change is still running")
	expect_equal(texts, ["Film B"], "REQ-7: from the start of the new film on, its subtitles are shown")
	film.subtitle_path = ""
	subtitles.free()
	player.free()


# REQ-37
func _test_size() -> void:
	var screen := DrawableTexture2D.new()
	var player: VideoStreamPlayer = _add_player(FILM_A)
	player.target_texture = screen
	player.output_mode = VideoStreamPlayer.OUTPUT_MODE_DIRECT_AND_TEXTURE # A player that does not draw itself has no size.
	await _wait(0.2)
	expect_equal(player.get_combined_minimum_size(), Vector2(320, 180), "REQ-37: the size of the old film")
	player.transition_to(load(FILM_WIDE), _transition(_file("crossfade"), 1.0))
	await _wait(0.3)
	expect(player.is_transitioning(), "REQ-37: the change is running")
	expect_equal(player.get_combined_minimum_size(), Vector2(320, 136), "REQ-37: the size of the new film counts for the player")
	expect_equal(screen.get_size(), Vector2(320, 136), "REQ-37: and for the texture")
	player.free()


# REQ-39
func _test_errors() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var old: VideoStream = player.stream
	await _wait(0.2)
	expect_equal(_log.take(), "", "no error until here")

	_announce_error("a null stream")
	player.transition_to(null)
	expect(_log.take().contains(NULL_ERROR), "REQ-39: no film gives its error")
	expect(player.stream == old and player.is_playing() and not player.is_transitioning(), "REQ-39: the old film goes on without a film")

	_announce_error("a film that cannot be opened")
	var broken := VideoStreamWebm.new()
	broken.file = "res://resources/missing.webm"
	player.transition_to(broken)
	expect(_log.take().contains(OPEN_ERROR), "REQ-39: a broken file gives its error")
	var position_before: float = player.stream_position
	await _wait(0.2)
	expect(player.stream == old and not player.is_transitioning() and player.stream_position > position_before, "REQ-39: the old film goes on with a broken file")

	var canvas_shader := Shader.new()
	canvas_shader.code = "shader_type canvas_item;"
	var canvas_material := ShaderMaterial.new()
	canvas_material.shader = canvas_shader
	for material: ShaderMaterial in [null, canvas_material]:
		var kind: String = "without a material" if material == null else "with a canvas_item shader"
		var wrong: VideoStreamTransition = _transition(_file("wipe"), 1.0)
		wrong.material = material
		player.stream = old
		player.play()
		await _wait(0.2)
		_announce_error("a shader transition " + kind)
		player.transition_to(load(FILM_B), wrong)
		expect(_log.take().contains(SHADER_ERROR), "REQ-39: %s gives its error" % kind)
		await _wait(0.45)
		var tones: Array[float] = await _tones()
		expect(player.is_transitioning() and _is_crossfade(tones[0], tones[1]), "REQ-39: %s a crossfade is used (%.2f and %.2f)" % [kind, tones[0], tones[1]])
		await _wait_until(func() -> bool: return not player.is_transitioning())

	var transition := VideoStreamTransition.new()
	for property: String in ["duration", "fade_in_duration", "fade_out_duration"]:
		for value: float in [-1.0, NAN]:
			_announce_error("%s = %s" % [property, value])
			transition.set(property, value)
			expect(not _log.take().is_empty() and transition.get(property) == 1.0, "REQ-39: %s = %s gives an error and changes nothing" % [property, value])
	_announce_error("mode = 99")
	transition.set("mode", 99)
	expect(not _log.take().is_empty() and transition.mode == VideoStreamTransition.MODE_CROSSFADE, "REQ-39: an unknown mode gives an error and changes nothing")
	player.free()


# REQ-48
func _test_formats() -> void:
	var solid := SolidStream.new()
	var changes: Array[Array] = [
		[load(FILM_A), load(FILM_OGV), "WebM to Ogg Theora"],
		[load(FILM_OGV), load(FILM_B), "Ogg Theora to WebM"],
		[load(FILM_A), solid, "WebM to a format of an extension"],
		[solid, load(FILM_B), "a format of an extension to WebM"],
	]
	for change: Array in changes:
		var player: VideoStreamPlayer = _add_player("")
		player.stream = change[0]
		player.play()
		await _wait(0.2)
		player.transition_to(change[1], _transition(_file("crossfade"), 0.5))
		var started: bool = player.is_transitioning()
		await _wait_until(func() -> bool: return not player.is_transitioning())
		expect(started and not player.is_transitioning() and player.stream == change[1] and player.is_playing(), "REQ-48: %s" % change[2])
		player.free()
	expect_equal(_log.take(), "", "REQ-48: no error with another format")


# REQ-9
func _test_saved_transition() -> void:
	var transition := VideoStreamTransition.new()
	transition.mode = VideoStreamTransition.MODE_FADE_OUT_IN
	transition.duration = 0.125
	transition.fade_out_duration = 0.25
	transition.fade_in_duration = 0.5
	transition.color = Color(0.25, 0.5, 0.125, 1.0)
	var saved: VideoStreamTransition = ResourceLoader.load(_save(transition, "saved"), "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(saved != transition and saved.mode == transition.mode and saved.duration == 0.125 and saved.fade_out_duration == 0.25 and saved.fade_in_duration == 0.5 and saved.color == transition.color, "REQ-9: the file keeps how one film turns into the next")
	for pair: Array in [[FILM_A, FILM_B], [FILM_B, FILM_OGV]]:
		var player: VideoStreamPlayer = _add_player(pair[0])
		var old: VideoStream = player.stream
		var film: VideoStream = load(pair[1])
		await _wait(0.2)
		var start: float = _time
		player.transition_to(film, saved)
		var through_color: bool = player.stream == old and player.is_transitioning()
		await _wait_until(func() -> bool: return not player.is_transitioning())
		var seconds: float = _time - start
		expect(through_color and player.stream == film and seconds > 0.55 and seconds < 1.1, "REQ-9: the file is used from %s to %s (measured %.2f s)" % [pair[0].get_file(), pair[1].get_file(), seconds])
		player.free()


# REQ-26, REQ-27, REQ-49: the lists of project.godot. The one for the web and phones has no rule, so
# the rule for film_wide (a crossfade) tells both apart: without it the change goes through black.
func _test_project_lists(lists: Array) -> void:
	_use_lists(lists)
	var weak: bool = OS.has_feature("web") or OS.has_feature("mobile")
	var players: Array[VideoStreamPlayer] = [_add_player(FILM_A), _add_player(FILM_A)]
	for player: VideoStreamPlayer in players:
		expect_equal(await _kind_of_change(player, FILM_B), "color", "REQ-26: player %d uses the list of the project without a script" % (players.find(player) + 1))
		expect_equal(await _kind_of_change(player, FILM_WIDE), "color" if weak else "mix", "REQ-49: player %d uses the list that fits this platform" % (players.find(player) + 1))
	var own: VideoStreamPlayer = players[0]
	own.transitions = load("res://resources/tv_channels.tres")
	expect_equal(await _kind_of_change(own, FILM_B), "cut", "REQ-27: the rule of the own list of one player")
	expect_equal(await _kind_of_change(own, FILM_OGV), "mix", "REQ-27: the general transition of its own list")
	expect_equal(await _kind_of_change(players[1], FILM_OGV), "color", "REQ-27: the other player keeps the list of the project")
	for player: VideoStreamPlayer in players:
		player.free()
	_use_lists(["", null, null])


# REQ-28: each transition takes its own number of seconds. Each step takes away the one that counted before.
func _test_order_of_the_lists() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var own := VideoStreamTransitions.new()
	own.default_transition = _transition(_file("crossfade"), 5.0)
	own.add_rule(_rule("", FILM_B, _transition(_file("crossfade"), 3.0))) # Less close than the rule of the project.
	player.transitions = own
	var project := VideoStreamTransitions.new()
	project.default_transition = _transition(_file("crossfade"), 6.0)
	project.add_rule(_rule(FILM_A, FILM_B, _transition(_file("crossfade"), 4.0)))
	var path: String = _save(project, "order")
	ProjectSettings.set_setting(LIST_SETTING, path)
	project = load(path)

	Engine.time_scale = 5.0 # Changes of several seconds in a short time.
	expect_equal(await _seconds_of_change(player, _transition(_file("crossfade"), 2.0)), 2, "REQ-28: first the transition in the call")
	expect_equal(await _seconds_of_change(player), 3, "REQ-28: then the rule of the player")
	own.remove_rule(0)
	expect_equal(await _seconds_of_change(player), 4, "REQ-28: then the rule of the project")
	project.remove_rule(0)
	expect_equal(await _seconds_of_change(player), 5, "REQ-28: then the general transition of the player")
	player.transitions = null
	expect_equal(await _seconds_of_change(player), 6, "REQ-28: then the general transition of the project")
	Engine.time_scale = 1.0
	ProjectSettings.set_setting(LIST_SETTING, "")
	player.free()


# REQ-31
func _test_films_by_path() -> void:
	var film_path: String = "user://video_transitions_gd_film.webm"
	expect_equal(DirAccess.copy_absolute(FILM_B, film_path), OK, "the film is copied to %s" % film_path)
	_saved.append(film_path)
	var list := VideoStreamTransitions.new()
	var rule: VideoStreamTransitionRule = _rule("", film_path, _file("cut"))
	list.add_rule(rule)
	var saved: VideoStreamTransitions = ResourceLoader.load(_save(list, "films"), "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(saved.rules.size() == 1 and not ResourceLoader.has_cached(film_path), "REQ-31: opening the list opens no film")
	var film: VideoStream = load(film_path)
	expect(ResourceLoader.has_cached(film_path) and saved.find_rule(null, film) != null, "REQ-31: the film of the rule is opened only by me, and the rule fits it")

	var id: int = ResourceUID.create_id()
	ResourceUID.add_id(id, "res://films/before.webm")
	rule.to_path = ResourceUID.id_to_text(id)
	expect(list.find_rule(null, _film("res://films/before.webm")) == rule, "REQ-31: a rule names a film by uid://")
	ResourceUID.set_id(id, "res://films/moved/after.webm")
	expect(list.find_rule(null, _film("res://films/moved/after.webm")) == rule, "REQ-31: a film that moved to another folder is still found")
	ResourceUID.remove_id(id)


# REQ-45: a second run, so a broken list cannot reach the other checks.
func _test_second_run_with_broken_list() -> void:
	var text: String = _run_again("REQ-45", ["--path", ProjectSettings.globalize_path("res://"), SCENE, "++", "missing"])
	expect(text.contains("PASS  REQ-45") and not text.contains("FAIL  "), "REQ-45: a missing or broken list of the project gives one error and changes work as without it")


func _test_missing_list() -> void:
	var film: VideoStream = load(FILM_B)
	for broken: String in ["res://resources/missing.tres", "res://resources/black.tres"]:
		ProjectSettings.set_setting(LIST_SETTING, broken)
		var player: VideoStreamPlayer = _add_player(FILM_A)
		var other: VideoStreamPlayer = _add_player(FILM_A)
		var old: VideoStream = player.stream
		await _wait(0.2)
		expect_equal(_log.take(), "", "REQ-45: %s, no error before the first change" % broken.get_file())
		_announce_error("the list %s cannot be used" % broken)
		var start: float = _time
		player.transition_to(film)
		other.transition_to(film)
		var error: String = _log.take()
		expect(error.count(broken) == 1 and not error.contains("\n"), "REQ-45: %s, one error that names the file (got: %s)" % [broken.get_file(), error])
		await _wait(0.2)
		expect(player.stream == film and player.stream != old and player.is_transitioning(), "REQ-45: %s, both films play as without a list" % broken.get_file())
		await _wait_until(func() -> bool: return not player.is_transitioning() and not other.is_transitioning())
		var seconds: float = _time - start
		expect(seconds > 0.8 and seconds < 1.4, "REQ-45: %s, a crossfade of one second (measured %.2f)" % [broken.get_file(), seconds])
		player.transitions = load("res://resources/tv_channels.tres")
		expect_equal(await _kind_of_change(player, FILM_B), "cut", "REQ-45: %s, the own list of a player still counts" % broken.get_file())
		player.free()
		other.free()
	ProjectSettings.set_setting(LIST_SETTING, "")


# REQ-46: the preset exports only test_gd.tscn (export_presets.cfg). That scene then runs from the pack.
func _test_export() -> void:
	var pack: String = ProjectSettings.globalize_path("user://video_transitions_gd.pck")
	if FileAccess.file_exists(pack):
		DirAccess.remove_absolute(pack)
	var output: Array = []
	OS.execute(OS.get_executable_path(), ["--headless", "--path", ProjectSettings.globalize_path("res://"), "--export-pack", PRESET, pack], output, true)
	if not expect(FileAccess.file_exists(pack), "REQ-46: the project is exported with only the test scene"):
		print(output[0])
		return
	_saved.append(pack)
	# Not from the project folder: a file that the pack lacks would be read from the disk there.
	var text: String = _run_again("REQ-46", ["--path", OS.get_user_data_dir(), "--main-pack", pack, SCENE, "++", "exported"])
	expect(text.contains("PASS  REQ-46: the exported game has the list") and not text.contains("FAIL  "), "REQ-46: the exported game has the list although I export only one scene")


## The check of the run from the pack.
func _test_exported_list(path: String) -> void:
	var list: VideoStreamTransitions = load(path) as VideoStreamTransitions
	var complete: bool = list != null and list.default_transition != null and list.default_transition.mode == VideoStreamTransition.MODE_FADE_OUT_IN
	complete = complete and list.rules.size() == 1 and list.rules[0].transition != null
	expect(complete, "REQ-46: the exported game has the list and its transitions")
	expect(not ResourceLoader.exists("res://resources/cut.tres"), "REQ-46: the pack has no transition that only other files use")


# REQ-2, REQ-12, REQ-13, REQ-18, REQ-19, REQ-23, REQ-36, REQ-37, REQ-38
func _test_in_windows() -> void:
	for renderer: String in RENDERERS:
		var args: PackedStringArray = ["--rendering-method", renderer, "--audio-driver", "Dummy", "--path", ProjectSettings.globalize_path("res://"), SCENE]
		var output: Array = []
		var code: int = OS.execute(OS.get_executable_path(), args, output, true)
		var text: String = output[0]
		print(text)
		expect_equal(code, 0, "REQ-2: all picture checks pass in a window with %s" % renderer)
		expect(text.contains("renderer: " + renderer), "REQ-2: the window uses %s" % renderer)
		expect(not text.contains("ERROR:"), "REQ-2: %s, no error in the console of the window" % renderer)


# REQ-2
func _test_picture_in_every_frame() -> void:
	for file_name: String in ["cut", "crossfade", "black", "wipe"]:
		for pair: Array in [[FILM_A, FILM_B], [FILM_B, FILM_OGV]]:
			var screen := DrawableTexture2D.new()
			var player: VideoStreamPlayer = await _add_shown_player(pair[0], screen)
			player.transition_to(load(pair[1]), _transition(_file(file_name), 0.2))
			var frames: int = 0
			var empty: int = 0
			var after: int = 0
			var end: float = _time + 3.0
			while after < 5 and _time < end:
				var image: Image = await _next_picture(screen)
				frames += 1
				if not _is_opaque(image):
					empty += 1
				if not player.is_transitioning():
					after += 1
			expect(after == 5 and empty == 0, "REQ-2: %s to %s, %s: a picture in every frame (%d of %d empty)" % [pair[0].get_file(), pair[1].get_file(), file_name, empty, frames])
			player.free()


# REQ-12
func _test_picture_through_color() -> void:
	var screen := DrawableTexture2D.new()
	var player: VideoStreamPlayer = await _add_shown_player(FILM_A, screen)
	var through_red: VideoStreamTransition = _transition(_file("black"), 0.8)
	through_red.color = Color.RED
	player.transition_to(load(FILM_B), through_red)
	var red_at_start: bool = _is_red(await _next_picture(screen))
	var red_frames: int = 0
	var end: float = _time + 3.0
	while player.is_transitioning() and _time < end:
		if _is_red(await _next_picture(screen)):
			red_frames += 1
	expect(not red_at_start and red_frames > 0, "REQ-12: the old picture turns into the color (%d frames of only the color)" % red_frames)
	expect(not _is_red(await _next_picture(screen)), "REQ-12: the new film comes out of it")
	player.free()


# REQ-13
func _test_shader_pictures() -> void:
	var screen := DrawableTexture2D.new()
	var player: VideoStreamPlayer = await _add_shown_player(FILM_A, screen)
	# Left half: the progress. Right half: how much both pictures differ.
	var probe: VideoStreamTransition = _probe("UV.x < 0.5 ? vec4(progress, 0.0, 0.0, 1.0) : vec4(abs(texture(old_picture, UV).rgb - texture(new_picture, UV).rgb), 1.0)", 1.0)
	player.transition_to(load(FILM_B), probe)
	var values: Array[float] = []
	var difference: float = 0.0
	var end: float = _time + 3.0
	while player.is_transitioning() and _time < end:
		var image: Image = await _next_picture(screen)
		if not player.is_transitioning():
			break
		values.append(image.get_pixel(10, 90).r)
		for x: int in range(170, 320, 10):
			difference = maxf(difference, image.get_pixel(x, 90).get_luminance())
	var sorted: Array[float] = values.duplicate()
	sorted.sort()
	expect(values.size() > 5 and values == sorted and values[0] < 0.35 and values[-1] > 0.65, "REQ-13: the shader gets a progress that rises from 0 to 1")
	expect(difference > 0.2, "REQ-13: the shader gets two different pictures (%.2f)" % difference)
	player.free()


# REQ-18, REQ-19
func _test_no_jump() -> void:
	for kind: String in ["a third film", "turned around"]:
		var screen := DrawableTexture2D.new()
		var player: VideoStreamPlayer = await _add_shown_player(FILM_A, screen)
		var old: VideoStream = player.stream
		player.transition_to(load(FILM_B), _transition(_file("crossfade"), 1.0))
		await _wait(0.5)
		player.speed_scale = 0.0 # Films and change stand still: only a jump can change the picture.
		await _next_picture(screen)
		var before: Image = await _next_picture(screen)
		var next: VideoStream = old if kind == "turned around" else load(FILM_WIDE)
		player.transition_to(next, _transition(_file("crossfade"), 1.0))
		for _i: int in 3:
			await _next_picture(screen)
		var after: Image = await _next_picture(screen)
		if after.get_size() != before.get_size():
			after.resize(before.get_width(), before.get_height())
		var difference: float = _difference(before, after)
		var requirement: String = "REQ-19" if kind == "turned around" else "REQ-18"
		expect(difference < 0.05, "%s: %s, the picture does not jump (difference %.3f)" % [requirement, kind, difference])
		player.free()


# REQ-23, REQ-37
func _test_old_picture_stays() -> void:
	var screen := DrawableTexture2D.new()
	var player: VideoStreamPlayer = await _add_shown_player(FILM_A, screen)
	player.loop = false
	await _wait_until(func() -> bool: return player.stream_position >= 1.7)
	player.transition_to(load(FILM_WIDE), _probe("texture(old_picture, UV)", 1.0))
	await _wait(0.7)
	var image: Image = await _next_picture(screen)
	expect(player.is_transitioning() and _colors(image) > 3, "REQ-23: the last picture of the old film stays")
	expect(image.get_size() == Vector2i(320, 136) and _is_opaque(image), "REQ-37: the old picture is stretched to the size of the new film")
	player.free()


# REQ-36: red left of the progress, blue right of it, on the player and on everything that shows its texture.
func _test_every_surface() -> void:
	var screen := DrawableTexture2D.new()
	var player: VideoStreamPlayer = await _add_shown_player(FILM_A, screen)
	player.output_mode = VideoStreamPlayer.OUTPUT_MODE_DIRECT_AND_TEXTURE
	player.expand = true
	player.size = Vector2(320, 180)
	var picture := TextureRect.new()
	picture.texture = screen
	picture.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	picture.position = Vector2(400, 0)
	picture.size = Vector2(320, 180)
	add_child(picture)
	var camera := Camera3D.new()
	camera.position = Vector3(0, 0, 5)
	add_child(camera)
	var sprite := Sprite3D.new()
	sprite.texture = screen
	sprite.pixel_size = 0.01
	sprite.position = Vector3(0, -1.5, 0)
	add_child(sprite)

	player.transition_to(load(FILM_B), _probe("UV.x < progress ? vec4(1.0, 0.0, 0.0, 1.0) : vec4(0.0, 0.0, 1.0, 1.0)", 1.0))
	await _wait(0.5)
	player.speed_scale = 0.0 # The change stands still in the middle.
	for _i: int in 3:
		await RenderingServer.frame_post_draw
	var image: Image = get_viewport().get_texture().get_image()
	var surfaces: Dictionary[String, Array] = {
		"the player": [Vector2(48, 90), Vector2(272, 90)],
		"a TextureRect": [Vector2(448, 90), Vector2(672, 90)],
		"a Sprite3D": [camera.unproject_position(Vector3(-1.1, -1.5, 0)), camera.unproject_position(Vector3(1.1, -1.5, 0))],
	}
	for surface: String in surfaces:
		var left: Color = image.get_pixelv(Vector2i(surfaces[surface][0]))
		var right: Color = image.get_pixelv(Vector2i(surfaces[surface][1]))
		expect(player.is_transitioning() and left.r > 0.8 and left.b < 0.2 and right.b > 0.8 and right.r < 0.2, "REQ-36: the change is on %s (left %s, right %s)" % [surface, left, right])
	sprite.free()
	camera.free()
	picture.free()
	player.free()


# REQ-38: the film is red with an alpha of 0.5.
func _test_half_transparent() -> void:
	for kind: String in ["a crossfade", "a transparent color"]:
		var screen := DrawableTexture2D.new()
		var player: VideoStreamPlayer = await _add_shown_player(FILM_ALPHA, screen)
		var other := VideoStreamWebm.new()
		other.file = FILM_ALPHA
		var transition: VideoStreamTransition = _transition(_file("crossfade" if kind == "a crossfade" else "black"), 1.0)
		transition.color = Color.TRANSPARENT
		player.transition_to(other, transition)
		var frames: int = 0
		var red: bool = true
		var lowest: float = 1.0
		var highest: float = 0.0
		var end: float = _time + 3.0
		while player.is_transitioning() and _time < end:
			var pixel: Color = (await _next_picture(screen)).get_pixel(160, 90)
			frames += 1
			lowest = minf(lowest, pixel.a)
			highest = maxf(highest, pixel.a)
			if pixel.a > 0.05 and (pixel.r < 0.9 or pixel.g > 0.1 or pixel.b > 0.1):
				red = false
		expect(frames > 5 and red and highest < 0.56, "REQ-38: with %s the color stays and the film gets no more opaque (alpha %.2f to %.2f)" % [kind, lowest, highest])
		if kind == "a crossfade":
			expect(lowest > 0.44, "REQ-38: with a crossfade the alpha stays (lowest %.2f)" % lowest)
		else:
			expect(lowest < 0.2, "REQ-38: through a transparent color the alpha falls (lowest %.2f)" % lowest)
		var after: Color = (await _next_picture(screen)).get_pixel(160, 90)
		expect(after.r > 0.9 and absf(after.a - 0.5) < 0.06, "REQ-38: after %s the new film is half transparent red (%s)" % [kind, after])
		player.free()


## Runs this project again and returns its console.
func _run_again(requirement: String, args: Array) -> String:
	var output: Array = []
	var code: int = OS.execute(OS.get_executable_path(), ["--headless"] + args, output, true)
	var text: String = output[0]
	print(text)
	expect_equal(code, 0, "%s: the second run \"%s\" ends without a failed check" % [requirement, args[-1]])
	return text


## The list of the project setting and its overrides for the web and for phones.
func _read_lists() -> Array:
	return [
		ProjectSettings.get_setting(LIST_SETTING, ""),
		ProjectSettings.get_setting(LIST_SETTING + ".web"),
		ProjectSettings.get_setting(LIST_SETTING + ".mobile"),
	]


## Sets them. An override that is null is removed: an override wins over the setting.
func _use_lists(lists: Array) -> void:
	ProjectSettings.set_setting(LIST_SETTING, lists[0])
	ProjectSettings.set_setting(LIST_SETTING + ".web", lists[1])
	ProjectSettings.set_setting(LIST_SETTING + ".mobile", lists[2])


## How the change from film_a looks after 0.2 s: "cut" is over, "color" still has the old film, "mix" plays both.
func _kind_of_change(player: VideoStreamPlayer, film: String) -> String:
	player.stream = load(FILM_A)
	player.play()
	await _wait(0.2)
	var old: VideoStream = player.stream
	player.transition_to(load(film))
	await _wait(0.2)
	if not player.is_transitioning():
		return "none" if player.stream == old else "cut"
	return "color" if player.stream == old else "mix"


## Whole seconds of a change from film_a to film_b.
func _seconds_of_change(player: VideoStreamPlayer, transition: VideoStreamTransition = null) -> int:
	player.stream = load(FILM_A)
	player.play()
	await _wait(0.2)
	var start: float = _time
	player.transition_to(load(FILM_B), transition)
	await _wait_until(func() -> bool: return not player.is_transitioning(), 10.0)
	return roundi(_time - start)


func _rule(from_path: String, to_path: String, transition: VideoStreamTransition) -> VideoStreamTransitionRule:
	var rule := VideoStreamTransitionRule.new()
	rule.from_path = from_path
	rule.to_path = to_path
	rule.transition = transition
	return rule


## A film made in a script. A rule finds it by its file, which is never opened here.
func _film(path: String) -> VideoStream:
	var film := VideoStreamWebm.new()
	film.file = path
	return film


func _save(resource: Resource, file_name: String) -> String:
	var path: String = "user://video_transitions_gd_%s.tres" % file_name
	expect_equal(ResourceSaver.save(resource, path), OK, "%s is saved" % path)
	_saved.append(path)
	return path


func _add_bus() -> void:
	AudioServer.add_bus()
	var bus: int = AudioServer.bus_count - 1
	AudioServer.set_bus_name(bus, "Film")
	AudioServer.add_bus_effect(bus, _capture)


func _measure_full_volume() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	await _wait(0.4)
	var tones: Array[float] = await _tones()
	_full = tones[0]
	expect(_full > 0.02, "the sound of the films can be measured (%.3f)" % _full)
	player.free()


## The strength of the three tones on the bus of the films, 1.0 is full volume. Without a sound card the engine mixes
## 4096 frames (0.09 s) at once: a shorter time can pass without any sound data, so this waits for the next block.
func _tones(seconds: float = 0.1) -> Array[float]:
	_capture.clear_buffer()
	await _wait(seconds)
	await _wait_until(func() -> bool: return _capture.get_frames_available() > 0, 1.0)
	if _capture.get_frames_available() == 0:
		expect(false, "the bus of the films delivers sound data")
	var frames: PackedVector2Array = _capture.get_buffer(_capture.get_frames_available())
	var result: Array[float] = []
	for tone: float in TONES:
		var step: float = TAU * tone / AudioServer.get_mix_rate()
		var real: float = 0.0
		var imaginary: float = 0.0
		for i: int in frames.size():
			real += frames[i].x * cos(step * i)
			imaginary += frames[i].x * sin(step * i)
		result.append(2.0 * sqrt(real * real + imaginary * imaginary) / maxi(frames.size(), 1) / _full)
	return result


## Equal loudness: both are audible, and their powers add up to one film. A linear fade gives 0.5 in the middle.
func _is_crossfade(old: float, new: float) -> bool:
	var power: float = old * old + new * new
	return old > 0.4 and new > 0.4 and power > 0.75 and power < 1.25


func _file(file_name: String) -> VideoStreamTransition:
	return load("res://resources/%s.tres" % file_name)


## A copy of a transition that takes the given seconds in every mode.
func _transition(source: VideoStreamTransition, seconds: float) -> VideoStreamTransition:
	var transition: VideoStreamTransition = source.duplicate()
	transition.duration = seconds
	transition.fade_out_duration = seconds / 2.0
	transition.fade_in_duration = seconds / 2.0
	return transition


## A shader transition that writes the given color.
func _probe(color: String, seconds: float) -> VideoStreamTransition:
	var shader := Shader.new()
	shader.code = "shader_type texture_blit;\nrender_mode blend_disabled;\nuniform sampler2D old_picture : hint_blit_source0;\nuniform sampler2D new_picture : hint_blit_source1;\nuniform float progress;\nvoid blit() {\n\tCOLOR0 = %s;\n}\n" % color
	var material := ShaderMaterial.new()
	material.shader = shader
	var transition := VideoStreamTransition.new()
	transition.mode = VideoStreamTransition.MODE_SHADER
	transition.material = material
	transition.duration = seconds
	return transition


## A looping player of a film. An empty path is a player without a film.
func _add_player(path: String) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.process_mode = Node.PROCESS_MODE_PAUSABLE
	player.loop = true
	player.bus = "Film"
	add_child(player)
	if not path.is_empty():
		player.stream = load(path)
		player.play()
	return player


## A player whose film is already in its texture.
func _add_shown_player(path: String, screen: DrawableTexture2D) -> VideoStreamPlayer:
	var player: VideoStreamPlayer = _add_player("")
	player.target_texture = screen
	player.stream = load(path)
	player.play()
	await _wait(0.3)
	return player


func _next_picture(screen: DrawableTexture2D) -> Image:
	await RenderingServer.frame_post_draw
	return screen.get_image()


func _is_opaque(image: Image) -> bool:
	if image == null or image.is_empty():
		return false
	var last: Vector2i = image.get_size() - Vector2i.ONE
	for pixel: Vector2i in [Vector2i.ZERO, Vector2i(last.x, 0), Vector2i(0, last.y), last, last / 2]:
		if image.get_pixelv(pixel).a < 0.99:
			return false
	return true


func _is_red(image: Image) -> bool:
	for x: int in range(0, image.get_width(), 8):
		for y: int in range(0, image.get_height(), 8):
			var color: Color = image.get_pixel(x, y)
			if color.r < 0.95 or color.g > 0.05 or color.b > 0.05:
				return false
	return true


## The number of different colors in a grid of pixels.
func _colors(image: Image) -> int:
	var colors: Dictionary[Color, bool] = {}
	for x: int in range(0, image.get_width(), 8):
		for y: int in range(0, image.get_height(), 8):
			colors[image.get_pixel(x, y)] = true
	return colors.size()


## The mean difference of two pictures of one size, 0 to 1.
func _difference(first: Image, second: Image) -> float:
	var sum: float = 0.0
	var count: int = 0
	for x: int in range(0, first.get_width(), 4):
		for y: int in range(0, first.get_height(), 4):
			sum += absf(first.get_pixel(x, y).get_luminance() - second.get_pixel(x, y).get_luminance())
			count += 1
	return sum / count


func _pause(player: VideoStreamPlayer, kind: String, paused: bool) -> void:
	if kind == "the game":
		get_tree().paused = paused
	else:
		player.paused = paused


func _announce_error(cause: String) -> void:
	print("  The next ERROR is an expected error: %s" % cause)


func _wait(seconds: float) -> void:
	var end: float = _time + seconds
	while _time < end:
		await get_tree().process_frame


func _wait_until(condition: Callable, seconds: float = 5.0) -> void:
	var end: float = _time + seconds
	while _time < end and not condition.call():
		await get_tree().process_frame
