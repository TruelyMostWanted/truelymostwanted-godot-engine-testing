extends Node2D
## What a clip costs (REQ-12 and REQ-14): the rows of the check table of the concept (engine issue #1716), Expected | Measured.
## Needs a window. Run it alone, from the repository folder, about 2 minutes:
##   godot --path unit-test-projects/record-clips res://scenes/measure_gd.tscn
## The time per picture is Movie Maker's: a run of this scene with the writer, minus a run that only reads the pictures back.
## The writer of a WebM takes the silent sound, too. The size of the export template is not measured here.

const FOLDER := "user://record-clips-measure"
const WARM_UP_FRAMES := 30
const FRAMES := 120
const MIB := 1048576.0

var _frame: int = 0
var _memory_low: int = 0
var _memory_high: int = 0


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		printerr("The measurement needs a window.")
		get_tree().quit(1)
		return
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	var arguments: PackedStringArray = OS.get_cmdline_user_args()
	# The child runs of the time per picture: print the length of a frame and end.
	if arguments.has("--pictures"):
		await _measure_child(arguments.has("--read"))
		get_tree().quit()
		return
	DirAccess.make_dir_recursive_absolute(FOLDER)
	var webm_time: String = _picture_time("1280x720", 30, "webm")
	var gif_time: String = _picture_time("854x480", 15, "gif")
	var build: String = "debug" if OS.is_debug_build() else "release"
	print("%s, %s, %s, %s, %s build" % [OS.get_name(), OS.get_processor_name(), RenderingServer.get_video_adapter_name(), RenderingServer.get_current_rendering_method(), build])
	get_window().size = Vector2i(1280, 720)
	await _wait(1.0)
	var idle_frame: float = await _frame_time(10.0)
	var options := ClipRecordingOptions.new()
	options.max_length = 90.0
	var path: String = FOLDER.path_join("measure.webm")
	if ClipRecorderServer.start_recording(null, options, path) != OK:
		get_tree().quit(1)
		return
	await _wait(1.0)
	_memory_low = OS.get_static_memory_usage()
	_memory_high = _memory_low
	var first_frame: float = await _frame_time(9.0)
	var early: int = OS.get_process_memory_usage()
	var later_frame: float = await _frame_time(50.0)
	var late: int = OS.get_process_memory_usage()
	ClipRecorderServer.stop_recording()
	while ClipRecorderServer.get_state() != ClipRecorderServer.STATE_IDLE:
		await get_tree().process_frame
	var recording_frame: float = (first_frame * 9.0 + later_frame * 50.0) / 59.0
	print("| Check | Expected | Measured |")
	print("|---|---|---|")
	print("| VP8, one picture of 1280 x 720, 4 threads, Ryzen 9 9900X | at most 8 ms | %s |" % webm_time)
	print("| Memory while recording 1280 x 720 | same after 10 s and 60 s; waiting pictures at most 14 MiB | %.1f MiB after 10 s, %.1f MiB after 60 s; engine memory moves by %.1f MiB |" % [early / MIB, late / MIB, (_memory_high - _memory_low) / MIB])
	print("| Game frame time, recording against not recording | baseline first | %.2f ms against %.2f ms |" % [recording_frame, idle_frame])
	print("| GIF, one picture of 854 x 480 | baseline first | %s |" % gif_time)
	print("Pictures left out: %d" % ClipRecorderServer.get_dropped_frame_count())
	DirAccess.remove_absolute(path)
	DirAccess.remove_absolute(FOLDER)
	get_tree().quit()


func _process(_delta: float) -> void:
	_frame += 1
	queue_redraw()


## A moving picture, so that the writers have something to do.
func _draw() -> void:
	var view: Vector2 = get_viewport_rect().size
	draw_polygon([Vector2.ZERO, Vector2(view.x, 0), view, Vector2(0, view.y)], [Color.NAVY_BLUE, Color.NAVY_BLUE, Color.ORANGE, Color.ORANGE])
	for i: int in 100:
		var position_now := Vector2(fposmod(i * 97.0 + _frame * 4.0, view.x), fposmod(i * 53.0, view.y))
		draw_rect(Rect2(position_now, Vector2(60, 40)), Color.from_hsv(fposmod(i * 0.07, 1.0), 0.7, 0.9))


## Milliseconds that one picture of this size adds to a frame of Movie Maker.
func _picture_time(size: String, fps: int, ending: String) -> String:
	var movie: String = ProjectSettings.globalize_path(FOLDER.path_join("movie." + ending))
	var with_writer: float = _child_frame_time(size, fps, ["--write-movie", movie], [])
	var without_writer: float = _child_frame_time(size, fps, [], ["--read"])
	DirAccess.remove_absolute(movie)
	if with_writer < 0.0 or without_writer < 0.0:
		return "open"
	return "%.1f ms" % (with_writer - without_writer)


func _child_frame_time(size: String, fps: int, engine_arguments: Array, user_arguments: Array) -> float:
	var arguments: Array = ["--path", ProjectSettings.globalize_path("res://"), "--resolution", size, "--fixed-fps", str(fps), "--disable-vsync"]
	arguments.append_array(engine_arguments)
	arguments.append_array(["res://scenes/measure_gd.tscn", "--", "--pictures"])
	arguments.append_array(user_arguments)
	var output: Array = []
	OS.execute(OS.get_executable_path(), PackedStringArray(arguments), output, true)
	for line: String in String(output[0]).split("\n"):
		if line.begins_with("FRAME_MS="):
			return line.trim_prefix("FRAME_MS=").to_float()
	printerr("No time from the run of %s:\n%s" % [size, output[0]])
	return -1.0


func _measure_child(read: bool) -> void:
	var start: int = 0
	for frame: int in WARM_UP_FRAMES + FRAMES:
		if frame == WARM_UP_FRAMES:
			start = Time.get_ticks_usec()
		await get_tree().process_frame
		if read:
			get_viewport().get_texture().get_image()
	print("FRAME_MS=%f" % ((Time.get_ticks_usec() - start) / 1000.0 / FRAMES))


## The mean length of a frame in ms over [param seconds], and the range of the engine memory meanwhile.
func _frame_time(seconds: float) -> float:
	var start: int = Time.get_ticks_usec()
	var frames: int = 0
	while Time.get_ticks_usec() - start < seconds * 1000000.0:
		await get_tree().process_frame
		frames += 1
		_memory_low = mini(_memory_low, OS.get_static_memory_usage())
		_memory_high = maxi(_memory_high, OS.get_static_memory_usage())
	return (Time.get_ticks_usec() - start) / 1000.0 / frames


func _wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout
