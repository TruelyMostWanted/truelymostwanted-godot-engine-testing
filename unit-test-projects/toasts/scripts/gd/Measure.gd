extends Node
## Measurement of the toasts for #939 (REQ-28): the two rows of the CONCEPT #1243, 600 frames per row, the median.
## Run it in a window, not by run-checks.ps1. Baseline first, in a build without this feature:
##   godot --path unit-test-projects/toasts res://scenes/measure_gd.tscn
## It prints the number for the second run, in the build with the feature:
##   godot --path unit-test-projects/toasts res://scenes/measure_gd.tscn -- --baseline=<ms>
## Up to 10 % above the expected value counts as met, up to 15 % as accepted, above as red (exit code 1).

const FRAMES: int = 600
const COUNT: int = 10000
const FRAME_MS: float = 1000.0 / 60.0

var _server: Object # Without a type: the same script runs in a build that does not know the class.
var _red: bool = false


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		print("Toasts measurement: needs a window, nothing measured")
		get_tree().quit()
		return
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	print("Toasts measurement on %s, engine %s" % [OS.get_processor_name(), Engine.get_version_info().string])
	await _wait_frames(FRAMES) # The first frames load and compile.
	if not Engine.has_singleton(&"ToastServer"):
		var without: float = await _median_idle()
		print("Frame time without the toasts: %.4f ms. Next run, with them: -- --baseline=%.4f" % [without, without])
		get_tree().quit()
		return

	_server = Engine.get_singleton(&"ToastServer")
	add_child(ClassDB.instantiate(&"ToastView"))
	await _wait_frames(FRAMES)
	print("| Check | Expected | Measured | Result |")
	print("|---|---|---|---|")
	var idle: float = await _median_idle()
	var baseline: float = _get_baseline()
	if baseline > 0.0:
		_row("Frame time without messages", "%.4f ms, as without the server" % baseline, idle, baseline)
	else:
		print("| Frame time without messages | baseline first | %.4f ms | open |" % idle)

	var equal := PackedStringArray()
	var different := PackedStringArray()
	for i: int in COUNT:
		equal.append("Carrot harvested")
		different.append("Message %d" % i)
	_row("%d equal messages in one frame" % COUNT, "less than %.2f ms" % FRAME_MS, await _median_send(equal), FRAME_MS)
	_row("%d different messages in one frame" % COUNT, "less than %.2f ms" % FRAME_MS, await _median_send(different), FRAME_MS)
	get_tree().quit(1 if _red else 0)


func _get_baseline() -> float:
	for argument: String in OS.get_cmdline_user_args():
		if argument.begins_with("--baseline="):
			return argument.trim_prefix("--baseline=").to_float()
	return 0.0


func _wait_frames(count: int) -> void:
	for i: int in count:
		await get_tree().process_frame


# Milliseconds from one frame to the next.
func _median_idle() -> float:
	var times: Array[int] = []
	var from: int = Time.get_ticks_usec()
	for i: int in FRAMES:
		await get_tree().process_frame
		var now: int = Time.get_ticks_usec()
		times.append(now - from)
		from = now
	return _median(times)


# Milliseconds of the whole frame that sends the texts: the calls, the queue, the signals and the picture.
func _median_send(texts: PackedStringArray) -> float:
	var times: Array[int] = []
	for i: int in FRAMES:
		var from: int = Time.get_ticks_usec()
		for text: String in texts:
			_server.push_text(text)
		await get_tree().process_frame
		times.append(Time.get_ticks_usec() - from)
		_server.close_all_toasts()
		await _wait_frames(2)
	return _median(times)


func _median(times: Array[int]) -> float:
	times.sort()
	return times[times.size() / 2] / 1000.0


func _row(label: String, expected: String, measured: float, limit: float) -> void:
	var result: String = "met" if measured <= limit * 1.1 else "accepted" if measured <= limit * 1.15 else "red"
	_red = _red or result == "red"
	print("| %s | %s | %.4f ms | %s |" % [label, expected, measured, result])
