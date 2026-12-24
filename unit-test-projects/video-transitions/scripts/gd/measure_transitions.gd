extends SceneTree
## Measurements of the video transitions (#1417): the rows of "Measurement" in #1499, five runs each, median (REQ-50, REQ-51).
## Run it two times, on the computer of the baseline (#1495), with nothing else running and <folder> as an absolute path:
##   godot --headless --fixed-fps 60 --path unit-test-projects/video-transitions -s res://scripts/gd/measure_transitions.gd -- <folder>
##   godot --fixed-fps 60 --path unit-test-projects/video-transitions -s res://scripts/gd/measure_transitions.gd -- <folder>
## The headless run measures decoding, as the baseline. The second one, in a window, measures the pictures.
## The films have no sound and are not in the repository. Make them once in <folder>:
##   ffmpeg -f lavfi -i testsrc2=s=1280x720:r=24 -t 8 -c:v libvpx-vp9 -pix_fmt yuv420p -b:v 2M a_720.webm
##   ffmpeg -f lavfi -i mandelbrot=s=1280x720:r=24 -t 8 -c:v libvpx-vp9 -pix_fmt yuv420p -b:v 2M b_720.webm
##   ffmpeg -f lavfi -i testsrc2=s=1920x1080:r=24 -t 8 -c:v libvpx-vp9 -pix_fmt yuv420p -b:v 5M a_1080.webm
##   ffmpeg -f lavfi -i mandelbrot=s=1920x1080:r=24 -t 8 -c:v libvpx-vp9 -pix_fmt yuv420p -b:v 5M b_1080.webm

const RUNS := 5
const WARMUP := 10
## 4 seconds of the films, so the old film does not end while it is measured.
const FRAMES := 240
const GAME_FPS := 60.0
const FILM_FPS := 24.0
## Longer than one measurement, so every frame is in the middle of the change.
const CHANGE_SECONDS := 60.0
## Frames that are looked at for one change of one second.
const CHANGE_FRAMES := 90
const PASSES := 1000
## The crossfade of the player: one texture_blit pass.
const MIX_SHADER := "shader_type texture_blit;
render_mode blend_disabled;

uniform sampler2D old_picture : hint_blit_source0;
uniform sampler2D new_picture : hint_blit_source1;
uniform float progress;

void blit() {
	vec4 from = texture(old_picture, UV);
	vec4 to = texture(new_picture, UV);
	float alpha = mix(from.a, to.a, progress);
	vec3 rgb = mix(from.rgb * from.a, to.rgb * to.a, progress);
	COLOR0 = vec4(alpha > 0.0 ? rgb / alpha : vec3(0.0), alpha);
}
"

var _folder: String
var _first := Probe.new()
var _last := Probe.new()


## Writes down when its turn in the frame comes. The players come between the first and the last one.
class Probe extends Node:
	var time: int = 0

	func _process(_delta: float) -> void:
		time = Time.get_ticks_usec()


func _initialize() -> void:
	var args: PackedStringArray = OS.get_cmdline_user_args()
	if args.is_empty() or not FileAccess.file_exists(args[0].path_join("a_720.webm")):
		printerr("Give the folder with the films as the argument, see the head of this script.")
		quit(1)
		return
	_folder = args[0]
	if DisplayServer.get_name() == "headless":
		await _measure_decoding()
	else:
		await _measure_pictures()
	quit()


func _measure_decoding() -> void:
	_first.process_priority = -1000
	_last.process_priority = 1000
	root.add_child(_first)
	root.add_child(_last)
	var alone: Array[float] = []
	var small: Array[float] = []
	var large: Array[float] = []
	for _run: int in RUNS:
		var idle: float = await _frame_time("", "")
		alone.append(_per_picture(await _frame_time("a_720.webm", "") - idle))
		small.append(_per_picture(await _frame_time("a_720.webm", "b_720.webm") - idle))
		large.append(_per_picture(await _frame_time("a_1080.webm", "b_1080.webm") - idle))
	_print_head()
	_print_row("Crossfade, WebM 1280 x 720, per picture", "at most 5.2 ms", "%.2f ms" % _median(small))
	_print_row("Crossfade, WebM 1920 x 1080, per picture", "at most 11.3 ms", "%.2f ms" % _median(large))
	_print_row("Player without a change, WebM 1280 x 720, per picture", "2.1 ms, as today", "%.2f ms" % _median(alone))
	_print_row("Crossfade, 1280 x 720, on a phone", "baseline first", "not measured")
	_print_row("Crossfade, 1280 x 720, on the web", "baseline first", "not measured")


