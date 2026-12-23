extends FeatureTest
## Full API test of Controlling All Audio Players (AudioStreamPlayerServer and AudioCommand on players).
## Same tests as scripts/cs/Test.cs, then SilentCutscene of the GDExtension in native/. It checks state, not sound.
## Some checks print an ERROR or a WARNING by design. The last check fails if there was one that no check expects.

const DATA_DIR: String = "user://controlling-all-audio-players"


## Keeps the text of every error and warning.
class ErrorLog extends Logger:
	var _lines: PackedStringArray = []
	var _mutex: Mutex = Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		_lines.append(code if rationale.is_empty() else rationale)
		_mutex.unlock()

	## Returns the lines since the last call.
	func take() -> PackedStringArray:
		_mutex.lock()
		var taken: PackedStringArray = _lines.duplicate()
		_lines.clear()
		_mutex.unlock()
		return taken


## The level of the guide, step 4.
class MusicLevel extends Node:
	var music: AudioStream

	func _ready() -> void:
		var player: AudioStreamPlayer = AudioStreamPlayerServer.get_or_add_global_player(&"Music")
		if player.stream != music:
			player.crossfade_to(music, 2.0)


var _errors: ErrorLog = ErrorLog.new()
var _heard: PackedStringArray = []
var _song: AudioStreamWAV = _silence(30.0)
var _level: Node
var _house: Node
var _radio: AudioStreamPlayer
var _fridge: AudioStreamPlayer
var _goblin_steps: AudioStreamPlayer
var _orc_steps: AudioStreamPlayer


func _run_tests() -> void:
	OS.add_logger(_errors)
	AudioStreamPlayerServer.playing_changed.connect(_on_playing_changed)
	_test_first_scene() # Before the first await: still inside _ready() of the first scene.
	await get_tree().process_frame
	await _test_scene_change()
	var tests: Array[Callable] = [
		_test_list, _test_leave_and_free, _test_rename_and_move, _test_patterns, _test_playing_players, _test_control,
		_test_2d_and_3d, _test_fade_out, _test_nothing_found, _test_wrong_input, _test_signal, _test_running_sound,
		_test_command_file, _test_command_types, _test_command_errors, _test_cutscene,
	]
	for test: Callable in tests:
		_new_level()
		# A script error ends a test early, without a FAIL.
		expect((await test.call()) == true, "%s ran to its end" % test.get_method())
	_level.free()
	expect_equal("\n".join(_errors.take()), "", "no other error or warning")
	AudioStreamPlayerServer.playing_changed.disconnect(_on_playing_changed)
	OS.remove_logger(_errors)


func _silence(seconds: float) -> AudioStreamWAV:
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	var data := PackedByteArray()
	data.resize(int(seconds * 44100.0) * 2)
	wav.data = data
	return wav


func _add_node(parent: Node, node_name: String) -> Node:
	var node := Node.new()
	node.name = node_name
	parent.add_child(node)
	return node


func _add_player(parent: Node, player_name: String) -> AudioStreamPlayer:
	var player := AudioStreamPlayer.new()
	player.name = player_name
	player.stream = _song
	parent.add_child(player)
	return player


## The level of the guide, silent.
func _new_level() -> void:
	if _level != null:
		_level.free()
	_level = _add_node(get_tree().root, "Level")
	_house = _add_node(_level, "House")
	_radio = _add_player(_house, "Radio")
	_fridge = _add_player(_house, "Fridge")
	_goblin_steps = _add_player(_add_node(_level, "Goblin"), "Steps")
	_orc_steps = _add_player(_add_node(_level, "Orc"), "Steps")
	_take_heard()


func _on_playing_changed(player: Node, playing: bool) -> void:
	_heard.append("%s %s" % [player.name, playing])


## The calls of playing_changed since the last call.
func _take_heard() -> String:
	var taken: String = ", ".join(_heard)
	_heard.clear()
	return taken


func _wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout


func _command(type: AudioCommand.Command, channel: StringName) -> AudioCommand:
	var command := AudioCommand.new()
	command.command = type
	command.channel = channel
	return command


# REQ-18
func _test_first_scene() -> void:
	var music: AudioStreamPlayer = AudioStreamPlayerServer.get_or_add_global_player(&"Music")
	expect_equal(str(music.get_path()), "/root/GlobalPlayers/Music", "REQ-18: a global player exists in the first _ready()")
	expect(music.stream == null, "REQ-18: a new global player has no stream")
	music.stream = _song
	expect_equal(AudioStreamPlayerServer.play("Music"), 1, "REQ-18: the music starts in the first _ready()")
	expect(music.playing, "REQ-18: the music plays")


