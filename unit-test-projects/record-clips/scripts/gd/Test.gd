extends FeatureTest
## Full API test of Record Clips (ClipRecorderServer, ClipRecordingOptions): one check per requirement. Same tests as scripts/cs/Test.cs.
## Headless there is no picture: the recording checks are skipped. Run them with a window, once per renderer:
## godot --path unit-test-projects/record-clips --audio-driver Dummy --rendering-method forward_plus|mobile|gl_compatibility res://scenes/test_gd.tscn
## The clips record a soft tone, or the song that the environment variable CLIP_TEST_SONG names (an MP3 file of your own).

const FOLDER := "user://record-clips-test"
const MIX_RATE := 22050
## Where the song starts, in seconds: past a quiet intro.
const SONG_FROM := 30.0

var _states: Array = []
var _saved_paths: Array[String] = []
var _failed_paths: Array[String] = []
var _seconds: float = 0.0
var _capture: AudioEffectCapture
var _picture: Image
var _length: float = 0.0
var _peak: float = 0.0

@onready var _view: SubViewport = $View
@onready var _shape: ColorRect = $View/Shape
@onready var _player: VideoStreamPlayer = $Player
@onready var _tone: AudioStreamPlayer = $Tone


func _process(delta: float) -> void:
	_shape.position.x = fposmod(_shape.position.x + 200.0 * delta, 260.0)


func _run_tests() -> void:
	ProjectSettings.set_setting("display/screenshots/folder", FOLDER)
	_remove_clips()
	DirAccess.make_dir_recursive_absolute(FOLDER)
	ClipRecorderServer.state_changed.connect(_on_state_changed)
	ClipRecorderServer.recording_saved.connect(_on_recording_saved)
	ClipRecorderServer.recording_failed.connect(_on_recording_failed)
	_test_api()
	_test_options()
	_test_path()
	if DisplayServer.get_name() == "headless":
		expect_equal(ClipRecorderServer.start_recording(), ERR_UNAVAILABLE, "REQ-19: without a picture a start is unavailable")
		expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_IDLE, "REQ-19: a failed start leaves the recorder ready")
	else:
		await _test_clips()
	ClipRecorderServer.state_changed.disconnect(_on_state_changed)
	ClipRecorderServer.recording_saved.disconnect(_on_recording_saved)
	ClipRecorderServer.recording_failed.disconnect(_on_recording_failed)
	_remove_clips()


func _test_clips() -> void:
	AudioServer.add_bus()
	var bus: int = AudioServer.bus_count - 1
	AudioServer.set_bus_name(bus, "ClipCheck")
	_capture = AudioEffectCapture.new()
	AudioServer.add_bus_effect(bus, _capture)
	# The sound of a played clip is only measured, not heard: the capture sits before the mute.
	AudioServer.set_bus_mute(bus, true)
	_player.bus = "ClipCheck"
	_tone.stream = _make_tone()
	_tone.play(SONG_FROM if _tone.stream is AudioStreamMP3 else 0.0)
	await _test_window_clip()
	await _test_view_clip()
	await _test_last_pictures()
	await _test_silent_clip()
	await _test_chosen_options()
	await _test_longest_time()
	await _test_cancel()
	await _test_slow_game()
	await _test_pause_and_slow_motion()
	await _test_window_size()
	_test_unwritable_file()
	await _test_removed_view()
	await _test_quit()
	await _test_wrong_start()
	await _test_record_key()
	expect(_failed_paths.is_empty(), "REQ-11: no clip failed")
	_tone.stop()
	AudioServer.remove_bus(bus)


