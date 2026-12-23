extends FeatureTest
## Checks of Animated Images (AnimatedImage, AnimatedImageTexture and the two importers). Same tests as scripts/cs/Test.cs.
## The checks of broken files print engine errors and one warning on purpose.

const FIRE := "res://resources/fire.gif" # 24 frames, 2.4 s, forever.
const ENEMY := "res://resources/enemy_walk.gif" # Imported as SpriteFrames, 8 frames of 100 ms.
const WAVE := "res://resources/wave.apng" # 8 frames of 100 ms, forever.
const EMOTE := "res://resources/emote.png" # 4 frames of 100 ms, plays twice.
const STILL := "res://resources/still.png"


func _wait_until(condition: Callable, timeout_msec: int = 8000) -> bool:
	var start := Time.get_ticks_msec()
	while not condition.call():
		if Time.get_ticks_msec() - start > timeout_msec:
			return false
		await get_tree().process_frame
	return true


func _wait_msec(msec: int) -> void:
	await get_tree().create_timer(msec / 1000.0, true, false, true).timeout


## An own player of the fire.
func _new_fire() -> AnimatedImageTexture:
	return load(FIRE).duplicate()


func _run_tests() -> void:
	_test_import()
	await _test_nodes()
	await _test_start()
	await _test_pause_and_restart()
	_test_jump()
	await _test_speed()
	await _test_loop_and_end()
	await _test_clock()
	await _test_copy()
	_test_mipmaps()
	await _test_slow_device()
	_test_load_at_runtime()
	_test_questions()
	_test_sprite_frames()
	_test_broken_files()


func _test_import() -> void:
	expect(load(FIRE) is AnimatedImageTexture, "a GIF is an AnimatedImageTexture")
	expect(load(WAVE) is AnimatedImageTexture, "an APNG is an AnimatedImageTexture")
	expect(load(EMOTE) is AnimatedImageTexture, "a PNG with an animation is an AnimatedImageTexture")
	expect(load(STILL) is CompressedTexture2D, "a still PNG is a normal texture")
	expect(load(ENEMY) is SpriteFrames, "a GIF imported as SpriteFrames")


func _test_nodes() -> void:
	var rect := TextureRect.new()
	var sprite_2d := Sprite2D.new()
	var sprite_3d := Sprite3D.new()
	for node: Node in [rect, sprite_2d, sprite_3d]:
		var fire := _new_fire()
		node.texture = fire
		add_child(node)
		expect(await _wait_until(func() -> bool: return fire.current_frame > 0), "it moves on a %s" % node.get_class())
		node.queue_free()


func _test_start() -> void:
	var fire := _new_fire()
	await _wait_msec(150)
	expect(not fire.is_playing(), "it does not play before the first use")
	expect_equal(fire.current_frame, 0, "it waits at frame 0")
	fire.get_rid()
	expect(fire.is_playing(), "it plays after the first use")


func _test_pause_and_restart() -> void:
	var fire := _new_fire()
	fire.get_rid()
	await _wait_until(func() -> bool: return fire.current_frame == 2)
	fire.paused = true
	await _wait_msec(200)
	expect_equal(fire.current_frame, 2, "paused holds the frame")
	expect(not fire.is_playing(), "paused does not play")
	fire.paused = false
	expect(await _wait_until(func() -> bool: return fire.current_frame == 3), "it goes on from there")
	fire.restart()
	expect_equal(fire.current_frame, 0, "restart goes back to frame 0")


func _test_jump() -> void:
	var fire := _new_fire()
	fire.current_frame = 20
	expect_equal(fire.current_frame, 20, "jump ahead")
	expect(fire.get_image().get_data() == fire.animated_image.get_frame_image(20).get_data(), "the picture of the frame")
	fire.current_frame = 3
	expect(fire.get_image().get_data() == fire.animated_image.get_frame_image(3).get_data(), "the picture after a jump back")


func _test_speed() -> void:
	var fire := _new_fire()
	fire.speed_scale = 0.0
	fire.get_rid()
	await _wait_msec(200)
	expect_equal(fire.current_frame, 0, "speed 0 stands still")
	fire.speed_scale = 4.0
	var start := Time.get_ticks_msec()
	await _wait_until(func() -> bool: return fire.current_frame == 16)
	var msec := Time.get_ticks_msec() - start
	expect(msec >= 350 and msec < 1200, "16 frames of 100 ms at speed 4 in about 400 ms: %d" % msec)


func _test_loop_and_end() -> void:
	var ends := [0]
	var emote: AnimatedImageTexture = load(EMOTE).duplicate()
	expect_equal(emote.loop_mode, AnimatedImageTexture.LOOP_FROM_FILE, "the loop mode is LOOP_FROM_FILE")
	emote.finished.connect(func() -> void: ends[0] += 1)
	var start := Time.get_ticks_msec()
	emote.get_rid()
	expect(await _wait_until(func() -> bool: return ends[0] == 1), "finished comes")
	var msec := Time.get_ticks_msec() - start
	expect(msec >= 700, "after two plays of 400 ms: %d" % msec)
	expect_equal(emote.current_frame, 3, "the last frame stays")
	expect(not emote.is_playing(), "it does not play after the end")

	emote.loop_mode = AnimatedImageTexture.LOOP_ONCE
	emote.restart()
	start = Time.get_ticks_msec()
	expect(await _wait_until(func() -> bool: return ends[0] == 2), "finished comes after one play")
	msec = Time.get_ticks_msec() - start
	expect(msec < 750, "one play of 400 ms: %d" % msec)

	emote.loop_mode = AnimatedImageTexture.LOOP_FOREVER
	emote.restart()
	await _wait_msec(1000)
	expect(emote.is_playing(), "LOOP_FOREVER does not end")
	expect_equal(ends[0], 2, "finished does not come")


