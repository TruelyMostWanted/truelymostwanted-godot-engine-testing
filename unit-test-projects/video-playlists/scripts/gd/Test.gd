extends FeatureTest
## Lists of films (#1564): VideoStreamPlaylist as stream of a VideoStreamPlayer. Same tests as scripts/cs/Test.cs.
## A headless run checks order, signals, sound and errors, then starts this scene in a window once per renderer to check the pixels.
## Each film takes two seconds and has its own tone, so the sound says which films are audible.
## Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.

const LIST_SETTING := "video/transitions/default_list"
const SCENE := "res://scenes/test_gd.tscn"
const RENDERERS: Array[String] = ["forward_plus", "mobile", "gl_compatibility"]
const STUDIO := "res://resources/studio.webm"
const ENGINE := "res://resources/engine.webm"
const STORY := "res://resources/story.ogv"
const SUBTITLE := "res://resources/story.srt"
const SAVED_LIST := "user://video_playlists_gd.tres"
## The tones of studio, engine and story in Hz.
const TONES: Array[float] = [440.0, 1000.0, 1700.0]
const OPEN_ERROR := "The film res://resources/missing.webm cannot be opened. The playlist goes on with the next one."

var _log: ErrorLog = ErrorLog.new()
var _time: float = 0.0
var _capture: AudioEffectCapture = AudioEffectCapture.new()
## The strength of one tone at full volume.
var _full: float = 1.0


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
	var tracks: Array[int] = []
	var streams: Array[VideoStream] = []
	var finished: int = 0
	var tracks_at_end: int = -1
	var stream_changes: int = 0

	func _init(player: VideoStreamPlayer) -> void:
		player.track_changed.connect(_on_track_changed)
		player.finished.connect(_on_finished)
		player.stream_changed.connect(func(_stream: VideoStream) -> void: stream_changes += 1)

	func _on_track_changed(index: int, stream: VideoStream) -> void:
		tracks.append(index)
		streams.append(stream)

	func _on_finished() -> void:
		finished += 1
		tracks_at_end = tracks.size()


## A format of an extension: one green picture for one second, no sound.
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
		return 1.0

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
			if _position >= 1.0:
				_playing = false

	func _get_channels() -> int:
		return 0

	func _get_mix_rate() -> int:
		return 0


func _process(delta: float) -> void:
	_time += delta


func _run_tests() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS # Goes on while a test pauses the game.
	OS.add_logger(_log)
	ProjectSettings.set_setting(LIST_SETTING, "")
	if DisplayServer.get_name() != "headless":
		print("  renderer: %s" % RenderingServer.get_current_rendering_method())
		await _test_picture_in_every_frame()
		await _test_picture_of_a_film_that_starts_again()
	else:
		_add_bus()
		await _measure_full_volume()
		_test_files()
		await _test_one_after_the_other()
		await _test_random_order()
		await _test_list_repeats()
		await _test_film_repeats()
		await _test_loop_of_the_player()
		await _test_transitions()
		await _test_formats()
		await _test_missing_film()
		await _test_pause()
		await _test_end_of_the_list()
		await _test_any_film()
		await _test_forward_and_back()
		await _test_ends_without_a_repeat()
		await _test_back_in_a_random_order()
		await _test_quick_calls()
		await _test_start_again()
		await _test_end_a_film()
		await _test_calls_while_a_film_repeats()
		await _test_calls_if_nothing_plays()
		await _test_calls_during_a_change()
		await _test_jump_in_time()
		await _test_subtitles()
		await _test_cutscene()
		if OS.has_feature("pc"): # A phone or the web cannot start the project a second time.
			_test_in_windows()
		AudioServer.remove_bus(AudioServer.get_bus_index("Film"))
	expect_equal(_log.take(), "", "no other error or warning")
	OS.remove_logger(_log)