func _test_api() -> void:
	expect(Engine.has_singleton("ClipRecorderServer"), "ClipRecorderServer is a singleton")
	expect_equal(ClipRecorderServer.STATE_IDLE, 0, "STATE_IDLE is 0")
	expect_equal(ClipRecorderServer.STATE_RECORDING, 1, "STATE_RECORDING is 1")
	expect_equal(ClipRecorderServer.STATE_SAVING, 2, "STATE_SAVING is 2")
	expect_equal(ClipRecorderServer.STATE_MAX, 3, "STATE_MAX is 3")
	expect_equal(ClipRecordingOptions.FORMAT_WEBM, 0, "FORMAT_WEBM is 0")
	expect_equal(ClipRecordingOptions.FORMAT_GIF, 1, "FORMAT_GIF is 1")
	expect_equal(ClipRecordingOptions.FORMAT_MAX, 2, "FORMAT_MAX is 2")
	expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_IDLE, "REQ-11: the recorder is ready")
	expect(not ClipRecorderServer.is_recording(), "REQ-11: nothing is recorded before a start")
	expect_equal(ClipRecorderServer.get_recording_length(), 0.0, "REQ-11: the length is 0 before the first clip")
	ClipRecorderServer.stop_recording()
	ClipRecorderServer.cancel_recording()
	expect(_states.is_empty(), "REQ-19: stop and cancel without a clip do nothing")
	expect(not ClipRecorderServer.is_format_supported(7), "REQ-19: an unknown format is not supported")
	expect_equal(ProjectSettings.get_setting("display/clips/frames_per_second"), 0, "REQ-6: start value of display/clips/frames_per_second")
	expect_equal(ProjectSettings.get_setting("display/clips/max_height"), 0, "REQ-6: start value of display/clips/max_height")
	expect_equal(ProjectSettings.get_setting("display/clips/max_length"), 60.0, "REQ-6: start value of display/clips/max_length")
	expect_equal(ProjectSettings.get_setting("display/clips/quality"), 0.75, "REQ-6: start value of display/clips/quality")
	expect_equal(ProjectSettings.get_setting("display/clips/record_audio"), true, "REQ-6: start value of display/clips/record_audio")


func _test_options() -> void:
	var options := ClipRecordingOptions.new()
	expect_equal(options.format, ClipRecordingOptions.FORMAT_WEBM, "REQ-6: new options are a WebM")
	expect_equal(options.frames_per_second, 0, "REQ-6: new options have automatic pictures per second")
	expect_equal(options.max_height, 0, "REQ-6: new options have an automatic height")
	expect_equal(options.max_length, 60.0, "REQ-6: new options stop after 60 s")
	expect_equal(options.quality, 0.75, "REQ-6: new options have the quality 0.75")
	expect(options.record_audio, "REQ-6: new options have sound")
	options.format = ClipRecordingOptions.FORMAT_GIF
	options.frames_per_second = 10
	options.max_height = 90
	options.max_length = 2.0
	options.quality = 0.5
	options.record_audio = false
	expect_equal(options.format, ClipRecordingOptions.FORMAT_GIF, "REQ-6: the format is chosen")
	expect_equal(options.frames_per_second, 10, "REQ-6: the pictures per second are chosen")
	expect_equal(options.max_height, 90, "REQ-6: the height is chosen")
	expect_equal(options.max_length, 2.0, "REQ-6: the longest time is chosen")
	expect_equal(options.quality, 0.5, "REQ-6: the quality is chosen")
	expect(not options.record_audio, "REQ-4: the sound is off")
	options.set("format", 7)
	options.frames_per_second = 61
	options.max_height = 15
	options.max_length = 0.5
	options.quality = 0.0
	expect_equal(options.format, ClipRecordingOptions.FORMAT_GIF, "REQ-19: an unknown format changes nothing")
	expect_equal(options.frames_per_second, 10, "REQ-19: 61 pictures per second change nothing")
	expect_equal(options.max_height, 90, "REQ-19: a height of 15 changes nothing")
	expect_equal(options.max_length, 2.0, "REQ-19: a longest time of 0.5 s changes nothing")
	expect_equal(options.quality, 0.5, "REQ-19: the quality 0 changes nothing")
	options.max_height = 4321
	options.max_length = 3601.0
	options.quality = 1.5
	expect_equal(options.max_height, 90, "REQ-19: a height of 4321 changes nothing")
	expect_equal(options.max_length, 2.0, "REQ-19: a longest time of 3601 s changes nothing")
	expect_equal(options.quality, 0.5, "REQ-19: the quality 1.5 changes nothing")
	var chat_gif: ClipRecordingOptions = load("res://resources/chat_gif.tres")
	expect_equal(chat_gif.format, ClipRecordingOptions.FORMAT_GIF, "REQ-6: chat_gif.tres is a GIF")
	var silent: ClipRecordingOptions = load("res://resources/silent_webm.tres")
	expect(silent.format == ClipRecordingOptions.FORMAT_WEBM and not silent.record_audio, "REQ-4: silent_webm.tres is a WebM without sound")