# REQ-16, REQ-17
func _test_scene_change() -> void:
	get_tree().current_scene = null # This test stays in the tree when the scene changes.
	var music: AudioStreamPlayer = AudioStreamPlayerServer.get_or_add_global_player(&"Music")
	var playback: AudioStreamPlayback = music.get_stream_playback()
	_take_heard()
	await _change_level(_song)
	expect_equal(_take_heard(), "Birds true", "REQ-16: the forest starts, the music has no gap")
	await _change_level(_song)
	expect_equal(_take_heard(), "Birds false, Birds true", "REQ-16: only the players of the old scene stop")
	expect(music.playing and music.get_stream_playback() == playback, "REQ-16: the same playback goes on")
	var other_song: AudioStreamWAV = _silence(30.0)
	await _change_level(other_song)
	expect_equal(_take_heard(), "Birds false, Birds true", "REQ-16: another song has no gap")
	expect(music.stream == other_song and music.is_fading(), "REQ-16: another song cross-fades")
	await _change_level(_song)
	expect(AudioStreamPlayerServer.get_or_add_global_player(&"Music") == music, "REQ-17: back in the forest it is the same player")
	expect_equal(AudioStreamPlayerServer.find_players("Music"), [music], "REQ-17: there is only one music player")
	get_tree().unload_current_scene()
	music.free()
	expect(AudioStreamPlayerServer.get_players().is_empty(), "REQ-2: a freed global player is not in the list")


func _change_level(music: AudioStream) -> void:
	var level := MusicLevel.new()
	level.music = music
	_add_player(level, "Birds").autoplay = true
	get_tree().change_scene_to_node(level)
	await get_tree().scene_changed


func _test_list() -> bool:
	expect_equal(AudioStreamPlayerServer.get_players(), [_radio, _fridge, _goblin_steps, _orc_steps], "REQ-1: every player is in the list, in the order of entering")
	var door_2d := AudioStreamPlayer2D.new()
	_level.add_child(door_2d)
	var door_3d := AudioStreamPlayer3D.new()
	_level.add_child(door_3d)
	expect_equal(AudioStreamPlayerServer.get_players().slice(4), [door_2d, door_3d], "REQ-1: 2D and 3D players too")
	return true


func _test_leave_and_free() -> bool:
	_house.remove_child(_radio)
	expect(AudioStreamPlayerServer.find_player("Radio") == null, "REQ-2: a player outside the tree is not found")
	_house.add_child(_radio)
	expect(AudioStreamPlayerServer.find_player("Radio") == _radio, "REQ-2: back in the tree it is found")
	_goblin_steps.play()
	_goblin_steps.free()
	expect_equal(AudioStreamPlayerServer.find_players("Steps"), [_orc_steps], "REQ-2: a freed player is gone")
	expect(AudioStreamPlayerServer.get_playing_players().is_empty(), "REQ-2: a freed player does no harm")
	return true


func _test_rename_and_move() -> bool:
	_radio.name = "Speaker"
	expect(AudioStreamPlayerServer.find_player("Speaker") == _radio, "REQ-3: found under the new name")
	expect(AudioStreamPlayerServer.find_player("Radio") == null, "REQ-3: not under the old name")
	_radio.reparent(_add_node(_level, "Cave"))
	expect(AudioStreamPlayerServer.find_player("/root/Level/Cave/Speaker") == _radio, "REQ-3: found under the new path")
	expect(AudioStreamPlayerServer.find_player("/root/Level/House/Speaker") == null, "REQ-3: not under the old path")
	return true


func _test_patterns() -> bool:
	expect_equal(AudioStreamPlayerServer.find_players("Steps"), [_goblin_steps, _orc_steps], "REQ-4: a name finds all players with it")
	expect(AudioStreamPlayerServer.find_player("Steps") == _goblin_steps, "REQ-4: find_player gives the first one")
	expect(AudioStreamPlayerServer.find_players("steps").is_empty(), "REQ-4: upper and lower case matter")
	expect_equal(AudioStreamPlayerServer.find_players("/root/Level/Orc/Steps"), [_orc_steps], "REQ-5: a path finds one player")
	expect(AudioStreamPlayerServer.find_player(_radio.get_path()) == _radio, "REQ-5: a NodePath works too")
	var radio_2: AudioStreamPlayer = _add_player(_house, "Radio2")
	expect_equal(AudioStreamPlayerServer.find_players("Radio*"), [_radio, radio_2], "REQ-6: * is any text, also none")
	expect_equal(AudioStreamPlayerServer.find_players("Radio?"), [radio_2], "REQ-6: ? is one character")
	expect_equal(AudioStreamPlayerServer.find_players("/root/Level/House/*"), [_radio, _fridge, radio_2], "REQ-6: a path with an open end")
	expect_equal(AudioStreamPlayerServer.find_players("*/House/Radio"), [_radio], "REQ-6: a path with an open start")
	return true