# REQ-43
func _test_files() -> void:
	var list := VideoStreamPlaylist.new()
	expect(list.loop and not list.loop_track and not list.shuffle, "REQ-43: a new list repeats as a whole and repeats no single film")
	expect(_list("gallery").loop, "REQ-43: a file without a line for it repeats as a whole")
	expect(not _list("intro").loop, "REQ-43: a file with loop = false does not")
	list.streams = [load(STUDIO), load(STORY)]
	list.loop = false
	list.loop_track = true
	list.shuffle = true
	expect_equal(ResourceSaver.save(list, SAVED_LIST), OK, "REQ-43: a list can be saved")
	var saved: VideoStreamPlaylist = ResourceLoader.load(SAVED_LIST, "", ResourceLoader.CACHE_MODE_IGNORE)
	expect(not saved.loop and saved.loop_track and saved.shuffle, "REQ-43: a saved list keeps its settings")
	expect_equal(saved.streams, list.streams, "REQ-43: and its films")
	DirAccess.remove_absolute(SAVED_LIST)


# REQ-1, REQ-3, REQ-5
func _test_one_after_the_other() -> void:
	var intro: VideoStreamPlaylist = _list("intro")
	var player := VideoStreamPlayer.new()
	player.bus = "Film"
	player.speed_scale = 2.0
	player.stream = intro
	player.autoplay = true
	var watch := Watch.new(player)
	add_child(player)
	expect(player.is_playing(), "REQ-1: autoplay starts the list")
	expect_equal(player.get_current_track_index(), 0, "REQ-1: with its first film")
	expect_equal(player.get_current_track_stream(), intro.streams[0], "REQ-1: which is the current one")
	var always_playing: bool = true
	var right_film: bool = true
	var end: float = _time + 6.0
	while watch.finished == 0 and _time < end:
		if player.get_current_track_index() >= 0:
			right_film = right_film and player.get_current_track_stream() == intro.streams[player.get_current_track_index()]
			always_playing = always_playing and player.is_playing()
		await get_tree().process_frame
	expect_equal(watch.tracks, [0, 1, 2], "REQ-3: the films come in the order of the list")
	expect_equal(watch.streams, intro.streams, "REQ-5: track_changed names each film that starts")
	expect(always_playing, "REQ-1: the player plays all the time")
	expect(right_film, "REQ-1: index and film of the player always belong together")
	expect(watch.finished == 1 and watch.tracks_at_end == 3, "REQ-5: finished comes after the last film")
	expect(not player.is_playing() and player.get_current_track_index() == -1 and player.get_current_track_stream() == null, "REQ-1: the list is over")
	await _wait(0.5)
	expect(watch.finished == 1 and watch.tracks.size() == 3, "REQ-5: finished comes once")
	expect_equal(watch.stream_changes, 0, "REQ-5: stream_changed does not come between the films")
	expect_equal(player.stream, intro, "REQ-1: the list is still the stream of the player")
	player.free()


# REQ-3
func _test_random_order() -> void:
	seed(1564)
	var list: VideoStreamPlaylist = _list("gallery").duplicate()
	list.shuffle = true
	var player: VideoStreamPlayer = _add_player(list, 4.0)
	var watch := Watch.new(player)
	player.play()
	const ROUNDS := 5
	await _wait_until(func() -> bool: return watch.tracks.size() >= 3 * ROUNDS, 15.0)
	var whole_rounds: int = 0
	var other_order: bool = false
	for i: int in ROUNDS:
		var one_round: Array[int] = watch.tracks.slice(3 * i, 3 * i + 3)
		other_order = other_order or one_round != [0, 1, 2]
		one_round.sort()
		if one_round == [0, 1, 2]:
			whole_rounds += 1
	expect_equal(whole_rounds, ROUNDS, "REQ-3: in a random order each film comes once per round")
	expect(other_order, "REQ-3: the order is not the one of the list (%s)" % str(watch.tracks))
	player.free()


# REQ-4
func _test_list_repeats() -> void:
	var player: VideoStreamPlayer = _add_player(_list("gallery"), 4.0)
	var watch := Watch.new(player)
	player.play()
	await _wait_until(func() -> bool: return watch.tracks.size() >= 5)
	expect_equal(watch.tracks, [0, 1, 2, 0, 1], "REQ-4: after the last film the list starts again")
	expect(watch.finished == 0 and player.is_playing(), "REQ-4: finished does not come")
	player.free()