func _test_path() -> void:
	var start_path: String = ClipRecorderServer.make_recording_path(ClipRecordingOptions.FORMAT_WEBM)
	expect(start_path.begins_with(FOLDER.path_join("Clip ")) and start_path.ends_with(".webm"), "REQ-7: a clip is named Clip in the folder of the screenshots")
	var file_name: String = ProjectSettings.get_setting("display/clips/file_name")
	ProjectSettings.set_setting("display/clips/file_name", "{project} check {year}")
	var year: int = Time.get_date_dict_from_system().year
	var expected: String = FOLDER.path_join("record-clips check %d" % year)
	var path: String = ClipRecorderServer.make_recording_path(ClipRecordingOptions.FORMAT_WEBM)
	expect_equal(path, expected + ".webm", "REQ-7: the name has the placeholders of a screenshot")
	expect_equal(ClipRecorderServer.make_recording_path(ClipRecordingOptions.FORMAT_GIF), expected + ".gif", "REQ-7: a GIF gets the ending .gif")
	expect(not FileAccess.file_exists(path), "REQ-7: asking for a path creates no file")
	FileAccess.open(path, FileAccess.WRITE).close()
	expect_equal(ClipRecorderServer.make_recording_path(ClipRecordingOptions.FORMAT_WEBM), expected + " (2).webm", "REQ-8: an existing file is not taken again")
	DirAccess.remove_absolute(path)
	ProjectSettings.set_setting("display/clips/file_name", file_name)
	expect_equal(ClipRecorderServer.make_recording_path(7), "", "REQ-19: an unknown format gives no path")


func _test_window_clip() -> void:
	expect(ClipRecorderServer.is_format_supported(ClipRecordingOptions.FORMAT_WEBM), "REQ-1: a WebM can be recorded")
	expect(ClipRecorderServer.is_format_supported(ClipRecordingOptions.FORMAT_GIF), "REQ-6: a GIF can be recorded")
	_states.clear()
	var count: int = _saved_paths.size()
	expect_equal(ClipRecorderServer.start_recording(), OK, "REQ-1: one call starts a clip of the window")
	expect(ClipRecorderServer.is_recording(), "REQ-11: a clip is running")
	expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_RECORDING, "REQ-11: the state says recording")
	await _wait(0.5)
	var early: float = ClipRecorderServer.get_recording_length()
	await _wait(0.5)
	expect(early > 0.0 and ClipRecorderServer.get_recording_length() > early, "REQ-11: the length so far grows")
	ClipRecorderServer.stop_recording()
	expect(not ClipRecorderServer.is_recording(), "REQ-1: one call stops the clip")
	var path: String = await _wait_saved(count)
	expect(FileAccess.file_exists(path), "REQ-1: the file is there")
	expect(path.begins_with(FOLDER) and path.ends_with(".webm"), "REQ-7: the clip lands in the folder of the screenshots")
	expect(not _has_part_file(), "REQ-1: no .part file is left")
	var states: Array = [ClipRecorderServer.STATE_RECORDING, ClipRecorderServer.STATE_SAVING, ClipRecorderServer.STATE_IDLE]
	expect_equal(_states, states, "REQ-11: the states are recording, saving, ready")
	expect_equal(_saved_paths.size(), count + 1, "REQ-11: saved is told once")
	await _play(path)
	expect(_picture != null and _has_red(_picture), "REQ-1: the clip shows the window")


func _test_view_clip() -> void:
	if _is_skipped_on_web("REQ-2, 3, 22, 26"):
		return
	var path: String = await _record(_view)
	await _play(path)
	var method: String = RenderingServer.get_current_rendering_method()
	expect(_picture != null and _picture.get_size() == _view.size, "REQ-2: the clip has the size of the view")
	expect(_picture != null and not _has_red(_picture), "REQ-2: what is outside of the view is not in the clip")
	expect(_picture != null and _is_blue(_picture), "REQ-26: the view is in the clip with the renderer %s" % method)
	expect(_length > 0.5 and _length < 2.0, "REQ-3: the clip is about 1 s long")
	expect(_peak > 0.05, "REQ-3: the clip has sound")
	expect(_picture != null, "REQ-22: the WebM plays in the engine")


func _test_last_pictures() -> void:
	for frames: int in 3:
		var short_path: String = FOLDER.path_join("short %d.gif" % frames)
		var count: int = _saved_paths.size()
		ClipRecorderServer.start_recording(_view, null, short_path)
		for i in frames:
			await get_tree().process_frame
		ClipRecorderServer.stop_recording()
		expect_equal(await _wait_saved(count), short_path, "REQ-1: a clip that stops after %d frames is saved" % frames)
		expect(_count_gif_pictures(short_path) >= 1, "REQ-1: a clip that stops after %d frames has a picture" % frames)
	var options := ClipRecordingOptions.new()
	options.format = ClipRecordingOptions.FORMAT_GIF
	options.frames_per_second = 10
	var max_fps: int = Engine.max_fps
	Engine.max_fps = 5
	var path: String = await _record(_view, options)
	Engine.max_fps = max_fps
	# 5 frames in 1 s, each with another picture. The graphics card gives a picture back 2 to 3 frames later.
	expect(_count_gif_pictures(path) >= 4, "REQ-1: the pictures before the stop are in the clip")


func _test_silent_clip() -> void:
	if _is_skipped_on_web("REQ-4"):
		return
	var path: String = await _record(_view, load("res://resources/silent_webm.tres"))
	await _play(path)
	expect(_picture != null and _length > 0.5, "REQ-4: a WebM without sound plays")
	expect(_peak < 0.001, "REQ-4: it has no sound")


func _test_chosen_options() -> void:
	var options: ClipRecordingOptions = load("res://resources/chat_gif.tres").duplicate()
	options.frames_per_second = 5
	options.max_height = 90
	var path: String = await _record(_view, options)
	var bytes: PackedByteArray = FileAccess.get_file_as_bytes(path)
	expect(path.ends_with(".gif"), "REQ-6: the format of the options picks the ending")
	expect(bytes.slice(0, 6).get_string_from_ascii() == "GIF89a", "REQ-6: the file is a GIF")
	expect(bytes.size() > 10 and bytes.decode_u16(6) == 160 and bytes.decode_u16(8) == 90, "REQ-6: the GIF is 160 x 90")
	var frames: int = bytes.hex_encode().count("21f904")
	expect(frames >= 3 and frames <= 7, "REQ-6: the GIF has about 5 pictures per second")
	var own_path: String = FOLDER.path_join("own/clip.gif")
	path = await _record(_view, null, own_path)
	expect(path == own_path and FileAccess.get_file_as_bytes(own_path).slice(0, 6).get_string_from_ascii() == "GIF89a", "REQ-6: the ending of an own path picks the format")
	if _is_skipped_on_web("REQ-6, the project settings without options"):
		return
	ProjectSettings.set_setting("display/clips/max_height", 90)
	path = await _record(_view)
	ProjectSettings.set_setting("display/clips/max_height", 0)
	await _play(path)
	expect(_picture != null and _picture.get_size() == Vector2i(160, 90), "REQ-6: without options the project settings count")


func _test_longest_time() -> void:
	if _is_skipped_on_web("REQ-9"):
		return
	var options := ClipRecordingOptions.new()
	options.max_length = 1.0
	var count: int = _saved_paths.size()
	ClipRecorderServer.start_recording(_view, options)
	var path: String = await _wait_saved(count)
	expect(FileAccess.file_exists(path), "REQ-9: at the longest time the clip is saved by itself")
	expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_IDLE, "REQ-9: the recording has stopped")
	var length: float = ClipRecorderServer.get_recording_length()
	expect(length > 0.8 and length < 1.2, "REQ-9: the clip is 1 s long")
	ClipRecorderServer.cancel_recording()


