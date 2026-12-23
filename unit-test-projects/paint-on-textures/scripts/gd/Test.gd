extends FeatureTest
## Full API test of Paint On Textures: every method, property, signal and enum. Same tests as scripts/cs/Test.cs.

const RED: Color = Color(1, 0, 0)
const BLUE: Color = Color(0, 0, 1)

var _steps: Array[PaintStep] = []


func _run_tests() -> void:
	_test_brush()
	_test_layer()
	_test_picture()
	_test_texture()
	_test_save_and_load()
	_test_png()
	_test_wrong_input()
	await _test_canvas()
	await _test_editor()
	_test_parts()


func _test_brush() -> void:
	var brush: PaintBrush = PaintBrush.new()
	expect_equal([brush.size, brush.hardness, brush.opacity, brush.spacing], [8, 1.0, 1.0, 0.25], "defaults of a brush")
	expect_equal(brush.tip, null, "a new brush is round")
	brush.size = 12
	brush.hardness = 0.5
	brush.opacity = 0.75
	brush.spacing = 0.5
	expect_equal([brush.size, brush.hardness, brush.opacity, brush.spacing], [12, 0.5, 0.75, 0.5], "a brush keeps its values")


## No control and no display: this is what a server without graphics can do.
func _test_layer() -> void:
	var layer: PaintLayer = PaintPicture.create(Vector2i(32, 32)).get_layer(0)
	var regions: Array[Rect2i] = []
	layer.region_changed.connect(func(region: Rect2i) -> void: regions.append(region))
	var brush: PaintBrush = PaintBrush.new()
	brush.size = 4
	layer.fill_rectangle(Rect2i(0, 0, 32, 32), BLUE)
	expect_equal(regions, [Rect2i(0, 0, 32, 32)], "region_changed names the changed part")
	layer.draw_stroke([Vector2(4, 16), Vector2(28, 16)], RED, brush)
	expect_equal(layer.image.get_pixel(16, 16), RED, "draw_stroke")
	layer.erase_stroke([Vector2(4, 16), Vector2(28, 16)], brush)
	expect_equal(layer.image.get_pixel(16, 16).a, 0.0, "erase_stroke")
	layer.fill_rectangle(Rect2i(0, 0, 32, 32), BLUE)
	layer.draw_rectangle(Rect2i(4, 4, 24, 24), RED, brush)
	expect_equal([layer.image.get_pixel(4, 16), layer.image.get_pixel(16, 16)], [RED, BLUE], "draw_rectangle paints only the edge")
	layer.fill_area(Vector2i(16, 16), Color.GREEN)
	expect_equal([layer.image.get_pixel(16, 16), layer.image.get_pixel(0, 0)], [Color.GREEN, BLUE], "fill_area stops at the edge")
	layer.fill_rectangle(Rect2i(0, 0, 32, 32), BLUE)
	layer.draw_ellipse(Rect2i(4, 4, 24, 24), RED, brush)
	expect_equal([layer.image.get_pixel(4, 16), layer.image.get_pixel(16, 16)], [RED, BLUE], "draw_ellipse paints only the edge")
	layer.fill_ellipse(Rect2i(4, 4, 24, 24), RED)
	expect_equal([layer.image.get_pixel(16, 16), layer.image.get_pixel(4, 4)], [RED, BLUE], "fill_ellipse leaves the corners")


func _test_picture() -> void:
	var picture: PaintPicture = PaintPicture.create(Vector2i(8, 8), BLUE)
	var changes: Array[int] = [0, 0]
	picture.layers_changed.connect(func() -> void: changes[0] += 1)
	picture.region_changed.connect(func(_region: Rect2i) -> void: changes[1] += 1)
	expect_equal(picture.get_size(), Vector2i(8, 8), "size of a picture")
	var top: PaintLayer = picture.add_layer()
	top.fill_rectangle(Rect2i(0, 0, 8, 8), RED)
	expect_equal(changes, [1, 1], "layers_changed and region_changed")
	expect_equal(picture.get_image().get_pixel(4, 4), RED, "the highest layer covers the others")
	top.visible = false
	expect_equal(picture.get_image().get_pixel(4, 4), BLUE, "a hidden layer is not in the flat image")
	top.visible = true
	picture.move_layer(1, 0)
	expect_equal(picture.get_layer(0), top, "move_layer")
	picture.merge_layer_down(1)
	expect_equal([picture.get_layer_count(), picture.get_layer(0).image.get_pixel(4, 4)], [1, BLUE], "merge_layer_down")
	picture.add_layer()
	picture.add_layer()
	picture.remove_layer(2)
	expect_equal(picture.get_layer_count(), 2, "remove_layer")
	picture.merge_all_layers()
	expect_equal(picture.get_layer_count(), 1, "merge_all_layers")
	expect_equal([PaintPicture.MAX_SIZE, PaintPicture.MAX_LAYERS], [4096, 16], "limits of a picture")