# REQ-35
func _test_film_repeats() -> void:
	var list: VideoStreamPlaylist = _list("gallery").duplicate()
	list.loop_track = true
	var player: VideoStreamPlayer = _add_player(list, 4.0)
	var watch := Watch.new(player)
	player.play()
	await _wait_until(func() -> bool: return watch.tracks.size() >= 3)
	expect_equal(watch.tracks, [0, 0, 0], "REQ-35: with loop and loop_track the film repeats")
	list.loop_track = false
	list.loop = false
	await _wait_until(func() -> bool: return watch.finished > 0)
	expect_equal(watch.tracks, [0, 0, 0, 1, 2], "REQ-35: without both the list goes on")
	expect_equal(watch.finished, 1, "REQ-35: and ends after its last film")
	player.free()


# REQ-42. The warning of the node is checked by a unit test of the engine: a script cannot read it.
func _test_loop_of_the_player() -> void:
	var player: VideoStreamPlayer = _add_player(load(STUDIO), 4.0)
	player.loop = true
	var watch := Watch.new(player)
	player.play()
	await _wait(1.2)
	expect(player.is_playing() and watch.finished == 0, "REQ-42: loop of the player repeats a single film")
	player.stop()
	player.stream = _list("intro")
	player.play()
	await _wait_until(func() -> bool: return watch.finished > 0)
	expect_equal(watch.finished, 1, "REQ-42: with a list it does nothing, the list ends")
	await _wait(0.6)
	expect(not player.is_playing(), "REQ-42: and does not start again")
	player.free()


# REQ-16
func _test_transitions() -> void:
	var crossfade: VideoStreamTransition = load("res://resources/crossfade.tres")
	var cut := VideoStreamTransition.new()
	cut.mode = VideoStreamTransition.MODE_CUT
	# The list of the player, the list of the project, whether a crossfade is expected.
	var cases: Array[Array] = [
		[null, null, false, "without a transition it cuts"],
		[_transitions(null, crossfade), null, true, "the list of the player is asked"],
		[null, _transitions(null, crossfade), true, "the list of the project is asked"],
		[_transitions(null, cut), _transitions(null, crossfade), false, "the list of the player comes first"],
		[_transitions(null, cut), _transitions(crossfade, null), true, "a rule for both films comes before the default"],
	]
	for i: int in cases.size():
		var case: Array = cases[i]
		var path: String = ""
		if case[1] != null:
			path = "user://video_playlists_transitions_gd_%d.tres" % i # The player loads the list again only for another path.
			ResourceSaver.save(case[1], path)
		ProjectSettings.set_setting(LIST_SETTING, path)
		var list := VideoStreamPlaylist.new()
		list.streams = [load(STUDIO), load(ENGINE)]
		list.loop = false
		var player: VideoStreamPlayer = _add_player(list)
		player.transitions = case[0]
		var watch := Watch.new(player)
		player.play()
		await _wait_until(func() -> bool: return watch.tracks.size() == 2 or player.is_transitioning())
		if case[2]:
			await _wait(0.15)
			var tones: Array[float] = await _tones()
			expect(player.is_transitioning() and tones[0] > 0.3 and tones[1] > 0.3, "REQ-16: %s, both films are heard (%.2f and %.2f)" % [case[3], tones[0], tones[1]])
		else:
			await _wait(0.1)
			expect(not player.is_transitioning(), "REQ-16: %s, no change runs" % case[3])
			var tones: Array[float] = await _tones()
			expect(tones[0] < 0.1 and tones[1] > 0.8, "REQ-16: %s, only the new film is heard (%.2f and %.2f)" % [case[3], tones[0], tones[1]])
		expect_equal(watch.tracks, [0, 1], "REQ-16: %s, the second film plays" % case[3])
		player.free()
		if not path.is_empty():
			DirAccess.remove_absolute(path)
	ProjectSettings.set_setting(LIST_SETTING, "")


