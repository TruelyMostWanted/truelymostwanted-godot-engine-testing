extends FeatureTest
## Checks of Video On Many Surfaces (VideoStreamPlayer.target_texture and output_mode). Same tests as scripts/cs/Test.cs.
## A headless run checks sizes, state and sound, then starts this scene in a window once per renderer to check the pixels.

const RES := "res://resources/"
const SCENE := "res://scenes/test_gd.tscn"
const RENDERERS: Array[String] = ["gl_compatibility", "mobile", "forward_plus"]
const FILMS := {"testsrc.webm": Vector2(64, 64), "testsrc_alpha.webm": Vector2(64, 64), "vp8_vorbis.webm": Vector2(64, 64), "vp8_alpha.webm": Vector2(64, 64), "clip.ogv": Vector2(64, 48), "clip_sound.ogv": Vector2(64, 48)}
const FILMS_WITH_SOUND: Array[String] = ["testsrc.webm", "vp8_vorbis.webm", "clip_sound.ogv"]
const WAIT_MS := 5000
const SILENCE_DB := -60.0
const BYTE_TOLERANCE := 2
# A red bar of testsrc.webm and clip.ogv, in every picture.
const RED_PIXEL := Vector2i(48, 16)


func _run_tests() -> void:
	print("  renderer: %s" % RenderingServer.get_current_rendering_method())
	_test_properties()
	await _test_size()
	await _test_wrong_format()
	await _test_hidden_and_removed()
	await _test_two_players()
	await _test_two_copies_of_a_scene()
	await _test_formats_and_sound()
	if DisplayServer.get_name() == "headless":
		_test_renderers()
		return
	await _test_clear_and_copy()
	await _test_only_new_pictures()
	await _test_last_picture()
	await _test_surfaces()


func _test_properties() -> void:
	var player := _add_player("testsrc.webm", null)
	expect(player.target_texture == null, "target_texture is null by default")
	expect_equal(player.output_mode, VideoStreamPlayer.OUTPUT_MODE_AUTO, "output_mode is Auto by default")
	expect_equal(player.get_minimum_size(), Vector2(64, 64), "REQ-4: without a texture the player has the size of the film")
	var screen := DrawableTexture2D.new()
	player.target_texture = screen
	expect(player.target_texture == screen, "target_texture keeps the texture")
	expect_equal(player.get_minimum_size(), Vector2.ZERO, "Auto with a texture takes no space")
	player.output_mode = VideoStreamPlayer.OUTPUT_MODE_DIRECT_AND_TEXTURE
	expect_equal(player.get_minimum_size(), Vector2(64, 64), "Direct And Texture takes the space of the film")
	player.output_mode = VideoStreamPlayer.OUTPUT_MODE_TEXTURE_ONLY
	expect_equal(player.get_minimum_size(), Vector2.ZERO, "Texture Only takes no space")
	print("  The next ERROR is expected: output mode 3")
	player.set("output_mode", 3)
	expect_equal(player.output_mode, VideoStreamPlayer.OUTPUT_MODE_TEXTURE_ONLY, "an invalid output mode changes nothing")
	player.free()


func _test_size() -> void:
	var screen := DrawableTexture2D.new()
	var player := _add_player("", screen)
	expect_equal(screen.get_size(), Vector2(64, 64), "REQ-6: 64 x 64 before any film is chosen")
	player.stream = load(RES + "clip.ogv")
	expect_equal(screen.get_size(), Vector2(64, 48), "REQ-6: the size of the film before the start")
	player.play()
	await _wait(0.2)
	player.stream = load(RES + "testsrc.webm")
	player.play()
	await _wait(0.2)
	expect_equal(screen.get_size(), Vector2(64, 64), "REQ-5, REQ-6: the size of the next film")
	player.stream = null
	expect_equal(screen.get_size(), Vector2(64, 64), "REQ-5: no film keeps the size")
	screen.setup(128, 100, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, Color.TRANSPARENT)
	player.stream = load(RES + "clip.ogv")
	player.play()
	await _wait(0.2)
	expect_equal(screen.get_size(), Vector2(128, 100), "REQ-7: an own size stays")
	player.free()


func _test_wrong_format() -> void:
	var screen := DrawableTexture2D.new()
	screen.setup(32, 32, DrawableTexture2D.DRAWABLE_FORMAT_RGBAF, Color.TRANSPARENT)
	print("  The next ERROR is expected: a texture that is not RGBA8")
	var player := _add_player("testsrc.webm", screen)
	player.play()
	expect(await _wait_until(func() -> bool: return player.stream_position > 0.2), "REQ-20: the film goes on with a wrong format")
	expect_equal(screen.get_size(), Vector2(32, 32), "REQ-20: the texture is not changed")
	expect_equal(player.get_minimum_size(), Vector2(64, 64), "REQ-20: in Auto the player draws itself")
	player.free()


func _test_hidden_and_removed() -> void:
	var screen := DrawableTexture2D.new()
	var player := _add_player("testsrc.webm", screen)
	player.hide()
	player.play()
	expect(await _wait_until(func() -> bool: return player.stream_position > 0.2), "REQ-14: a hidden player goes on")
	remove_child(player)
	expect(not player.is_playing(), "REQ-14: a player that leaves the scene stops")
	expect_equal(screen.get_size(), Vector2(64, 64), "REQ-14: the texture keeps its size")
	_expect_same_picture(player, "REQ-14: the texture stays as stop() left it")
	player.free()


func _test_two_players() -> void:
	# The films have different sizes, so the size of the texture tells who writes.
	var screen := DrawableTexture2D.new()
	var first := _add_player("testsrc.webm", screen)
	first.loop = true
	first.play()
	await _wait(0.2)
	var second := _add_player("clip.ogv", screen)
	expect_equal(screen.get_size(), Vector2(64, 64), "REQ-15: a second player that is not started changes nothing")
	second.play()
	var flickers := 0
	var end: int = Time.get_ticks_msec() + 500
	while Time.get_ticks_msec() < end:
		if screen.get_size() != Vector2(64, 48):
			flickers += 1
		await get_tree().process_frame
	expect_equal(flickers, 0, "REQ-15: only the player that was started last is visible")
	first.play()
	expect_equal(screen.get_size(), Vector2(64, 64), "REQ-15: play() brings the first player back")
	second.play()
	expect_equal(screen.get_size(), Vector2(64, 48), "REQ-15: play() brings the second player back")
	second.stop()
	expect(await _wait_until(func() -> bool: return screen.get_size() == Vector2(64, 64)), "REQ-15: the first player takes over when the second stops")
	first.free()
	second.free()


func _test_two_copies_of_a_scene() -> void:
	for local: bool in [false, true]:
		var screen := DrawableTexture2D.new()
		screen.resource_local_to_scene = local
		var tv := Control.new()
		tv.name = "TV"
		var tv_player := VideoStreamPlayer.new()
		tv_player.name = "Player"
		tv_player.target_texture = screen
		tv.add_child(tv_player)
		tv_player.owner = tv
		var tv_surface := TextureRect.new()
		tv_surface.name = "Surface"
		tv_surface.texture = screen
		tv.add_child(tv_surface)
		tv_surface.owner = tv
		var scene := PackedScene.new()
		expect_equal(scene.pack(tv), OK, "the TV scene is packed")
		tv.free()
		var first: Node = scene.instantiate()
		var second: Node = scene.instantiate()
		add_child(first)
		add_child(second)
		var first_texture: Texture2D = first.get_node("Surface").texture
		var second_texture: Texture2D = second.get_node("Surface").texture
		if local:
			first.get_node("Player").stream = load(RES + "testsrc.webm")
			second.get_node("Player").stream = load(RES + "clip.ogv")
			first.get_node("Player").play()
			second.get_node("Player").play()
			await _wait(0.3)
			expect_equal(first_texture.get_size(), Vector2(64, 64), "REQ-16: Local to Scene, the first copy shows its film")
			expect_equal(second_texture.get_size(), Vector2(64, 48), "REQ-16: Local to Scene, the second copy shows another film")
			_expect_same_picture(first.get_node("Player"), "REQ-16: the picture of the first copy")
			_expect_same_picture(second.get_node("Player"), "REQ-16: the picture of the second copy")
		else:
			expect(first_texture == second_texture, "REQ-16: without Local to Scene the copies share the texture")
		first.free()
		second.free()