func _test_cancel() -> void:
	if _is_skipped_on_web("REQ-10"):
		return
	var path: String = FOLDER.path_join("cancelled.webm")
	var count: int = _saved_paths.size()
	for while_saving: bool in [false, true]:
		var moment: String = " while saving" if while_saving else " while recording"
		ClipRecorderServer.start_recording(_view, null, path)
		await _wait(0.5)
		expect(_has_part_file() and not FileAccess.file_exists(path), "REQ-10: a running clip is a .part file" + moment)
		if while_saving:
			ClipRecorderServer.stop_recording()
		ClipRecorderServer.cancel_recording()
		expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_IDLE, "REQ-10: ready after a cancel" + moment)
		await _wait(0.5)
		expect(not FileAccess.file_exists(path) and not _has_part_file(), "REQ-10: no file stays" + moment)
	expect(_saved_paths.size() == count and _failed_paths.is_empty(), "REQ-10: a thrown away clip is neither saved nor failed")


func _test_slow_game() -> void:
	if _is_skipped_on_web("REQ-13"):
		return
	var max_fps: int = Engine.max_fps
	Engine.max_fps = 5
	var path: String = await _record(_view)
	Engine.max_fps = max_fps
	var length: float = ClipRecorderServer.get_recording_length()
	expect(absf(length - _seconds) < 0.4, "REQ-13: a slow game gives a clip of the real time")
	expect_equal(ClipRecorderServer.get_dropped_frame_count(), 0, "REQ-13: a slow game alone leaves no picture out")
	await _play(path)
	expect(absf(_length - length) < 0.4, "REQ-13: the saved clip keeps its speed")
	expect(_peak > 0.05, "REQ-13: the sound is in the clip")


func _test_pause_and_slow_motion() -> void:
	if _is_skipped_on_web("REQ-15"):
		return
	get_tree().paused = true
	Engine.time_scale = 0.25
	var path: String = await _record(_view)
	get_tree().paused = false
	Engine.time_scale = 1.0
	expect(absf(ClipRecorderServer.get_recording_length() - _seconds) < 0.4, "REQ-15: paused and in slow motion the clip has real time")
	await _play(path)
	expect(absf(_length - _seconds) < 0.4, "REQ-15: the saved clip has real time")


func _test_window_size() -> void:
	var window: Window = get_window()
	var size_before: Vector2i = window.size
	var options := ClipRecordingOptions.new()
	options.max_height = 4320
	var square := ColorRect.new()
	square.position = Vector2(270.0, 200.0)
	square.size = Vector2(100.0, 100.0)
	add_child(square)
	window.size = Vector2i(640, 360)
	await _wait(0.2)
	# On the web the page decides the size of the game, and Window.size only holds what was asked for.
	var clip_size: Vector2i = DisplayServer.window_get_size() if OS.has_feature("web") else window.size
	var count: int = _saved_paths.size()
	ClipRecorderServer.start_recording(null, options)
	await _wait(0.2)
	window.size = Vector2i(640, 640)
	await _wait(1.0)
	ClipRecorderServer.stop_recording()
	var path: String = await _wait_saved(count)
	window.size = size_before
	square.queue_free()
	await _play(path)
	expect(_picture != null and (_picture.get_size() - clip_size).length() <= 2.0, "REQ-16: the clip keeps its own size")
	var white: Rect2i = _find_white(_picture)
	expect(white.size.x > 80 and absi(white.size.x - white.size.y) <= 4, "REQ-16: the picture is cut, not stretched: a square stays a square (%s)" % white.size)


func _test_unwritable_file() -> void:
	if _is_skipped_on_web("REQ-17"):
		return
	var blocker: String = FOLDER.path_join("blocker")
	FileAccess.open(blocker, FileAccess.WRITE).close()
	var path: String = blocker.path_join("clip.webm")
	expect_equal(ClipRecorderServer.start_recording(_view, null, path), ERR_FILE_CANT_WRITE, "REQ-17: a file that cannot be written gives an error")
	expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_IDLE, "REQ-17: the game goes on and the recorder is ready")
	expect(not FileAccess.file_exists(path) and not _has_part_file(), "REQ-17: no half file stays")


func _test_removed_view() -> void:
	if _is_skipped_on_web("REQ-18, a removed view"):
		return
	var view: SubViewport = _view.duplicate()
	add_child(view)
	var count: int = _saved_paths.size()
	ClipRecorderServer.start_recording(view)
	await _wait(1.0)
	view.queue_free()
	var path: String = await _wait_saved(count)
	expect_equal(ClipRecorderServer.get_state(), ClipRecorderServer.STATE_IDLE, "REQ-18: the recorder is ready again")
	await _play(path)
	expect(_length > 0.5, "REQ-18: the clip up to the removed view is saved")
	ClipRecorderServer.cancel_recording()