# REQ-27
func _test_formats() -> void:
	expect_equal(_log.take(), "", "no error until here")
	var solid := SolidStream.new()
	var list := VideoStreamPlaylist.new()
	list.streams = [solid, load(STUDIO), load(STORY), solid, load(STORY), load(ENGINE)]
	list.loop = false
	var player: VideoStreamPlayer = _add_player(list, 4.0)
	var watch := Watch.new(player)
	player.play()
	await _wait_until(func() -> bool: return watch.finished > 0)
	expect_equal(watch.tracks, [0, 1, 2, 3, 4, 5], "REQ-27: WebM, Ogg Theora and a format of an extension in one list")
	expect_equal(_log.take(), "", "REQ-27: no error with mixed formats")
	player.free()


# REQ-22
func _test_missing_film() -> void:
	var player: VideoStreamPlayer = _add_player(_list("broken"), 2.0)
	var watch := Watch.new(player)
	_announce_error("a film of the list that is missing")
	player.play()
	await _wait_until(func() -> bool: return watch.finished > 0)
	expect_equal(watch.tracks, [0, 2], "REQ-22: a film that cannot be opened is passed over")
	expect_equal(_log.take(), OPEN_ERROR, "REQ-22: it gives one error")
	expect_equal(watch.finished, 1, "REQ-22: the list ends as always")
	player.free()


# REQ-24
func _test_pause() -> void:
	for kind: String in ["the player", "the game"]:
		var player: VideoStreamPlayer = _add_player(_list("intro"))
		var watch := Watch.new(player)
		player.play()
		# The next film is open already: that happens half a second before the end.
		await _wait_until(func() -> bool: return player.stream_position >= 1.7)
		_pause(player, kind, true)
		await _wait(0.1)
		var position_paused: float = player.stream_position
		await _wait(0.7)
		expect(player.get_current_track_index() == 0 and watch.tracks.size() == 1, "REQ-24: the list stands still while %s is paused" % kind)
		expect_equal(player.stream_position, position_paused, "REQ-24: the film too, %s" % kind)
		var tones: Array[float] = await _tones()
		expect(tones.max() < 0.05, "REQ-24: no sound in the pause, %s" % kind)
		var start: float = _time
		_pause(player, kind, false)
		await _wait_until(func() -> bool: return watch.tracks.size() == 2)
		var seconds: float = _time - start
		expect_equal(watch.tracks, [0, 1], "REQ-24: then the next film comes, %s" % kind)
		expect(seconds < 0.6, "REQ-24: the list went on from the same point, %s (rest %.2f s)" % [kind, seconds])
		await _wait(0.2)
		expect(player.stream_position > 0.05 and player.stream_position < 0.5, "REQ-24: the next film starts at its start, %s (at %.2f s)" % [kind, player.stream_position])
		player.free()


# REQ-25
func _test_end_of_the_list() -> void:
	for call_name: String in ["stop()", "another film", "leaving the scene"]:
		var player: VideoStreamPlayer = _add_player(_list("gallery"))
		var watch := Watch.new(player)
		player.play()
		await _wait_until(func() -> bool: return player.stream_position >= 1.7) # The next film is open already.
		match call_name:
			"stop()":
				player.stop()
			"another film":
				player.stream = load(STORY)
			"leaving the scene":
				remove_child(player)
		expect(not player.is_playing() and player.get_current_track_index() == -1, "REQ-25: %s ends the list" % call_name)
		await _wait(0.2)
		var tones: Array[float] = await _tones()
		expect(tones.max() < 0.05, "REQ-25: no sound stays behind after %s" % call_name)
		await _wait(0.4)
		expect_equal(watch.tracks, [0], "REQ-25: no other film comes after %s" % call_name)
		player.free()


# REQ-6
func _test_any_film() -> void:
	var player: VideoStreamPlayer = _add_player(_list("gallery"))
	player.transitions = _transitions(null, load("res://resources/crossfade.tres"))
	var watch := Watch.new(player)
	player.play_track(1)
	await _change_over(player)
	expect_equal(watch.tracks, [1], "REQ-6: if nothing plays, the list starts with the chosen film")
	await _wait(0.2)
	player.play_track(0)
	await _wait(0.1)
	expect(player.is_transitioning(), "REQ-6: a call changes with the transition of the lists")
	await _change_over(player)
	expect_equal(watch.tracks, [1, 0], "REQ-6: the chosen film plays")
	expect_equal(player.get_current_track_stream(), load(STUDIO), "REQ-6: and is the current one")
	player.free()