func _test_formats_and_sound() -> void:
	for bus_name: String in ["Film", "Other"]:
		AudioServer.add_bus()
		AudioServer.set_bus_name(AudioServer.bus_count - 1, bus_name)
	var film_bus: int = AudioServer.get_bus_index("Film")
	var other_bus: int = AudioServer.get_bus_index("Other")
	for file_name: String in FILMS:
		var screen := DrawableTexture2D.new()
		var player := _add_player(file_name, screen)
		player.bus = "Film"
		player.play()
		var film_peak: float = -200.0
		var other_peak: float = -200.0
		var end: int = Time.get_ticks_msec() + WAIT_MS
		while player.is_playing() and Time.get_ticks_msec() < end:
			await get_tree().process_frame
			film_peak = maxf(film_peak, AudioServer.get_bus_peak_volume_left_db(film_bus, 0))
			other_peak = maxf(other_peak, AudioServer.get_bus_peak_volume_left_db(other_bus, 0))
		expect(not player.is_playing(), "REQ-25: %s plays to its end" % file_name)
		expect_equal(screen.get_size(), FILMS[file_name], "REQ-25: %s is in the texture" % file_name)
		_expect_same_picture(player, "REQ-25: %s, the picture of the player" % file_name)
		if FILMS_WITH_SOUND.has(file_name):
			expect(film_peak > SILENCE_DB, "REQ-25: %s, the sound is on the bus of the player (%.1f dB)" % [file_name, film_peak])
			expect(other_peak < SILENCE_DB, "REQ-25: %s, no sound on another bus" % file_name)
		player.free()
	AudioServer.remove_bus(other_bus)
	AudioServer.remove_bus(film_bus)


func _test_renderers() -> void:
	var no_display: bool = OS.get_name() == "Linux" and not OS.has_environment("DISPLAY") and not OS.has_environment("WAYLAND_DISPLAY")
	if no_display or not OS.has_feature("pc"):
		print("  SKIP  pixels in the three renderers (needs a desktop with a display)")
		return
	for renderer: String in RENDERERS:
		var args: PackedStringArray = ["--rendering-method", renderer, "--audio-driver", "Dummy", "--path", ProjectSettings.globalize_path("res://"), SCENE]
		var output: Array = []
		var code: int = OS.execute(OS.get_executable_path(), args, output, true)
		var text: String = output[0]
		var passed: bool = code == 0 and text.contains("renderer: " + renderer) and not text.contains("SCRIPT ERROR")
		if not expect(passed, "REQ-24: all checks pass in a window with %s" % renderer):
			print(text)


