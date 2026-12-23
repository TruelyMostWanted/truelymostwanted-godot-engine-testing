extends Node
## Measurement of Paint On Textures: the time on the main thread to send a changed part, and one frame of a stroke. Median of 50 runs.
## Not headless, because without graphics nothing is sent. Expected and measured values: the Measurements section of the wiki guide.

const RUNS: int = 50


func _ready() -> void:
	await get_tree().process_frame
	var texture: DrawableTexture2D = DrawableTexture2D.new()
	texture.picture = PaintPicture.create(Vector2i(2048, 2048), Color.STEEL_BLUE)
	var layer: PaintLayer = texture.picture.get_layer(0)
	# Expected: at most 0.05 ms.
	_print_case("Send 256 x 256 px into 2048 x 2048", func(run: int) -> void: layer.fill_rectangle(Rect2i(512, 512, 256, 256), _color(run)), false)
	# Expected: at most 2.4 ms.
	_print_case("Send 2048 x 2048 px, after a large fill", func(run: int) -> void: layer.fill_rectangle(Rect2i(0, 0, 2048, 2048), _color(run)), false)

	# The parts of the large send: the picture without the texture, and the same upload without paint code. Both only for comparison.
	_print_part("Part of it: the image of 1 layer of 2048 x 2048 px", func(_run: int) -> void: texture.picture.get_image())
	var images: Array[Image] = []
	for run: int in 2:
		images.append(Image.create_empty(2048, 2048, false, Image.FORMAT_RGBA8))
		images[run].fill(_color(run))
	var plain_texture: ImageTexture = ImageTexture.create_from_image(images[0])
	_print_part("For comparison: ImageTexture.update() with 2048 x 2048 px", func(run: int) -> void: plain_texture.update(images[run % 2]))

	# Expected: baseline first.
	for _i: int in 3:
		layer = texture.picture.add_layer()
	var brush: PaintBrush = PaintBrush.new()
	brush.size = 64
	brush.hardness = 0.5
	var stroke: Callable = func(run: int) -> void:
		var from: Vector2 = Vector2(200 + run * 20, 1000)
		layer.draw_stroke([from, from + Vector2(20, 5)], Color.RED, brush)
	_print_case("Brush of 64 px, one frame of a stroke, 4 layers", stroke, true)
	get_tree().quit()


func _color(run: int) -> Color:
	return Color.RED if run % 2 == 0 else Color.GREEN


func _print_case(name_of_case: String, paint: Callable, with_paint: bool) -> void:
	var times: Array[int] = []
	for run: int in RUNS:
		var start: int = Time.get_ticks_usec()
		paint.call(run)
		if not with_paint:
			start = Time.get_ticks_usec()
		RenderingServer.frame_pre_draw.emit()  # The texture sends its changed part on this signal.
		times.append(Time.get_ticks_usec() - start)
		RenderingServer.force_draw(false)
	times.sort()
	@warning_ignore("integer_division")
	print("%s: %.3f ms" % [name_of_case, times[RUNS / 2] / 1000.0])


func _print_part(name_of_part: String, work: Callable) -> void:
	var times: Array[int] = []
	for run: int in RUNS:
		var start: int = Time.get_ticks_usec()
		work.call(run)
		times.append(Time.get_ticks_usec() - start)
		RenderingServer.force_draw(false)
	times.sort()
	@warning_ignore("integer_division")
	print("%s: %.3f ms" % [name_of_part, times[RUNS / 2] / 1000.0])