func _test_playing_players() -> bool:
	expect(AudioStreamPlayerServer.get_playing_players().is_empty(), "REQ-7: nothing plays")
	_radio.play()
	_orc_steps.play()
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_radio, _orc_steps], "REQ-7: only those that play")
	_radio.stream_paused = true
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_orc_steps], "REQ-7: a paused one is left out")
	expect_equal(AudioStreamPlayerServer.get_players().size(), 4, "REQ-7: all players")
	return true


func _test_control() -> bool:
	_fridge.stream = null
	expect_equal(AudioStreamPlayerServer.play("*"), 3, "REQ-8: play skips a player without a stream")
	expect_equal(AudioStreamPlayerServer.pause("/root/Level/House/*"), 1, "REQ-8: pause counts only playing players")
	expect(_radio.stream_paused, "REQ-8: the radio is paused")
	expect_equal(AudioStreamPlayerServer.pause("Radio"), 0, "REQ-8: a paused player is not paused again")
	expect_equal(AudioStreamPlayerServer.resume("*"), 1, "REQ-8: resume counts only paused players")
	expect(_radio.playing and not _radio.stream_paused, "REQ-8: the radio plays again")
	expect_equal(AudioStreamPlayerServer.stop("Steps"), 2, "REQ-8: stop reaches both enemies")
	expect_equal(AudioStreamPlayerServer.stop("Steps"), 0, "REQ-8: a silent player is not stopped again")
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_radio], "REQ-8: the radio was not touched")
	return true


func _test_2d_and_3d() -> bool:
	var door_2d := AudioStreamPlayer2D.new()
	var door_3d := AudioStreamPlayer3D.new()
	for door: Node in [door_2d, door_3d]:
		door.name = "Door"
		door.set(&"stream", _song)
		_add_node(_level, "Room").add_child(door)
	expect_equal(AudioStreamPlayerServer.play("Door"), 2, "REQ-8: play reaches 2D and 3D players")
	expect(door_2d.playing and door_3d.playing, "REQ-8: both doors play")
	expect_equal(AudioStreamPlayerServer.stop("Door"), 2, "REQ-8: stop reaches 2D and 3D players")
	expect(not door_2d.playing and not door_3d.playing, "REQ-8: both doors are silent")
	return true


func _test_fade_out() -> bool:
	AudioStreamPlayerServer.play("Steps")
	_orc_steps.stream_paused = true
	expect_equal(AudioStreamPlayerServer.stop("Steps", 0.2), 2, "REQ-9: stop with a fade counts both")
	expect(not _orc_steps.has_stream_playback(), "REQ-9: a paused player stops at once")
	expect(_goblin_steps.is_fading(), "REQ-9: a playing one fades out")
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_goblin_steps], "REQ-9: it still plays while it fades")
	await _wait(0.5)
	expect(not _goblin_steps.has_stream_playback(), "REQ-9: it stops at the end of the fade")
	return true


func _test_nothing_found() -> bool:
	expect(AudioStreamPlayerServer.find_player("Dragon") == null, "REQ-10: find_player gives null")
	expect(AudioStreamPlayerServer.find_players("/root/Level/Dragon").is_empty(), "REQ-10: find_players gives an empty list")
	for method: Callable in [AudioStreamPlayerServer.play, AudioStreamPlayerServer.stop, AudioStreamPlayerServer.pause, AudioStreamPlayerServer.resume]:
		expect_equal(method.call("Dragon"), 0, "REQ-10: %s gives 0" % method.get_method())
	expect(_errors.take().is_empty(), "REQ-10: nothing found is no error")
	return true