func _test_clear_and_copy() -> void:
	# Every pixel of the film has the alpha 128. Blending on the transparent texture would halve its colors.
	var copy := DrawableTexture2D.new()
	var player := _add_player("half_alpha.webm", copy)
	await _pause_at(player, 0.2)
	var color: Color = copy.get_image().get_pixelv(RED_PIXEL)
	expect_equal(color.a8, 128, "REQ-8: a half transparent film stays half transparent")
	expect(color.r > 0.9, "REQ-8: its red stays bright (%.2f)" % color.r)
	_expect_same_picture(player, "REQ-3, REQ-8: cleared and copied, nothing is blended")
	player.free()

	# 64 x 48 in 128 x 128 is 128 x 96, with 16 empty pixels above and below.
	var square := DrawableTexture2D.new()
	square.setup(128, 128, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, Color.WHITE)
	player = _add_player("clip.ogv", square)
	await _pause_at(player, 0.2)
	var fitted: Image = square.get_image()
	expect_equal(fitted.get_pixel(64, 0), Color(0, 0, 0, 0), "REQ-7: transparent above the film")
	expect_equal(fitted.get_pixel(64, 15), Color(0, 0, 0, 0), "REQ-7: transparent up to the film")
	expect_equal(fitted.get_pixel(64, 16).a, 1.0, "REQ-7: the first row of the film")
	expect_equal(fitted.get_pixel(64, 111).a, 1.0, "REQ-7: the last row of the film")
	expect_equal(fitted.get_pixel(64, 112), Color(0, 0, 0, 0), "REQ-7: transparent below the film")
	expect(_is_red(fitted, RED_PIXEL * 2 + Vector2i(0, 16)), "REQ-7: the film is not distorted")
	player.free()


func _test_only_new_pictures() -> void:
	var screen := DrawableTexture2D.new()
	screen.setup(128, 128, DrawableTexture2D.DRAWABLE_FORMAT_RGBA8, Color.TRANSPARENT)
	var player := _add_player("clip.ogv", screen)
	await _pause_at(player, 0.2)
	var white: Image = Image.create_empty(1, 1, false, Image.FORMAT_RGBA8)
	white.fill(Color.WHITE)
	screen.blit_rect(Rect2i(0, 0, 4, 4), ImageTexture.create_from_image(white), Color.RED)
	await _wait(0.3)
	expect(_is_red(screen.get_image(), Vector2i(1, 1)), "REQ-12: a drawn pixel stays while the film is paused")
	player.paused = false
	expect(await _wait_until(func() -> bool: return screen.get_image().get_pixel(1, 1) == Color(0, 0, 0, 0)), "REQ-3: the next picture clears the whole texture")
	player.free()


func _test_last_picture() -> void:
	for file_name: String in ["testsrc.webm", "clip.ogv"]:
		var screen := DrawableTexture2D.new()
		var player := _add_player(file_name, screen)
		player.play()
		await _wait_until(func() -> bool: return not player.is_playing())
		expect(_is_red(screen.get_image(), RED_PIXEL), "REQ-26: %s, the last picture stays in the texture" % file_name)
		expect(_is_red(player.get_video_texture().get_image(), RED_PIXEL), "REQ-26: %s, the last picture stays in the player" % file_name)
		_expect_same_picture(player, "REQ-12: %s, the same picture at the end" % file_name)

		player.play()
		player.stream_position = 0.5
		await _pause_at(player, 0.5)
		_expect_same_picture(player, "REQ-12: %s, the same picture after a jump" % file_name)
		var before: PackedByteArray = screen.get_image().get_data()
		player.stream = null
		expect(screen.get_image().get_data() == before, "REQ-5: %s, without a film the last picture stays" % file_name)

		player.stream = load(RES + file_name)
		player.paused = false
		player.play()
		await _wait_until(func() -> bool: return player.stream_position > 0.2)
		player.stop()
		_expect_same_picture(player, "REQ-12: %s, the same picture after stop()" % file_name)

		player.target_texture = null
		player.play()
		await _wait_until(func() -> bool: return not player.is_playing())
		expect(_is_red(player.get_video_texture().get_image(), RED_PIXEL), "REQ-26: %s, the last picture stays without a texture too" % file_name)
		player.free()


