extends Node
## Measurement of Video On Many Surfaces (REQ-13, REQ-22). Prints one table row per case: Expected | Measured.
## Needs a window. Run once per renderer, from the repository folder:
##   godot --rendering-method forward_plus --path unit-test-projects/video-on-many-surfaces res://scenes/measure_gd.tscn
## The time per picture is the longer frame with COPIES pictures, minus the frame without them, over FRAMES frames.

const FILM := "res://resources/testsrc.webm"
const FRAMES := 120
const WARM_UP_FRAMES := 30
const COPIES := 50
const COUNT_SECONDS := 10.0

var _pictures: int = 0


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		printerr("The measurement needs a window.")
		get_tree().quit(1)
		return
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	var build: String = "debug" if OS.is_debug_build() else "release"
	print("%s, %s, %s, %s build" % [OS.get_name(), RenderingServer.get_video_adapter_name(), RenderingServer.get_current_rendering_method(), build])
	print("| Case | Expected | Measured |")
	print("|---|---|---|")
	if OS.has_feature("mobile") or OS.has_feature("web"):
		await _measure_time(Vector2i(1280, 720), false, "baseline first")
	else:
		await _measure_time(Vector2i(1920, 1080), false, "at most 0.03 ms")
		await _measure_time(Vector2i(3840, 2160), false, "at most 0.11 ms")
		await _measure_time(Vector2i(1920, 1080), true, "at most 0.23 ms")
	await _measure_count(true)
	await _measure_count(false)
	get_tree().quit()


func _measure_time(size: Vector2i, mipmaps: bool, expected: String) -> void:
	var screen := DrawableTexture2D.new()
	screen.setup(size.x, size.y, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, Color.TRANSPARENT, mipmaps)
	var player := _add_player(screen)
	player.play()
	await get_tree().create_timer(0.3).timeout
	player.paused = true
	var frame_without: float = await _measure_frame(player, 0)
	var frame_with: float = await _measure_frame(player, COPIES)
	var time: float = (frame_with - frame_without) / COPIES
	var title: String = "Clear, copy and mipmaps" if mipmaps else "Clear and copy"
	print("| %s, %d x %d | %s | %.4f ms |" % [title, size.x, size.y, expected, time])
	player.free()


## The length of one frame in ms. Each `changed` of the film texture is a new picture for the player.
func _measure_frame(player: VideoStreamPlayer, copies: int) -> float:
	var film: Texture2D = player.get_video_texture()
	var start := 0
	for frame: int in WARM_UP_FRAMES + FRAMES:
		if frame == WARM_UP_FRAMES:
			start = Time.get_ticks_usec()
		for _i: int in copies:
			film.emit_changed()
		await get_tree().process_frame
	return (Time.get_ticks_usec() - start) / 1000.0 / FRAMES


## Draws a pixel into the texture. When it is gone, the player has made a copy.
func _measure_count(paused: bool) -> void:
	Engine.max_fps = 60
	var white: Image = Image.create_empty(1, 1, false, Image.FORMAT_RGBA8)
	white.fill(Color.WHITE)
	var brush: ImageTexture = ImageTexture.create_from_image(white)
	var screen := DrawableTexture2D.new()
	screen.setup(128, 64, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, Color.TRANSPARENT)
	var player := _add_player(screen)
	player.loop = true
	player.play()
	await get_tree().create_timer(0.3).timeout
	player.paused = paused
	player.get_video_texture().changed.connect(_on_new_picture)
	_pictures = 0
	var copies := 0
	screen.blit_rect(Rect2i(0, 0, 1, 1), brush)
	var end: int = Time.get_ticks_msec() + int(COUNT_SECONDS * 1000.0)
	while Time.get_ticks_msec() < end:
		await get_tree().process_frame
		if screen.get_image().get_pixel(0, 0).a == 0.0:
			copies += 1
			screen.blit_rect(Rect2i(0, 0, 1, 1), brush)
	if paused:
		print("| Copies while paused for 10 s | 0 | %d |" % copies)
	else:
		print("| Copies compared with new pictures of the player in 10 s | %d | %d |" % [_pictures, copies])
	player.free()


func _add_player(screen: DrawableTexture2D) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.stream = load(FILM)
	player.target_texture = screen
	add_child(player)
	return player


func _on_new_picture() -> void:
	_pictures += 1