func _test_quit() -> void:
	if OS.has_feature("web"):
		print("  SKIP  REQ-18, quitting: a game in the browser cannot start a second one")
		return
	var path: String = FOLDER.path_join("quit.webm")
	var method: String = RenderingServer.get_current_rendering_method()
	var arguments: PackedStringArray = ["--path", ProjectSettings.globalize_path("res://"), "--rendering-method", method, "res://scenes/quit_while_recording.tscn"]
	var process: int = OS.create_process(OS.get_executable_path(), arguments)
	expect(process > 0, "REQ-18: a second game starts")
	if process <= 0:
		return
	var end: int = Time.get_ticks_msec() + 30000
	while OS.is_process_running(process) and Time.get_ticks_msec() < end:
		await get_tree().process_frame
	if OS.is_process_running(process):
		OS.kill(process)
	expect_equal(OS.get_process_exit_code(process), 0, "REQ-18: the game quits during a clip")
	expect(FileAccess.file_exists(path) and not _has_part_file(), "REQ-18: the clip up to there is saved")
	if FileAccess.file_exists(path):
		await _play(path)
		expect(_picture != null and _length > 0.5, "REQ-18: the clip of the game that quit plays")


func _test_wrong_start() -> void:
	if not _is_skipped_on_web("REQ-19, a second start"):
		await _test_second_start()
	var wrong: String = FOLDER.path_join("clip.mp4")
	expect_equal(ClipRecorderServer.start_recording(_view, null, wrong), ERR_FILE_UNRECOGNIZED, "REQ-19: another file ending gives an error")
	expect(ClipRecorderServer.get_state() == ClipRecorderServer.STATE_IDLE and not FileAccess.file_exists(wrong), "REQ-19: a wrong ending breaks nothing")


func _test_second_start() -> void:
	var first: String = FOLDER.path_join("first.webm")
	var count: int = _saved_paths.size()
	expect_equal(ClipRecorderServer.start_recording(_view, null, first), OK, "REQ-19: a clip with an own path starts")
	expect_equal(ClipRecorderServer.start_recording(_view), ERR_BUSY, "REQ-19: starting twice gives an error")
	expect(ClipRecorderServer.is_recording(), "REQ-19: the running clip goes on")
	await _wait(0.5)
	ClipRecorderServer.stop_recording()
	var path: String = await _wait_saved(count)
	expect_equal(path, first, "REQ-19: the running clip is saved")


func _test_record_key() -> void:
	var count: int = _saved_paths.size()
	for press in 2:
		if ClipRecorderServer.is_recording():
			ClipRecorderServer.stop_recording()
		else:
			ClipRecorderServer.start_recording()
		expect_equal(ClipRecorderServer.is_recording(), press == 0, "REQ-25: press %d of the record key" % (press + 1))
		await _wait(0.5)
	var path: String = await _wait_saved(count)
	expect(FileAccess.file_exists(path), "REQ-25: the steps of the guide save a clip")


## On the web the browser records the whole game, so a SubViewport as WebM is not possible there (class page of
## ClipRecorderServer). The checks that need one are left out on the web only.
func _is_skipped_on_web(checks: String) -> bool:
	if not OS.has_feature("web"):
		return false
	print("  SKIP  %s: the web records no SubViewport as WebM" % checks)
	return true


## Waits in real time, also in a paused game, in slow motion and with few frames.
func _wait(seconds: float) -> void:
	var end: int = Time.get_ticks_msec() + int(seconds * 1000.0)
	while Time.get_ticks_msec() < end:
		await get_tree().process_frame


## The path of the next saved clip after [param count] saved ones, or "" after 10 s.
func _wait_saved(count: int) -> String:
	var end: int = Time.get_ticks_msec() + 10000
	while _saved_paths.size() == count and Time.get_ticks_msec() < end:
		await get_tree().process_frame
	return _saved_paths.back() if _saved_paths.size() > count else ""