func _test_surfaces() -> void:
	# Four places of 64 x 64 pixels: a control, a 2D node, a 3D material and the player itself.
	var screen := DrawableTexture2D.new()
	var viewport := SubViewport.new()
	viewport.size = Vector2i(256, 64)
	viewport.own_world_3d = true
	viewport.transparent_bg = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(viewport)
	var control := TextureRect.new()
	control.texture = screen
	viewport.add_child(control)
	var sprite := Sprite2D.new()
	sprite.texture = screen
	sprite.position = Vector2(96, 32)
	viewport.add_child(sprite)
	var material := StandardMaterial3D.new()
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.albedo_texture = screen
	var quad := QuadMesh.new()
	quad.size = Vector2(64, 64)
	var tv := MeshInstance3D.new()
	tv.mesh = quad
	tv.material_override = material
	tv.position = Vector3(32, 0, 0)
	viewport.add_child(tv)
	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 64
	camera.position = Vector3(0, 0, 10)
	viewport.add_child(camera)
	var player := VideoStreamPlayer.new()
	player.position = Vector2(192, 0)
	player.stream = load(RES + "testsrc.webm")
	player.target_texture = screen
	viewport.add_child(player)
	await _pause_at(player, 0.2)

	var picture: Image = await _render(viewport)
	expect(_is_red(picture, RED_PIXEL), "REQ-2: the film on a control")
	expect(_is_red(picture, RED_PIXEL + Vector2i(64, 0)), "REQ-2: the film on a 2D node")
	expect(_is_red(picture, RED_PIXEL + Vector2i(128, 0)), "REQ-2: the film on a 3D material")
	expect(not _is_red(picture, RED_PIXEL + Vector2i(192, 0)), "Auto with a texture: the player does not draw itself")
	player.output_mode = VideoStreamPlayer.OUTPUT_MODE_DIRECT_AND_TEXTURE
	picture = await _render(viewport)
	expect(_is_red(picture, RED_PIXEL + Vector2i(192, 0)), "Direct And Texture: the player draws itself")
	player.output_mode = VideoStreamPlayer.OUTPUT_MODE_AUTO
	player.target_texture = null
	picture = await _render(viewport)
	expect(_is_red(picture, RED_PIXEL + Vector2i(192, 0)), "REQ-4: without a texture the player draws itself")
	expect(_is_red(picture, RED_PIXEL), "the last picture stays on the surfaces when the link ends")
	viewport.free()


func _add_player(file_name: String, screen: DrawableTexture2D) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	if not file_name.is_empty():
		player.stream = load(RES + file_name)
	player.target_texture = screen
	add_child(player)
	return player


func _pause_at(player: VideoStreamPlayer, position: float) -> void:
	player.play()
	await _wait_until(func() -> bool: return player.stream_position > position)
	player.paused = true


func _wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout


func _wait_until(condition: Callable) -> bool:
	var end: int = Time.get_ticks_msec() + WAIT_MS
	while not condition.call() and Time.get_ticks_msec() < end:
		await get_tree().process_frame
	return condition.call()


func _render(viewport: SubViewport) -> Image:
	for _i: int in 2:
		await RenderingServer.frame_post_draw
	return viewport.get_texture().get_image()


func _is_red(image: Image, pixel: Vector2i) -> bool:
	var color: Color = image.get_pixelv(pixel)
	return color.r > 0.8 and color.g < 0.2 and color.b < 0.2 and color.a > 0.8


## Compares the target texture with the picture of the player. Without a renderer there are no pixels to compare.
func _expect_same_picture(player: VideoStreamPlayer, message: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var picture: Image = player.get_video_texture().get_image()
	picture.convert(Image.FORMAT_RGBA8)
	var expected: PackedByteArray = picture.get_data()
	var actual: PackedByteArray = player.target_texture.get_image().get_data()
	if not expect_equal(actual.size(), expected.size(), message + ", bytes"):
		return
	var difference := 0
	for i: int in expected.size():
		difference = maxi(difference, absi(actual[i] - expected[i]))
	expect(difference <= BYTE_TOLERANCE, "%s (largest difference %d of 255)" % [message, difference])
