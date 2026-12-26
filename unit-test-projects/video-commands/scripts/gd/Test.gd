extends FeatureTest
## Video commands on a film player (#1602): VideoCommand, VideoCommands, VideoStreamPlayer.execute() and execute_commands().
## Same tests as scripts/cs/Test.cs. film_a and film_b are WebM, film_c is Ogg Theora, 2 s each; films.tres is a list of all three.
## Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.

const FILM_A := "res://resources/film_a.webm"
const FILM_B := "res://resources/film_b.webm"
const FILMS := "res://resources/films.tres"
const FADE := "res://resources/fade_black.tres"
const REMOTE := "res://resources/remote.csv"

var _log: ErrorLog = ErrorLog.new()
var _time: float = 0.0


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


func _process(delta: float) -> void:
	_time += delta


func _run_tests() -> void:
	OS.add_logger(_log)
	await _test_same_as_the_calls()
	await _test_list()
	await _test_play()
	await _test_stop_pause_resume_toggle()
	await _test_next_and_previous()
	await _test_track_by_number()
	await _test_restart_and_finish()
	await _test_seek()
	await _test_volume()
	await _test_transition()
	await _test_find_command()
	await _test_by_name()
	await _test_no_work_while_idle()
	expect_equal(_log.take(), "", "no other error or warning")
	OS.remove_logger(_log)


func _test_same_as_the_calls() -> void:
	var film: VideoStream = load(FILM_B)
	var fade: VideoStreamTransition = load(FADE)
	var play_film: Callable = func(player: VideoStreamPlayer) -> void:
		player.stream = film
		player.play()
		player.stream_position = 0.5
	var cases: Array[Array] = [
		["Play", _command(VideoCommand.COMMAND_PLAY, {"stream_path": FILM_B, "position": 0.5}), play_film],
		["Stop", _command(VideoCommand.COMMAND_STOP), func(player: VideoStreamPlayer) -> void: player.stop()],
		["Pause", _command(VideoCommand.COMMAND_PAUSE), func(player: VideoStreamPlayer) -> void: player.paused = true],
		["Resume", _command(VideoCommand.COMMAND_RESUME), func(player: VideoStreamPlayer) -> void: player.paused = false],
		["Toggle", _command(VideoCommand.COMMAND_TOGGLE), func(player: VideoStreamPlayer) -> void: player.stop()],
		["Play Track", _command(VideoCommand.COMMAND_PLAY_TRACK, {"track_index": 2}), func(player: VideoStreamPlayer) -> void: player.play_track(2)],
		["Play Next", _command(VideoCommand.COMMAND_PLAY_NEXT), func(player: VideoStreamPlayer) -> void: player.play_next_track()],
		["Play Previous", _command(VideoCommand.COMMAND_PLAY_PREVIOUS), func(player: VideoStreamPlayer) -> void: player.play_previous_track()],
		["Set Volume", _command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -12.0}), func(player: VideoStreamPlayer) -> void: player.volume_db = -12.0],
		["Set Speed", _command(VideoCommand.COMMAND_SET_SPEED, {"speed_scale": 0.5}), func(player: VideoStreamPlayer) -> void: player.speed_scale = 0.5],
		["Seek", _command(VideoCommand.COMMAND_SEEK, {"position": 1.0}), func(player: VideoStreamPlayer) -> void: player.stream_position = 1.0],
		["Restart Track", _command(VideoCommand.COMMAND_RESTART_TRACK), func(player: VideoStreamPlayer) -> void: player.restart_track()],
		["Finish Track", _command(VideoCommand.COMMAND_FINISH_TRACK), func(player: VideoStreamPlayer) -> void: player.finish_track()],
		["Transition To", _command(VideoCommand.COMMAND_TRANSITION_TO, {"stream_path": FILM_B, "transition_path": FADE}), func(player: VideoStreamPlayer) -> void: player.transition_to(film, fade)],
	]
	expect_equal(cases.size(), 14, "REQ-1: every command is compared")
	for case: Array in cases:
		var with_command: VideoStreamPlayer = _add_player(FILMS)
		var with_call: VideoStreamPlayer = _add_player(FILMS)
		await _wait(0.4)
		if case[0] == "Resume":
			with_command.paused = true
			with_call.paused = true
		expect_equal(with_command.execute(case[1]), OK, "REQ-1: '%s' runs" % case[0])
		case[2].call(with_call)
		expect_equal(_state(with_command), _state(with_call), "REQ-1: '%s' does the same as its call" % case[0])
		await _wait(0.2)
		expect_equal(_state(with_command), _state(with_call), "REQ-1: '%s' is still the same 0.2 s later" % case[0])
		var positions: Array[float] = [with_command.stream_position, with_call.stream_position]
		expect(absf(positions[0] - positions[1]) < 0.15, "REQ-1: '%s' is at the same place of the film (%.2f and %.2f)" % [case[0], positions[0], positions[1]])
		if case[0] == "Transition To":
			await _wait_until(func() -> bool: return not with_command.is_transitioning() and not with_call.is_transitioning())
			expect(with_command.stream == film and with_call.stream == film, "REQ-1: 'Transition To' ends at the same film")
		with_command.free()
		with_call.free()