func _test_clock() -> void:
	var fire := _new_fire()
	var circle := _new_fire()
	expect_equal(fire.clock, &"game", "the clock is game")
	circle.clock = &"always"
	fire.get_rid()
	circle.get_rid()
	get_tree().paused = true
	await _wait_msec(50)
	var frame := fire.current_frame
	expect(await _wait_until(func() -> bool: return circle.current_frame > 2), "always goes on while the game is paused")
	expect_equal(fire.current_frame, frame, "game stops with the game")
	get_tree().paused = false
	expect(await _wait_until(func() -> bool: return fire.current_frame > frame), "game goes on with the game")


func _test_copy() -> void:
	var fire := _new_fire()
	fire.get_rid()
	fire.current_frame = 10
	var copy: AnimatedImageTexture = fire.duplicate()
	expect_equal(copy.current_frame, 0, "the copy starts at frame 0")
	expect(copy.animated_image == fire.animated_image, "both share the file")
	copy.get_rid()
	fire.paused = true
	expect(await _wait_until(func() -> bool: return copy.current_frame == 1), "the copy has its own time")
	expect_equal(fire.current_frame, 10, "the first one stays")


func _test_mipmaps() -> void:
	var fire := _new_fire()
	var rid := fire.get_rid()
	expect(not fire.mipmaps, "mipmaps are off")
	fire.mipmaps = true
	expect(fire.get_image().has_mipmaps(), "the picture has mipmaps")
	expect_equal(fire.get_rid(), rid, "the texture stays the same")
	fire.mipmaps = false
	expect(not fire.get_image().has_mipmaps(), "the picture has no mipmaps")


func _test_slow_device() -> void:
	var fire := _new_fire()
	fire.get_rid()
	var skipped := 0
	var before := 0
	for i in 12:
		OS.delay_msec(150)
		await get_tree().process_frame
		if fire.current_frame > before + 1:
			skipped += 1
		before = fire.current_frame
	expect_equal(skipped, 0, "no frame is skipped")
	expect(before > 3, "it goes on: frame %d" % before)


func _test_load_at_runtime() -> void:
	var data: PackedByteArray = load(FIRE).animated_image.data
	var from_bytes := AnimatedImage.load_from_buffer(data)
	expect_equal(from_bytes.get_frame_count(), 24, "from bytes")
	var file := FileAccess.open("user://fire.gif", FileAccess.WRITE)
	file.store_buffer(data)
	file.close()
	var from_file := AnimatedImage.load_from_file("user://fire.gif")
	expect(from_file.data == data, "from user://")
	DirAccess.remove_absolute("user://fire.gif")
	var texture := AnimatedImageTexture.create_from_animated_image(from_file)
	expect(texture.animated_image == from_file, "a texture from it")
	expect_equal(texture.get_size(), Vector2(96, 96), "the texture has the size of the file")


func _test_questions() -> void:
	var fire: AnimatedImage = load(FIRE).animated_image
	expect_equal(fire.get_size(), Vector2i(96, 96), "size")
	expect_equal(fire.get_frame_count(), 24, "number of frames")
	expect(is_equal_approx(fire.get_frame_duration(0), 0.1), "time of a frame")
	expect(absf(fire.get_length() - 2.4) < 0.001, "length")
	expect_equal(fire.get_loop_count(), 0, "plays forever")
	expect_equal(load(EMOTE).animated_image.get_loop_count(), 2, "plays twice")
	var picture := fire.get_frame_image(5)
	expect_equal(picture.get_size(), Vector2i(96, 96), "a still picture")
	expect_equal(picture.get_format(), Image.FORMAT_RGBA8, "a still picture is RGBA8")


func _test_sprite_frames() -> void:
	var imported: SpriteFrames = load(ENEMY)
	expect_equal(imported.get_frame_count(&"default"), 8, "the imported frames")
	expect(is_equal_approx(imported.get_frame_duration(&"default", 0) / imported.get_animation_speed(&"default"), 0.1), "the imported times")
	var once := AnimatedImage.load_from_buffer(load(EMOTE).animated_image.data)
	var made := once.create_sprite_frames()
	expect_equal(made.get_frame_count(&"default"), 4, "the frames made in code")
	expect_equal(made.get_animation_loop_mode(&"default"), SpriteFrames.LOOP_LINEAR, "two plays loop")
	expect(made.get_frame_texture(&"default", 2).get_image().get_data() == once.get_frame_image(2).get_data(), "the picture of a frame")


func _test_broken_files() -> void:
	expect(AnimatedImage.load_from_buffer(PackedByteArray()) == null, "empty bytes give null")
	expect(AnimatedImage.load_from_buffer("hello".to_ascii_buffer()) == null, "a text gives null")
	expect(AnimatedImage.load_from_file("user://missing.gif") == null, "a missing file gives null")
	expect(AnimatedImageTexture.create_from_animated_image(null) == null, "no image gives null")
	expect(AnimatedImage.new().create_sprite_frames() == null, "an empty object gives no sprite frames")
	var data: PackedByteArray = load(FIRE).animated_image.data
	var cut := AnimatedImage.load_from_buffer(data.slice(0, data.size() / 2))
	expect(cut != null and cut.get_frame_count() > 0 and cut.get_frame_count() < 24, "the good frames of a cut file stay")