func _measure_pictures() -> void:
	var empty: int = 0
	var frames: int = 0
	for _run: int in RUNS:
		for mode: VideoStreamTransition.Mode in [VideoStreamTransition.MODE_CUT, VideoStreamTransition.MODE_CROSSFADE, VideoStreamTransition.MODE_FADE_OUT_IN]:
			empty += await _empty_frames(mode)
			frames += CHANGE_FRAMES
	var mixed: Array[float] = []
	for _run: int in RUNS:
		mixed.append(await _mix_time(Vector2i(1920, 1080)))
	_print_head()
	_print_row("Frames without a picture during a change by script, 60 frames per second", "0 (today 1)", "%d (of %d frames)" % [empty, frames])
	_print_row("Mixed picture, 1920 x 1080", "at most 0.018 ms", "%.4f ms" % _median(mixed))


## The mean time in microseconds that one frame takes between the two probes. Without names, no player runs.
func _frame_time(film: String, next_film: String) -> float:
	var player: VideoStreamPlayer = null
	if not film.is_empty():
		player = _add_player(film)
		if not next_film.is_empty():
			var transition := VideoStreamTransition.new()
			transition.duration = CHANGE_SECONDS
			player.transition_to(_film(next_film), transition)
	for _i: int in WARMUP: # The start is not part of the measurement.
		await process_frame
	var total: int = 0
	for _i: int in FRAMES:
		await process_frame
		total += _last.time - _first.time # Of the frame before.
	if player != null:
		if player.is_transitioning() == next_film.is_empty():
			printerr("The player of %s was not in the wanted state while it was measured." % film)
		player.free()
	return float(total) / FRAMES


## A film gives fewer pictures than the game has frames.
func _per_picture(microseconds_per_frame: float) -> float:
	return microseconds_per_frame * GAME_FPS / FILM_FPS / 1000.0


func _empty_frames(mode: VideoStreamTransition.Mode) -> int:
	var screen := DrawableTexture2D.new()
	var player: VideoStreamPlayer = _add_player("a_720.webm")
	player.target_texture = screen
	for _i: int in WARMUP:
		await process_frame
	var transition := VideoStreamTransition.new()
	transition.mode = mode
	transition.duration = 1.0
	transition.fade_out_duration = 0.5
	transition.fade_in_duration = 0.5
	player.transition_to(_film("b_720.webm"), transition)
	var empty: int = 0
	for _i: int in CHANGE_FRAMES:
		await RenderingServer.frame_post_draw
		var image: Image = screen.get_image()
		if image == null or image.is_empty() or image.get_pixelv(image.get_size() / 2).a < 0.99:
			empty += 1
	player.free()
	return empty


## Milliseconds of one mixing pass, with the time of the call: an upper bound.
func _mix_time(size: Vector2i) -> float:
	var shader := Shader.new()
	shader.code = MIX_SHADER
	var material := ShaderMaterial.new()
	material.shader = shader
	material.set_shader_parameter("progress", 0.5)
	var sources: Array[Texture2D] = [_picture(size, Color.RED), _picture(size, Color.BLUE)]
	var target: DrawableTexture2D = _picture(size, Color.BLACK)
	var rect := Rect2i(Vector2i.ZERO, size)
	target.blit_rect_multi(rect, sources, [], Color.WHITE, 0, material) # Compiles the shader.
	await process_frame
	target.get_image()
	# Reading a picture back waits for the graphics card. Its own time is taken off.
	var start: int = Time.get_ticks_usec()
	target.get_image()
	var reading: int = Time.get_ticks_usec() - start
	start = Time.get_ticks_usec()
	for _i: int in PASSES:
		target.blit_rect_multi(rect, sources, [], Color.WHITE, 0, material)
	target.get_image()
	return float(Time.get_ticks_usec() - start - reading) / PASSES / 1000.0


func _picture(size: Vector2i, color: Color) -> DrawableTexture2D:
	var picture := DrawableTexture2D.new()
	picture.setup(size.x, size.y, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, color)
	return picture


func _film(file_name: String) -> VideoStreamWebm:
	var film := VideoStreamWebm.new()
	film.file = _folder.path_join(file_name)
	return film


func _add_player(file_name: String) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.loop = true
	root.add_child(player)
	player.stream = _film(file_name)
	player.play()
	return player


func _print_head() -> void:
	print("| Case | Expected | Measured |")
	print("|---|---|---|")


func _print_row(case_name: String, expected: String, measured: String) -> void:
	print("| %s | %s | %s |" % [case_name, expected, measured])


func _median(times: Array[float]) -> float:
	times.sort()
	@warning_ignore("integer_division")
	return times[times.size() / 2]