func _test_wrong_input() -> bool:
	_radio.play()
	for method: Callable in [AudioStreamPlayerServer.find_player, AudioStreamPlayerServer.find_players, AudioStreamPlayerServer.play, AudioStreamPlayerServer.stop, AudioStreamPlayerServer.pause, AudioStreamPlayerServer.resume]:
		for pattern: String in ["", "House/Radio"]:
			expect(not method.call(pattern), "REQ-11: %s(\"%s\") gives nothing" % [method.get_method(), pattern])
			expect_equal(_errors.take().size(), 1, "REQ-11: %s(\"%s\") gives one error" % [method.get_method(), pattern])
	expect_equal(AudioStreamPlayerServer.play("Steps", -1.0), 0, "REQ-11: a negative position plays nothing")
	expect_equal(_errors.take().size(), 1, "REQ-11: a negative position gives an error")
	for wrong_name: StringName in [&"", &"Music/Forest"]:
		expect(AudioStreamPlayerServer.get_or_add_global_player(wrong_name) == null, "REQ-11: no global player \"%s\"" % wrong_name)
		expect_equal(_errors.take().size(), 1, "REQ-11: the name \"%s\" gives an error" % wrong_name)
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_radio], "REQ-11: nothing changed")
	expect_equal(AudioStreamPlayerServer.get_players().size(), 4, "REQ-11: no player was added")
	return true


func _test_signal() -> bool:
	_radio.playing_changed.connect(func(playing: bool) -> void: _heard.append("own %s" % playing))
	_radio.play()
	expect_equal(_take_heard(), "own true, Radio true", "REQ-12: a start, right after the signal of the player")
	_radio.play()
	expect_equal(_take_heard(), "", "REQ-12: nothing if it plays already")
	_radio.stream_paused = true
	expect_equal(_take_heard(), "own false, Radio false", "REQ-12: a pause")
	_radio.stream_paused = false
	expect_equal(_take_heard(), "own true, Radio true", "REQ-12: the end of the pause")
	_radio.stop()
	expect_equal(_take_heard(), "own false, Radio false", "REQ-12: a stop")
	_orc_steps.play()
	_orc_steps.get_parent().remove_child(_orc_steps)
	expect_equal(_take_heard(), "Steps true, Steps false", "REQ-12: a player that leaves the tree")
	_orc_steps.free()
	return true


## A browser plays only after the first click, so these checks need another platform.
func _test_running_sound() -> bool:
	if OS.has_feature("web"):
		print("  SKIP  the position and the end of a sound (web)")
		return true
	AudioStreamPlayerServer.play("Fridge", 5.0)
	expect(_fridge.get_playback_position() >= 4.9, "REQ-8: play starts at the position")
	_take_heard()
	_radio.stream = _silence(0.05)
	_radio.play()
	var deadline: int = Time.get_ticks_msec() + 5000
	while _radio.has_stream_playback() and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	expect_equal(_take_heard(), "Radio true, Radio false", "REQ-12: the end of the sound")
	return true


func _test_command_file() -> bool:
	DirAccess.make_dir_recursive_absolute(DATA_DIR)
	var song_path: String = DATA_DIR.path_join("boss.tres")
	ResourceSaver.save(_silence(30.0), song_path)
	var csv_path: String = DATA_DIR.path_join("cutscene.csv")
	var file: FileAccess = FileAccess.open(csv_path, FileAccess.WRITE)
	file.store_line("command_name,channel,command,stream_path,volume_db,fade_time")
	file.store_line("quiet_steps,Steps,Set Volume,,-18.0,0.0")
	file.store_line("radio_off,/root/Level/House/Radio,Fade Out,,0.0,0.2")
	file.store_line("boss_music,Fridge,Cross Fade,%s,0.0,0.2" % song_path)
	file.close()
	var commands: Array[AudioCommand] = []
	if not expect_equal(CSVDeserializer.deserialize_from_file_into(csv_path, commands), OK, "REQ-13: the CSV file gives audio commands"):
		return true
	var sounds := AudioCommands.new()
	sounds.commands = commands
	AudioStreamPlayerServer.play("*")
	expect_equal(AudioStreamPlayerServer.execute(sounds.find_command(&"quiet_steps")), OK, "REQ-13: execute runs one command of the file")
	expect(_goblin_steps.volume_db == -18.0 and _orc_steps.volume_db == -18.0, "REQ-13: by name, both enemies are quiet")
	expect(not _radio.is_fading(), "REQ-13: the other commands did not run")
	expect_equal(AudioStreamPlayerServer.execute_commands(sounds), OK, "REQ-13: execute_commands runs the file")
	expect(_radio.is_fading(), "REQ-13: by path, the radio fades out")
	expect(_fridge.stream.resource_path == song_path, "REQ-13: the fridge has the stream of the file")
	await _wait(0.5)
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_fridge, _goblin_steps, _orc_steps], "REQ-13: the radio is off")
	DirAccess.remove_absolute(csv_path)
	DirAccess.remove_absolute(song_path)
	return true