# REQ-7, REQ-8
func _test_forward_and_back() -> void:
	var player: VideoStreamPlayer = _add_player(_list("gallery"))
	player.play()
	# The amount, the film it leads to, the name of the check.
	for step: Array in [
		[1, 1, "REQ-7: one film forward"],
		[-1, 0, "REQ-7: one film back"],
		[2, 2, "REQ-7: two films forward"],
		[1, 0, "REQ-8: forward from the last film leads to the first one"],
		[-1, 2, "REQ-8: back from the first film leads to the last one"],
		[7, 0, "REQ-8: forward by more films than the list has"],
		[-8, 1, "REQ-8: back by more films than the list has"],
	]:
		await _go(player, step[0])
		expect_equal(player.get_current_track_index(), step[1], step[2])
	player.free()


# REQ-9
func _test_ends_without_a_repeat() -> void:
	var player: VideoStreamPlayer = _add_player(_list("intro"))
	var watch := Watch.new(player)
	player.play()
	await _go(player, 2)
	await _go(player, -5)
	expect_equal(watch.tracks, [0, 2, 0], "REQ-9: back stops at the first film")
	await _wait(0.3)
	await _go(player, -1)
	expect(watch.tracks.size() == 3 and player.stream_position > 0.1, "REQ-9: back at the first film lets it go on")
	await _go(player, 2)
	await _go(player, 1)
	expect(watch.finished == 1 and not player.is_playing(), "REQ-9: forward from the last film ends the list")
	expect_equal(watch.tracks, [0, 2, 0, 2], "REQ-9: and no other film starts")
	player.free()


# REQ-10
func _test_back_in_a_random_order() -> void:
	seed(1564)
	var list: VideoStreamPlaylist = _list("gallery").duplicate()
	list.shuffle = true
	var player: VideoStreamPlayer = _add_player(list)
	var watch := Watch.new(player)
	player.play()
	for i: int in 5: # Into the second round.
		await _go(player, 1)
	var forward: Array[int] = watch.tracks.duplicate()
	var back: Array[int] = forward.duplicate()
	back.reverse()
	watch.tracks.clear()
	for i: int in 5:
		await _go(player, -1)
	expect_equal(watch.tracks, back.slice(1), "REQ-10: back leads through the films that were shown, also from the last round")
	watch.tracks.clear()
	for i: int in 5:
		await _go(player, 1)
	expect_equal(watch.tracks, forward.slice(1), "REQ-10: forward leads through the same films again")
	player.free()


# REQ-12
func _test_quick_calls() -> void:
	for with_crossfade: bool in [false, true]:
		var kind: String = "with a crossfade" if with_crossfade else "with a cut"
		var player: VideoStreamPlayer = _add_player(_list("gallery"))
		if with_crossfade:
			player.transitions = _transitions(null, load("res://resources/crossfade.tres"))
		player.play()
		await _wait(0.1)
		player.play_next_track()
		player.play_next_track()
		await _change_over(player)
		expect_equal(player.get_current_track_index(), 2, "REQ-12: two quick calls lead two films further, %s" % kind)
		player.free()


# REQ-32
func _test_start_again() -> void:
	var player: VideoStreamPlayer = _add_player(_list("gallery"))
	var watch := Watch.new(player)
	player.play()
	await _go(player, 1)
	await _wait(0.5)
	player.restart_track()
	expect(player.is_playing() and player.stream_position < 0.2, "REQ-32: the film starts again (at %.2f s)" % player.stream_position)
	await _change_over(player)
	expect_equal(watch.tracks, [0, 1, 1], "REQ-32: track_changed names the same film again")
	await _go(player, 1)
	expect_equal(watch.tracks, [0, 1, 1, 2], "REQ-32: the order stays")
	player.free()