func _test_list() -> void:
	var player: VideoStreamPlayer = _add_player(FILMS)
	await _wait(0.2)
	var list := VideoCommands.new()
	list.add_command(_command(VideoCommand.COMMAND_PLAY_TRACK, {"track_index": 0}))
	list.add_command(_command(VideoCommand.COMMAND_PLAY_NEXT))
	list.add_command(_command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -3.0}))
	list.add_command(_command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -6.0}))
	expect_equal(list.commands.size(), 4, "REQ-2: add_command() adds at the end")
	expect_equal(player.execute_commands(list), OK, "REQ-2: a list without a mistake gives OK")
	_expect_volume(player, -6.0, "REQ-2: the last volume counts, so the order is kept")
	await _wait_until(func() -> bool: return player.get_current_track_index() == 1)
	expect_equal(player.get_current_track_index(), 1, "REQ-2: first film 0, then the next one")

	list = VideoCommands.new()
	list.add_command(_command(VideoCommand.COMMAND_SET_SPEED, {"speed_scale": 0.0}))
	list.add_command(_command(VideoCommand.COMMAND_PLAY, {"stream_path": "res://resources/missing.webm"}))
	list.add_command(_command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -9.0}))
	print("  expected errors: a speed of 0 and a missing file")
	expect_equal(player.execute_commands(list), ERR_INVALID_PARAMETER, "REQ-2: the first error comes back")
	var errors: String = _log.take()
	expect(errors.contains("'Set Speed' needs a speed above 0, got 0."), "REQ-2: the message names the speed")
	expect(errors.contains("res://resources/missing.webm"), "REQ-2: the second mistake gives its error too")
	_expect_volume(player, -9.0, "REQ-2: the commands after a mistake still run")
	expect(player.is_playing() and player.speed_scale == 1.0, "REQ-2: a command with a mistake changes nothing")
	player.free()


func _test_play() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A, false)
	expect_equal(player.execute(_command(VideoCommand.COMMAND_PLAY, {"stream_path": FILM_B, "position": 1.0})), OK, "REQ-3: Play runs with a path")
	expect_equal(player.stream.resource_path, FILM_B, "REQ-3: the film of the path is set")
	await _wait(0.2)
	expect(player.is_playing(), "REQ-3: it plays")
	expect(player.stream_position > 0.8 and player.stream_position < 1.6, "REQ-3: from the position (now at %.2f s)" % player.stream_position)
	player.stop()
	expect_equal(player.execute(_command(VideoCommand.COMMAND_PLAY, {"position": 0.5})), OK, "REQ-3: Play runs without a path")
	expect_equal(player.stream.resource_path, FILM_B, "REQ-3: the film that is set stays")
	await _wait(0.2)
	expect(player.is_playing(), "REQ-3: and plays")
	expect(player.stream_position > 0.3 and player.stream_position < 1.1, "REQ-3: from the position (now at %.2f s)" % player.stream_position)
	player.free()


func _test_stop_pause_resume_toggle() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	await _wait(0.2)
	player.execute(_command(VideoCommand.COMMAND_PAUSE))
	expect(player.paused, "REQ-4: Pause pauses")
	player.execute(_command(VideoCommand.COMMAND_RESUME))
	expect(not player.paused and player.is_playing(), "REQ-4: Resume goes on")
	player.execute(_command(VideoCommand.COMMAND_STOP))
	expect(not player.is_playing(), "REQ-4: Stop stops")
	var toggle: VideoCommand = _command(VideoCommand.COMMAND_TOGGLE)
	player.execute(toggle)
	expect(player.is_playing(), "REQ-4: Toggle plays a stopped player")
	player.execute(toggle)
	expect(not player.is_playing(), "REQ-4: Toggle stops a player that plays")
	player.play()
	player.paused = true
	player.execute(toggle)
	expect(not player.is_playing(), "REQ-4: Toggle stops a paused player")
	player.free()


func _test_next_and_previous() -> void:
	var player: VideoStreamPlayer = _add_player(FILMS)
	await _wait(0.2)
	await _expect_track(player, VideoCommand.COMMAND_PLAY_NEXT, 1, "REQ-5: Play Next goes one film forward")
	await _expect_track(player, VideoCommand.COMMAND_PLAY_NEXT, 2, "REQ-5: and one more")
	await _expect_track(player, VideoCommand.COMMAND_PLAY_PREVIOUS, 1, "REQ-5: Play Previous goes one film back")
	player.free()