func _test_command_types() -> bool:
	# Each command and how many of the four players play after it.
	var steps: Array[Vector2i] = [
		Vector2i(AudioCommand.COMMAND_PLAY, 4), Vector2i(AudioCommand.COMMAND_PAUSE, 0),
		Vector2i(AudioCommand.COMMAND_RESUME, 4), Vector2i(AudioCommand.COMMAND_TOGGLE, 0),
		Vector2i(AudioCommand.COMMAND_TOGGLE, 4), Vector2i(AudioCommand.COMMAND_SEEK, 4),
		Vector2i(AudioCommand.COMMAND_STOP, 0), Vector2i(AudioCommand.COMMAND_FADE_IN, 4),
		Vector2i(AudioCommand.COMMAND_STOP_ALL, 0),
	]
	for step: Vector2i in steps:
		expect_equal(AudioStreamPlayerServer.execute(_command(step.x as AudioCommand.Command, &"*")), OK, "REQ-13: command %d runs" % step.x)
		expect_equal(AudioStreamPlayerServer.get_playing_players().size(), step.y, "REQ-13: playing players after command %d" % step.x)
	var pitch: AudioCommand = _command(AudioCommand.COMMAND_SET_PITCH, &"Radio")
	pitch.pitch_scale = 0.5
	AudioStreamPlayerServer.execute(pitch)
	expect_equal(_radio.pitch_scale, 0.5, "REQ-13: Set Pitch")
	return true


func _test_command_errors() -> bool:
	var volume: AudioCommand = _command(AudioCommand.COMMAND_SET_VOLUME, &"Steps")
	volume.volume_db = -6.0
	var list := AudioCommands.new()
	list.add_command(_command(AudioCommand.COMMAND_PLAY, &"Radio"))
	list.add_command(_command(AudioCommand.COMMAND_PLAY_NEXT, &"Radio"))
	list.add_command(volume)
	expect_equal(AudioStreamPlayerServer.execute_commands(list), ERR_UNAVAILABLE, "REQ-14: a queue command gives an error")
	expect("AudioMixerServer" in "\n".join(_errors.take()), "REQ-14: the error names AudioMixerServer")
	expect(_radio.playing and _orc_steps.volume_db == -6.0, "REQ-14: the others of the list still run")
	expect_equal(AudioStreamPlayerServer.execute(_command(AudioCommand.COMMAND_SEEK, &"Steps")), ERR_UNAVAILABLE, "REQ-14: nothing plays that could seek")
	expect_equal(_errors.take().size(), 1, "REQ-14: Seek gives an error")
	expect_equal(AudioStreamPlayerServer.execute(null), ERR_INVALID_PARAMETER, "REQ-11: no command")
	expect_equal(AudioStreamPlayerServer.execute_commands(null), ERR_INVALID_PARAMETER, "REQ-11: no list of commands")
	expect_equal(_errors.take().size(), 2, "REQ-11: both give an error")
	for _i: int in 2:
		expect_equal(AudioStreamPlayerServer.execute(_command(AudioCommand.COMMAND_STOP, &"Dragon")), ERR_DOES_NOT_EXIST, "REQ-10: a command for nobody")
	expect_equal(_errors.take().size(), 1, "REQ-10: one warning per pattern")
	return true


## Step 1 of the guide in C++. Skipped only if the extension is not built: a built one that does not load fails.
func _test_cutscene() -> bool:
	# build.ps1 writes this file last, only after the library was built.
	if not FileAccess.file_exists("res://native/controlling_all_audio_players.gdextension"):
		print("  SKIP  SilentCutscene (GDExtension not built, see native/README.md)")
		return true
	if not expect(ClassDB.class_exists(&"SilentCutscene"), "C++: the built GDExtension is loaded and registers the class"):
		return true
	AudioStreamPlayerServer.play("*")
	var cutscene: Node = ClassDB.instantiate(&"SilentCutscene")
	_level.add_child(cutscene)
	cutscene.call(&"start")
	expect(_goblin_steps.is_fading() and _orc_steps.is_fading(), "C++: all steps fade out")
	await _wait(0.8)
	expect_equal(AudioStreamPlayerServer.get_playing_players(), [_radio, _fridge], "C++: only the steps stopped")
	return true