## Records one clip of 1 s and returns the path of the saved file, or "".
func _record(viewport: Viewport, options: ClipRecordingOptions = null, path: String = "") -> String:
	var count: int = _saved_paths.size()
	if ClipRecorderServer.start_recording(viewport, options, path) != OK:
		return ""
	var start: int = Time.get_ticks_msec()
	await _wait(1.0)
	_seconds = (Time.get_ticks_msec() - start) / 1000.0
	ClipRecorderServer.stop_recording()
	return await _wait_saved(count)


## Plays a saved WebM: its length, one picture of it and its loudest sound.
func _play(path: String) -> void:
	_picture = null
	_length = 0.0
	_peak = 0.0
	if path.is_empty():
		return
	_player.stream = load(path) as VideoStream
	_length = _player.get_stream_length()
	_capture.clear_buffer()
	_player.play()
	var end: int = Time.get_ticks_msec() + 600
	while Time.get_ticks_msec() < end:
		await get_tree().process_frame
		for frame in _capture.get_buffer(_capture.get_frames_available()):
			_peak = maxf(_peak, absf(frame.x))
	var texture: Texture2D = _player.get_video_texture()
	if texture:
		_picture = texture.get_image()
	_player.stop()
	_player.stream = null


## Every picture of a GIF starts with the same three bytes.
func _count_gif_pictures(path: String) -> int:
	return FileAccess.get_file_as_bytes(path).hex_encode().count("21f904")


## The area of the white pixels.
func _find_white(picture: Image) -> Rect2i:
	var area := Rect2i()
	if picture == null:
		return area
	for y in picture.get_height():
		for x in picture.get_width():
			var color: Color = picture.get_pixel(x, y)
			if color.r > 0.8 and color.g > 0.8 and color.b > 0.8:
				var pixel := Rect2i(x, y, 1, 1)
				area = area.merge(pixel) if area.has_area() else pixel
	return area


## A clip that is being written ends with .part.
func _has_part_file() -> bool:
	for file in DirAccess.get_files_at(FOLDER):
		if file.ends_with(".part"):
			return true
	return false


## The shape outside of the view and the window background are red.
func _has_red(picture: Image) -> bool:
	for y in range(0, picture.get_height(), 10):
		for x in range(0, picture.get_width(), 10):
			var color: Color = picture.get_pixel(x, y)
			if color.r > 0.6 and color.g < 0.4 and color.b < 0.4:
				return true
	return false


## The background of the view is blue, checked near its lower right corner.
func _is_blue(picture: Image) -> bool:
	var color: Color = picture.get_pixel(picture.get_width() - 10, picture.get_height() - 10)
	return color.b > 0.6 and color.r < 0.4


## The song of CLIP_TEST_SONG, read from its file, else a soft low tone. The player Tone makes both quiet (-20 dB).
func _make_tone() -> AudioStream:
	var path: String = OS.get_environment("CLIP_TEST_SONG")
	if FileAccess.file_exists(path):
		var song: AudioStreamMP3 = AudioStreamMP3.load_from_file(path)
		song.loop = true
		song.loop_offset = SONG_FROM
		return song
	var data := PackedByteArray()
	data.resize(MIX_RATE * 2)
	for i in MIX_RATE:
		data.encode_s16(i * 2, int(sin(TAU * 220.0 * i / MIX_RATE) * 32000.0))
	var tone := AudioStreamWAV.new()
	tone.format = AudioStreamWAV.FORMAT_16_BITS
	tone.mix_rate = MIX_RATE
	tone.loop_mode = AudioStreamWAV.LOOP_FORWARD
	tone.loop_end = MIX_RATE
	tone.data = data
	return tone


func _remove_clips() -> void:
	for folder: String in [FOLDER.path_join("own"), FOLDER]:
		if not DirAccess.dir_exists_absolute(folder):
			continue
		for file in DirAccess.get_files_at(folder):
			DirAccess.remove_absolute(folder.path_join(file))
		DirAccess.remove_absolute(folder)


func _on_state_changed(state: ClipRecorderServer.State) -> void:
	_states.append(state)


func _on_recording_saved(path: String) -> void:
	_saved_paths.append(path)


func _on_recording_failed(path: String, _error: Error) -> void:
	_failed_paths.append(path)