# REQ-33
func _test_end_a_film() -> void:
	var player: VideoStreamPlayer = _add_player(_list("intro"))
	player.transitions = _transitions(load("res://resources/crossfade.tres"), null)
	var watch := Watch.new(player)
	player.play()
	await _wait(0.1)
	player.finish_track()
	await _wait(0.1)
	expect(player.is_transitioning(), "REQ-33: the change is the same as at the end of the film")
	await _change_over(player)
	player.finish_track()
	await _change_over(player)
	expect_equal(watch.tracks, [0, 1, 2], "REQ-33: the next film comes")
	player.finish_track()
	expect(watch.finished == 1 and not player.is_playing(), "REQ-33: ending the last film ends the list")
	player.stream = _list("gallery")
	player.play_track(2)
	player.finish_track()
	await _change_over(player)
	expect_equal(player.get_current_track_index(), 0, "REQ-33: if the list repeats, the first film comes")
	player.free()


# REQ-34, REQ-38
func _test_calls_while_a_film_repeats() -> void:
	var list: VideoStreamPlaylist = _list("gallery").duplicate()
	list.loop_track = true
	var player: VideoStreamPlayer = _add_player(list, 4.0)
	var watch := Watch.new(player)
	player.play()
	await _go(player, 1)
	expect_equal(watch.tracks, [0, 1], "REQ-34: forward leads to the next film, also while a film repeats")
	await _wait_until(func() -> bool: return watch.tracks.size() >= 4)
	expect_equal(watch.tracks, [0, 1, 1, 1], "REQ-34: then this one repeats")
	await _wait(0.1)
	watch.tracks.clear()
	player.finish_track()
	expect(player.is_playing() and player.stream_position < 0.2, "REQ-38: ending the film starts it again (at %.2f s)" % player.stream_position)
	await _change_over(player)
	expect_equal(watch.tracks, [1], "REQ-38: the same film, once")
	player.free()


# REQ-37
func _test_calls_if_nothing_plays() -> void:
	for call_name: String in ["restart_track", "finish_track"]:
		var player: VideoStreamPlayer = _add_player(_list("intro"))
		var watch := Watch.new(player)
		player.call(call_name)
		await _change_over(player)
		expect(player.is_playing() and watch.tracks == [0], "REQ-37: if nothing plays, %s() starts the list with its first film" % call_name)
		player.free()


# REQ-37
func _test_calls_during_a_change() -> void:
	# The films that start: the first one, the one that comes in, and the one after the call.
	var expected: Dictionary[String, Array] = {"restart_track": [0, 1, 1], "finish_track": [0, 1, 2]}
	for call_name: String in expected:
		var player: VideoStreamPlayer = _add_player(_list("intro"))
		player.transitions = _transitions(null, load("res://resources/crossfade.tres"))
		var watch := Watch.new(player)
		player.play()
		await _wait(0.1)
		player.play_next_track()
		await _wait(0.2)
		expect(player.is_transitioning(), "REQ-37: a change runs before %s()" % call_name)
		player.call(call_name)
		await _change_over(player)
		expect_equal(watch.tracks, expected[call_name], "REQ-37: during a change, %s() counts for the film that comes in" % call_name)
		player.free()


# REQ-25
func _test_jump_in_time() -> void:
	var player: VideoStreamPlayer = _add_player(_list("intro"))
	var watch := Watch.new(player)
	player.play()
	await _wait_until(func() -> bool: return player.stream_position >= 1.7)
	player.stream_position = 0.5
	await _wait(0.6)
	expect_equal(watch.tracks, [0], "REQ-25: a jump in time stays in the film that plays")
	expect(player.stream_position > 0.7 and player.stream_position < 1.6, "REQ-25: it goes on from there (at %.2f s)" % player.stream_position)
	var length: float = player.get_stream_length()
	expect(length > 1.8 and length < 2.2, "REQ-25: the length is the one of the film (%.2f s)" % length)
	await _wait_until(func() -> bool: return watch.tracks.size() == 2)
	expect_equal(watch.tracks, [0, 1], "REQ-25: at its end the next film comes")
	player.free()