func _test_track_by_number() -> void:
	var player: VideoStreamPlayer = _add_player(FILMS)
	await _wait(0.2)
	expect_equal(player.execute(_command(VideoCommand.COMMAND_PLAY_TRACK, {"track_index": 2})), OK, "REQ-6: Play Track runs")
	await _wait_until(func() -> bool: return player.get_current_track_index() == 2)
	expect_equal(player.get_current_track_index(), 2, "REQ-6: the film with this number plays")
	player.free()


func _test_restart_and_finish() -> void:
	var films: VideoStreamPlaylist = load(FILMS).duplicate()
	films.loop = false
	var player: VideoStreamPlayer = _add_player(FILMS, false)
	player.stream = films
	var finished: Array[int] = [0]
	player.finished.connect(func() -> void: finished[0] += 1)
	player.play()
	await _wait(1.0)
	player.execute(_command(VideoCommand.COMMAND_RESTART_TRACK))
	await _wait(0.1)
	expect(player.stream_position < 0.6, "REQ-7: Restart Track starts the film again (now at %.2f s)" % player.stream_position)
	expect_equal(player.get_current_track_index(), 0, "REQ-7: it is the same film")
	await _expect_track(player, VideoCommand.COMMAND_FINISH_TRACK, 1, "REQ-7: Finish Track ends the film, the next one comes")
	await _expect_track(player, VideoCommand.COMMAND_FINISH_TRACK, 2, "REQ-7: and again")
	player.execute(_command(VideoCommand.COMMAND_FINISH_TRACK))
	await _wait_until(func() -> bool: return finished[0] > 0)
	expect_equal(finished[0], 1, "REQ-7: at the last film without loop, the list is over")
	expect(not player.is_playing(), "REQ-7: and the player stops")
	player.free()


func _test_seek() -> void:
	var player: VideoStreamPlayer = _add_player(FILM_A)
	await _wait(0.2)
	expect_equal(player.execute(_command(VideoCommand.COMMAND_SEEK, {"position": 1.2})), OK, "REQ-9: Seek runs")
	await _wait(0.1)
	expect(player.stream_position > 1.0 and player.stream_position < 1.7, "REQ-9: the film is at the time (now at %.2f s)" % player.stream_position)
	expect(player.is_playing(), "REQ-9: and goes on")
	player.free()


func _test_volume() -> void:
	var player: VideoStreamPlayer = _add_player(FILMS)
	expect_equal(player.execute(_command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -20.0, "fade_time": 1.0})), OK, "REQ-10: Set Volume runs")
	expect(player.volume_db > -2.0, "REQ-10: the move starts where the volume stands (%.1f dB)" % player.volume_db)
	await _wait(0.5)
	expect(player.volume_db < -7.0 and player.volume_db > -13.0, "REQ-10: it is on its way at half of the time (%.1f dB)" % player.volume_db)
	await _wait(0.7)
	_expect_volume(player, -20.0, "REQ-10: it ends exactly at the volume")
	player.execute(_command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -5.0, "fade_time": -1.0}))
	_expect_volume(player, -5.0, "REQ-10: a negative time sets it at once")
	player.free()


func _test_transition() -> void:
	var film: VideoStream = load(FILM_B)
	var player: VideoStreamPlayer = _add_player(FILM_A)
	var old: VideoStream = player.stream
	await _wait(0.2)
	expect_equal(player.execute(_command(VideoCommand.COMMAND_TRANSITION_TO, {"stream_path": FILM_B, "transition_path": FADE})), OK, "REQ-14: Transition To runs with a transition")
	expect(player.is_transitioning() and player.stream == old, "REQ-14: the old film fades out first, as fade_black.tres says")
	await _wait_until(func() -> bool: return not player.is_transitioning())
	expect(player.stream == film and player.is_playing(), "REQ-14: then the new film plays")
	player.free()

	player = _add_player(FILM_A)
	old = player.stream
	player.transitions = VideoStreamTransitions.new()
	player.transitions.default_transition = load(FADE)
	await _wait(0.2)
	expect_equal(player.execute(_command(VideoCommand.COMMAND_TRANSITION_TO, {"stream_path": FILM_B})), OK, "REQ-14: Transition To runs without a transition")
	expect(player.is_transitioning() and player.stream == old, "REQ-14: the list of the player gives the fade through black")
	await _wait_until(func() -> bool: return not player.is_transitioning())
	expect(player.stream == film, "REQ-14: and the new film is there at the end")
	player.free()