func _test_texture() -> void:
	var texture: DrawableTexture2D = DrawableTexture2D.new()
	texture.picture = PaintPicture.create(Vector2i(16, 8), BLUE)
	expect_equal(texture.get_size(), Vector2(16, 8), "the texture has the size of its picture")
	expect_equal(texture.get_format(), Image.FORMAT_RGBA8, "a painted texture is RGBA8")
	texture.picture = null
	expect_equal(texture.picture, null, "a picture can be taken away")


func _test_save_and_load() -> void:
	var texture: DrawableTexture2D = DrawableTexture2D.new()
	texture.picture = PaintPicture.create(Vector2i(8, 8), BLUE)
	texture.picture.get_layer(0).resource_name = "Shield"
	var star: PaintLayer = texture.picture.add_layer()
	star.fill_rectangle(Rect2i(0, 0, 4, 8), RED)
	star.opacity = 0.5
	for path: String in ["user://painted.tres", "user://painted.res"]:
		expect_equal(ResourceSaver.save(texture, path), OK, "save %s" % path)
		var loaded: DrawableTexture2D = ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)
		expect_equal(loaded.picture.get_layer_count(), 2, "loaded layers of %s" % path)
		expect_equal(loaded.picture.get_layer(0).resource_name, "Shield", "loaded name of a layer")
		expect_equal(loaded.picture.get_layer(1).opacity, 0.5, "loaded opacity of a layer")
		expect_equal(loaded.picture.get_image().get_data(), texture.picture.get_image().get_data(), "loaded pixels of %s" % path)
		DirAccess.remove_absolute(path)
	var copy: PaintPicture = texture.picture.duplicate(true)
	copy.get_layer(0).fill_rectangle(Rect2i(0, 0, 8, 8), RED)
	expect_equal(texture.picture.get_layer(0).image.get_pixel(4, 4), BLUE, "duplicate(true) has its own pixels")


func _test_png() -> void:
	var picture: PaintPicture = PaintPicture.create(Vector2i(8, 8), BLUE)
	picture.get_layer(0).fill_rectangle(Rect2i(0, 0, 4, 8), RED)
	expect_equal(picture.get_image().save_png("user://painted.png"), OK, "save as PNG")
	var loaded: PaintPicture = PaintPicture.create_from_image(Image.load_from_file("user://painted.png"))
	expect_equal(loaded.get_image().get_data(), picture.get_image().get_data(), "a PNG makes the same picture again")
	DirAccess.remove_absolute("user://painted.png")


func _test_wrong_input() -> void:
	var picture: PaintPicture = PaintPicture.create(Vector2i(8, 8), BLUE)
	var brush: PaintBrush = PaintBrush.new()
	var float_texture: DrawableTexture2D = DrawableTexture2D.new()
	float_texture.set_format(DrawableTexture2D.DRAWABLE_FORMAT_RGBAH)
	var editor: PaintEditor = PaintEditor.new()
	Engine.print_error_messages = false
	expect_equal(PaintPicture.create(Vector2i(0, 8)), null, "a side of 0 gives null")
	expect_equal(PaintPicture.create(Vector2i(4097, 8)), null, "a side of 4097 gives null")
	expect_equal(PaintPicture.create_from_image(null), null, "no image gives null")
	picture.remove_layer(0)
	picture.remove_layer(5)
	picture.move_layer(0, 3)
	expect_equal(picture.get_layer_count(), 1, "the last layer cannot be removed")
	brush.size = 0
	expect_equal(brush.size, 8, "a brush of 0 px is refused")
	float_texture.picture = picture
	expect_equal(float_texture.picture, null, "a float texture takes no picture")
	editor.undo_memory_limit = -1
	expect_equal(editor.undo_memory_limit, 67108864, "a negative memory limit is refused")
	editor.get_paint_canvas().active_layer = 3
	expect_equal(editor.get_paint_canvas().active_layer, 0, "a missing layer cannot be chosen")
	Engine.print_error_messages = true
	editor.free()