# REQ-14
func _test_subtitles() -> void:
	var story: VideoStream = load(STORY)
	story.subtitle_path = SUBTITLE
	var list := VideoStreamPlaylist.new()
	list.streams = [load(STUDIO), story, load(ENGINE)]
	list.loop = false
	var player: VideoStreamPlayer = _add_player(list, 2.0)
	var events: Array[String] = []
	var subtitles := SubtitlePlayer.new()
	subtitles.segment_started.connect(func(segment: SubtitleSegment) -> void: events.append("%s starts in film %d" % [segment.text, player.get_current_track_index()]))
	subtitles.segment_ended.connect(func(segment: SubtitleSegment) -> void: events.append("%s ends" % segment.text))
	add_child(subtitles)
	subtitles.sync_node = subtitles.get_path_to(player)
	var watch := Watch.new(player)
	player.play()
	await _wait_until(func() -> bool: return watch.tracks.size() == 3)
	await _wait(0.3)
	expect_equal(events, ["Story starts in film 1", "Story ends"], "REQ-14: subtitles are shown only with the film they belong to")
	story.subtitle_path = ""
	subtitles.free()
	player.free()


# REQ-15
func _test_cutscene() -> void:
	var cutscene: Cutscene = load("res://resources/intro_cutscene.tres")
	expect(cutscene.validate().is_empty() and cutscene.get_source() == Cutscene.SOURCE_VIDEO, "REQ-15: a saved list is the video of a cutscene")
	for skipped: bool in [false, true]:
		var player: VideoStreamPlayer = _add_player(null, 4.0)
		var watch := Watch.new(player)
		var events: Array[String] = []
		var cutscenes := CutscenePlayer.new()
		cutscenes.cutscene = cutscene
		cutscenes.skipped.connect(func() -> void: events.append("skipped"))
		cutscenes.finished.connect(func() -> void: events.append("finished"))
		add_child(cutscenes)
		cutscenes.video_player = cutscenes.get_path_to(player)
		cutscenes.play()
		if skipped:
			await _wait_until(func() -> bool: return watch.tracks.size() == 2)
			cutscenes.skip()
			await _wait(0.7)
			expect_equal(watch.tracks, [0, 1], "REQ-15: skipping ends the whole list")
			expect_equal(events, ["skipped", "finished"], "REQ-15: and the cutscene")
		else:
			await _wait_until(func() -> bool: return events.has("finished"))
			expect_equal(watch.tracks, [0, 1, 2], "REQ-15: the cutscene shows all films of the list")
			expect_equal(events, ["finished"], "REQ-15: it ends after the last film")
		expect(not player.is_playing() and not cutscenes.is_playing(), "REQ-15: nothing plays afterwards")
		cutscenes.free()
		player.free()


# REQ-2, REQ-4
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


# REQ-2, REQ-4
func _test_picture_in_every_frame() -> void:
	for with_crossfade: bool in [false, true]:
		var kind: String = "with crossfades" if with_crossfade else "with cuts"
		var screen := DrawableTexture2D.new()
		var player: VideoStreamPlayer = _add_player(_list("gallery"), 2.0)
		player.target_texture = screen
		player.output_mode = VideoStreamPlayer.OUTPUT_MODE_DIRECT_AND_TEXTURE
		if with_crossfade:
			player.transitions = _transitions(null, load("res://resources/crossfade.tres"))
		var watch := Watch.new(player)
		player.play()
		await _wait(0.3)
		var frames: int = 0
		var empty: Array[int] = [0, 0] # Up to the last film, and after the list started again.
		var end: float = _time + 8.0
		while watch.tracks.size() < 5 and _time < end:
			await RenderingServer.frame_post_draw
			frames += 1
			if not _is_opaque(screen.get_image()) or not _is_shown(get_viewport().get_texture().get_image()):
				empty[1 if watch.tracks.size() > 3 else 0] += 1
		expect_equal(watch.tracks, [0, 1, 2, 0, 1], "REQ-4: %s, the list starts again" % kind)
		expect(frames > 20 and empty[0] == 0, "REQ-2: %s, the player and its texture have a picture in every frame (%d of %d empty)" % [kind, empty[0], frames])
		expect_equal(empty[1], 0, "REQ-4: %s, no empty frame when the list starts again" % kind)
		player.free()