func _test_find_command() -> void:
	var commands: Array[VideoCommand] = []
	expect_equal(CSVDeserializer.deserialize_from_file_into(REMOTE, commands), OK, "REQ-19: the CSV file gives video commands")
	var remote := VideoCommands.new()
	remote.commands = commands
	var kinds: Dictionary[StringName, VideoCommand.Command] = {
		&"restart": VideoCommand.COMMAND_RESTART_TRACK,
		&"back": VideoCommand.COMMAND_PLAY_PREVIOUS,
		&"skip": VideoCommand.COMMAND_PLAY_NEXT,
		&"end": VideoCommand.COMMAND_FINISH_TRACK,
	}
	for command_name: StringName in kinds:
		var command: VideoCommand = remote.find_command(command_name)
		expect(command != null and command.command == kinds[command_name], "REQ-19: '%s' is found by its name" % command_name)
	expect(remote.find_command(&"louder") == null, "REQ-19: a name that no command has gives null")
	expect(remote.find_command(&"") == null, "REQ-19: an empty name gives null")
	remote.add_command(_command(VideoCommand.COMMAND_STOP, {"command_name": &"skip"}))
	expect(remote.find_command(&"skip").command == VideoCommand.COMMAND_PLAY_NEXT, "REQ-19: the first of two equal names is found")
	var player: VideoStreamPlayer = _add_player(FILMS)
	await _wait(0.2)
	expect_equal(player.execute(remote.find_command(&"skip")), OK, "REQ-19: the found command runs")
	await _wait_until(func() -> bool: return player.get_current_track_index() == 1)
	expect_equal(player.get_current_track_index(), 1, "REQ-19: and shows the next film")
	player.free()


## As the C++ of the guide does: every name as text.
func _test_by_name() -> void:
	var player: Node = _add_player(FILM_A)
	var command: Resource = ClassDB.instantiate("VideoCommand")
	command.set("command", 8)
	command.set("volume_db", -12.0)
	expect_equal(player.call("execute", command), OK, "REQ-22: execute() runs by its name")
	_expect_volume(player, -12.0, "REQ-22: with the values set by name")
	command.set("volume_db", -3.0)
	var list: Resource = ClassDB.instantiate("VideoCommands")
	list.call("add_command", command)
	expect_equal(player.call("execute_commands", list), OK, "REQ-22: execute_commands() runs by its name")
	_expect_volume(player, -3.0, "REQ-22: and runs the list")
	player.free()


func _test_no_work_while_idle() -> void:
	var untouched: VideoStreamPlayer = _add_player(FILM_A, false)
	var player: VideoStreamPlayer = _add_player(FILM_A, false)
	expect_equal(player.is_processing_internal(), untouched.is_processing_internal(), "REQ-23: a player without a command does no extra work")
	player.execute(_command(VideoCommand.COMMAND_SET_VOLUME, {"volume_db": -20.0, "fade_time": 0.2}))
	await _wait(0.5)
	_expect_volume(player, -20.0, "REQ-23: a volume move runs on a stopped player too")
	expect_equal(player.is_processing_internal(), untouched.is_processing_internal(), "REQ-23: after the move the player does no extra work")
	player.free()
	untouched.free()


func _command(kind: VideoCommand.Command, values: Dictionary = {}) -> VideoCommand:
	var command := VideoCommand.new()
	command.command = kind
	for key: String in values:
		command.set(key, values[key])
	return command


func _add_player(path: String, playing: bool = true) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.stream = load(path)
	add_child(player)
	if playing:
		player.play()
	return player


## What a command can change, without the position: that one moves on between two calls.
func _state(player: VideoStreamPlayer) -> String:
	return "playing %s, paused %s, film %s, track %d, %.1f dB, speed %.1f, change %s" % [player.is_playing(), player.paused, player.stream.resource_path.get_file(), player.get_current_track_index(), player.volume_db, player.speed_scale, player.is_transitioning()]


func _expect_track(player: VideoStreamPlayer, kind: VideoCommand.Command, index: int, message: String) -> void:
	player.execute(_command(kind))
	await _wait_until(func() -> bool: return player.get_current_track_index() == index)
	expect_equal(player.get_current_track_index(), index, message)


## The player keeps the volume linear, so its value in dB is not exact to the last digit.
func _expect_volume(player: Node, volume_db: float, message: String) -> void:
	var now: float = player.get("volume_db")
	expect(absf(now - volume_db) < 0.001, "%s (expected %s dB, got %s dB)" % [message, volume_db, now])


func _wait(seconds: float) -> void:
	var end: float = _time + seconds
	while _time < end:
		await get_tree().process_frame


## Gives up after 3 seconds; the check after it is red then.
func _wait_until(condition: Callable) -> void:
	var end: float = _time + 3.0
	while not condition.call() and _time < end:
		await get_tree().process_frame