func _test_canvas() -> void:
	var canvas: PaintCanvas = PaintCanvas.new()
	canvas.size = Vector2(160, 160)
	add_child(canvas)
	canvas.picture = PaintPicture.create(Vector2i(16, 16), BLUE)
	canvas.color = RED
	_steps.clear()
	canvas.step_finished.connect(func(step: PaintStep) -> void: _steps.append(step))
	await get_tree().process_frame
	await get_tree().process_frame
	expect_equal(canvas.get_picture_position(Vector2(85, 85)), Vector2i(8, 8), "get_picture_position")

	canvas.tool = PaintCanvas.TOOL_FILL
	_press(Vector2(85, 85), true)
	_press(Vector2(85, 85), false)
	if not expect_equal(_steps.size(), 1, "a fill is one step"):
		return
	expect_equal(canvas.picture.get_image().get_pixel(8, 8), RED, "the fill is in the picture")
	expect(not _steps[0].get_action_name().is_empty(), "a step has a name")
	expect(_steps[0].get_memory_usage() > 0, "a step knows its memory")
	_steps[0].revert()
	expect_equal(canvas.picture.get_image().get_pixel(8, 8), BLUE, "revert")
	_steps[0].apply()
	expect_equal(canvas.picture.get_image().get_pixel(8, 8), RED, "apply")

	canvas.tool = PaintCanvas.TOOL_BRUSH
	canvas.color = Color.GREEN
	_press(Vector2(85, 85), true)
	canvas.cancel_stroke()
	_press(Vector2(85, 85), false)
	expect_equal([_steps.size(), canvas.picture.get_image().get_pixel(8, 8)], [1, RED], "a cancelled stroke is gone")
	canvas.editable = false
	_press(Vector2(85, 85), true)
	_press(Vector2(85, 85), false)
	expect_equal([_steps.size(), canvas.picture.get_image().get_pixel(8, 8)], [1, RED], "nobody paints on a canvas that is not editable")
	canvas.zoom = 4.0
	expect_equal(canvas.zoom, 4.0, "zoom")
	canvas.show_whole_picture()
	expect(canvas.zoom > 4.0, "show_whole_picture")
	expect_equal(PaintCanvas.TOOL_MAX, 7, "number of tools")
	canvas.free()


func _test_editor() -> void:
	var editor: PaintEditor = PaintEditor.new()
	editor.size = Vector2(800, 400)
	add_child(editor)
	editor.picture = PaintPicture.create(Vector2i(16, 16), BLUE)
	_steps.clear()
	editor.step_finished.connect(func(step: PaintStep) -> void: _steps.append(step))
	var canvas: PaintCanvas = editor.get_paint_canvas()
	canvas.tool = PaintCanvas.TOOL_FILL
	canvas.color = RED
	await get_tree().process_frame
	await get_tree().process_frame
	_press(canvas.get_global_rect().get_center(), true)
	_press(canvas.get_global_rect().get_center(), false)
	expect_equal(_steps.size(), 1, "the editor passes the step on")
	expect(editor.get_undo_redo().has_undo(), "the step is in the history")
	editor.get_undo_redo().undo()
	expect_equal(editor.picture.get_image().get_pixel(8, 8), BLUE, "undo")
	editor.get_undo_redo().redo()
	expect_equal([editor.picture.get_image().get_pixel(8, 8), _steps.size()], [RED, 1], "redo is no new step")
	editor.history_enabled = false
	expect(not editor.get_undo_redo().has_undo(), "no history when it is switched off")
	editor.history_enabled = true
	editor.layers_visible = false
	expect(not editor.layers_visible, "layers_visible")
	editor.free()


## Every part works with a canvas alone.
func _test_parts() -> void:
	var canvas: PaintCanvas = PaintCanvas.new()
	var toolbar: PaintToolbar = PaintToolbar.new()
	var layers: PaintLayerPanel = PaintLayerPanel.new()
	add_child(canvas)
	add_child(toolbar)
	add_child(layers)
	var changes: Array[int] = [0]
	canvas.settings_changed.connect(func() -> void: changes[0] += 1)
	toolbar.canvas = canvas
	layers.canvas = canvas
	canvas.picture = PaintPicture.create(Vector2i(16, 16))
	canvas.tool = PaintCanvas.TOOL_RECTANGLE
	canvas.shapes_filled = true
	canvas.fill_tolerance = 0.5
	expect(changes[0] >= 4, "settings_changed")
	expect_equal([toolbar.canvas, layers.canvas], [canvas, canvas], "toolbar and layers know the canvas")
	expect_equal([toolbar.get_theme_constant("button_size"), layers.get_theme_constant("row_height")], [34, 40], "sizes of the theme")
	expect(layers.has_signal("step_finished"), "the list of layers reports steps")
	canvas.free()
	expect_equal([toolbar.canvas, layers.canvas], [null, null], "a freed canvas is null")
	toolbar.free()
	layers.free()


func _press(at: Vector2, pressed: bool) -> void:
	var event: InputEventMouseButton = InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = pressed
	event.position = at
	event.global_position = at
	get_viewport().push_input(event, true)
