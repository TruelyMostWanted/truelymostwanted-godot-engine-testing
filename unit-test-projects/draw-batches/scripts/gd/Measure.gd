extends Node2D
## Measures drawing with and without a batch, once for every number of shapes. The values go into #1314 and the guide Draw Batches.
## Run it in a window, once per renderer. It loads in an engine without batches too: the baseline of "without a batch".
##   godot --path unit-test-projects/draw-batches --rendering-method <forward_plus|mobile|gl_compatibility> res://scenes/measure_gd.tscn

const COUNTS: Array[int] = [100, 1000, 2000, 10000, 100000]
const WARM_UP_FRAMES := 5
const FRAMES := 60
## Slow cases stop earlier, after at least 5 frames.
const MAX_MSEC := 4000
const MIB := 1048576.0

var _count: int = 0
var _mixed: bool = false
var _batched: bool = false
var _draw_usec: int = 0


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		print("Needs a window: a headless run draws nothing.")
		get_tree().quit()
		return
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	print("engine: %s, debug build: %s" % [Engine.get_version_info().string, OS.is_debug_build()])
	print("machine: %s, %s, %s" % [OS.get_name(), OS.get_processor_name(), RenderingServer.get_video_adapter_name()])
	print("renderer: %s" % RenderingServer.get_current_rendering_method())
	print("| Shapes | Batch | Draw calls | _draw() ms | _draw() us per shape | Frame, drawn again ms | Frame, still ms | Memory MiB | Video memory MiB |")
	print("|---|---|---|---|---|---|---|---|---|")
	var modes: Array[bool] = [false]
	if has_method(&"draw_batch_start"):
		modes.append(true)
	for mixed: bool in [false, true]:
		for count: int in COUNTS:
			for batched: bool in modes:
				await _measure(count, mixed, batched)
	get_tree().quit()


func _draw() -> void:
	var start: int = Time.get_ticks_usec()
	# Called by name, so that an engine without batches loads the script.
	if _batched:
		call(&"draw_batch_start")
	for i: int in _count:
		var center := Vector2(i * 7 % 1130 + 10, i * 13 % 630 + 10)
		match i % 4 if _mixed else 0:
			0: draw_circle(center, 6.0, Color.GOLD)
			1: draw_circle(center, 9.0, Color.WHITE, false, 2.0)
			2: draw_rect(Rect2(center, Vector2(20, 4)), Color.LIME_GREEN)
			3: draw_line(center, center + Vector2(12, 8), Color.ORANGE_RED, 2.0)
	if _batched:
		call(&"draw_batch_end")
	_draw_usec = Time.get_ticks_usec() - start


func _measure(count: int, mixed: bool, batched: bool) -> void:
	# An empty picture first: the memory of the case before is free again.
	_count = 0
	await _run_frames(true, WARM_UP_FRAMES)
	var memory: int = OS.get_static_memory_usage()
	var video_memory: int = RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED)
	_count = count
	_mixed = mixed
	_batched = batched
	await _run_frames(true, WARM_UP_FRAMES)
	var again: Vector2 = await _run_frames(true, FRAMES)
	await _run_frames(false, WARM_UP_FRAMES)
	var still: Vector2 = await _run_frames(false, FRAMES)
	var draw_calls: int = RenderingServer.viewport_get_render_info(get_viewport().get_viewport_rid(), RenderingServer.VIEWPORT_RENDER_INFO_TYPE_CANVAS, RenderingServer.VIEWPORT_RENDER_INFO_DRAW_CALLS_IN_FRAME)
	print("| %d %s | %s | %d | %.3f | %.3f | %.3f | %.3f | %.2f | %.2f |" % [
		count, "mixed" if mixed else "circles", "yes" if batched else "no", draw_calls,
		again.x, again.x * 1000.0 / count, again.y, still.y,
		(OS.get_static_memory_usage() - memory) / MIB,
		(RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED) - video_memory) / MIB])


## The medians in ms: x = time in _draw(), y = time per frame.
func _run_frames(redraw: bool, frames: int) -> Vector2:
	var draw_times: Array[int] = []
	var frame_times: Array[int] = []
	var begin: int = Time.get_ticks_msec()
	await RenderingServer.frame_post_draw
	while frame_times.size() < frames and (frame_times.size() < 5 or Time.get_ticks_msec() - begin < MAX_MSEC):
		var start: int = Time.get_ticks_usec()
		if redraw:
			queue_redraw()
		await RenderingServer.frame_post_draw
		frame_times.append(Time.get_ticks_usec() - start)
		draw_times.append(_draw_usec)
	draw_times.sort()
	frame_times.sort()
	return Vector2(draw_times[draw_times.size() / 2], frame_times[frame_times.size() / 2]) / 1000.0