# REQ-32, REQ-38
func _test_picture_of_a_film_that_starts_again() -> void:
	var calls: Dictionary[String, String] = {"restart_track": "REQ-32", "finish_track": "REQ-38"}
	for call_name: String in calls:
		var screen := DrawableTexture2D.new()
		var list: VideoStreamPlaylist = _list("gallery").duplicate()
		list.loop_track = true
		var player: VideoStreamPlayer = _add_player(list)
		player.target_texture = screen
		player.output_mode = VideoStreamPlayer.OUTPUT_MODE_DIRECT_AND_TEXTURE
		var watch := Watch.new(player)
		player.play()
		await _wait(0.3)
		var empty: int = 0
		for i: int in 30:
			if i % 10 == 0:
				player.call(call_name)
			await RenderingServer.frame_post_draw
			if not _is_opaque(screen.get_image()) or not _is_shown(get_viewport().get_texture().get_image()):
				empty += 1
		expect_equal(watch.tracks, [0, 0, 0, 0], "%s: %s() starts the film again" % [calls[call_name], call_name])
		expect_equal(empty, 0, "%s: %s() shows no empty frame" % [calls[call_name], call_name])
		player.free()


func _add_bus() -> void:
	AudioServer.add_bus()
	var bus: int = AudioServer.bus_count - 1
	AudioServer.set_bus_name(bus, "Film")
	AudioServer.add_bus_effect(bus, _capture)


func _measure_full_volume() -> void:
	var player: VideoStreamPlayer = _add_player(load(STUDIO))
	player.play()
	await _wait(0.4)
	var tones: Array[float] = await _tones()
	_full = tones[0]
	expect(_full > 0.02, "the sound of the films can be measured (%.3f)" % _full)
	player.free()


## The strength of the three tones on the bus of the films, 1.0 is full volume.
func _tones(seconds: float = 0.1) -> Array[float]:
	_capture.clear_buffer()
	await _wait(seconds)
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


func _list(file_name: String) -> VideoStreamPlaylist:
	return load("res://resources/%s.tres" % file_name)


## A list of transitions with a rule for studio to engine and a default. Null: without it.
func _transitions(from_studio_to_engine: VideoStreamTransition, default_transition: VideoStreamTransition) -> VideoStreamTransitions:
	var transitions := VideoStreamTransitions.new()
	transitions.default_transition = default_transition
	if from_studio_to_engine != null:
		var rule := VideoStreamTransitionRule.new()
		rule.from_path = STUDIO
		rule.to_path = ENGINE
		rule.transition = from_studio_to_engine
		transitions.add_rule(rule)
	return transitions


## A player that does not play yet.
func _add_player(stream: VideoStream, speed: float = 1.0) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.process_mode = Node.PROCESS_MODE_PAUSABLE
	player.speed_scale = speed
	player.bus = "Film"
	player.stream = stream
	add_child(player)
	return player


func _is_opaque(image: Image) -> bool:
	if image == null or image.is_empty():
		return false
	var last: Vector2i = image.get_size() - Vector2i.ONE
	for pixel: Vector2i in [Vector2i.ZERO, Vector2i(last.x, 0), Vector2i(0, last.y), last, last / 2]:
		if image.get_pixelv(pixel).a < 0.99:
			return false
	return true


## Whether the window shows more than its background where the player is.
func _is_shown(window: Image) -> bool:
	var background: Color = window.get_pixel(window.get_width() - 1, window.get_height() - 1)
	for x: int in range(10, 320, 50):
		for y: int in range(10, 180, 40):
			if not window.get_pixel(x, y).is_equal_approx(background):
				return true
	return false


## Goes forward, or back with a negative amount.
func _go(player: VideoStreamPlayer, amount: int) -> void:
	if amount > 0:
		player.play_next_track(amount)
	else:
		player.play_previous_track(-amount)
	await _change_over(player)


func _change_over(player: VideoStreamPlayer) -> void:
	await _wait_until(func() -> bool: return not player.is_transitioning())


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


func _wait_until(condition: Callable, seconds: float = 8.0) -> void:
	var end: float = _time + seconds
	while _time < end and not condition.call():
		await get_tree().process_frame
