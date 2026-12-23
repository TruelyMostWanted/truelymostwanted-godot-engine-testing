extends "res://scripts/gd/TestNative.gd"
## Test of Draw Batches: the batch calls of CanvasItem and RenderingServer. Same tests as scripts/cs/Test.cs, then StarMap in C++.
## A headless run draws nothing. It checks the wrong calls, then starts this scene in a window once per renderer for pictures and draw calls.
## Some checks print an ERROR by design. The last check fails if there was one that no check expects.

const SCENE := "res://scenes/test_gd.tscn"
const RENDERERS: Array[String] = ["gl_compatibility", "mobile", "forward_plus"]
const SIZE := Vector2i(200, 200)
const NO_BATCH_IN_NODE := "ERROR: There is no open batch. Call draw_batch_start() first."
const NO_BATCH_IN_SERVER := "ERROR: There is no open batch. Call canvas_item_batch_start() first."
const OUTSIDE_OF_DRAW := "ERROR: Drawing is only allowed inside this node's `_draw()`*"
const INVALID_POLYGON := "ERROR: Invalid polygon data, triangulation failed."
const NO_CANVAS_ITEM := "ERROR: Parameter \"canvas_item\" is null."
## The largest row of the engine in points (BATCH_MAX_POINTS), here in rectangles with 4 points each.
const RECTS_IN_LARGEST_ROW := 1048576 / 4
## The GPU may round a color that lies between two steps of 255 the other way. Nobody sees one step.
const ROUNDING_STEPS := 1


## Keeps the text of every error and warning.
class ErrorLog extends Logger:
	var _lines: Array[String] = []
	var _mutex: Mutex = Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		var kind: String = "WARNING: " if error_type == ERROR_TYPE_WARNING else "ERROR: "
		_mutex.lock()
		_lines.append(kind + (code if rationale.is_empty() else rationale))
		_mutex.unlock()

	## Removes the lines that match the pattern and returns them.
	func take(pattern: String) -> Array[String]:
		_mutex.lock()
		var taken: Array[String] = _lines.filter(func(line: String) -> bool: return line.match(pattern))
		_lines = _lines.filter(func(line: String) -> bool: return not line.match(pattern))
		_mutex.unlock()
		return taken


class Painter2D extends Node2D:
	var paint: Callable

	func _draw() -> void:
		paint.call(self)


class PainterControl extends Control:
	var paint: Callable

	func _draw() -> void:
		paint.call(self)


## What a node looks like and what it costs.
class Drawing:
	var image: Image
	var draw_calls: int


var _headless: bool = DisplayServer.get_name() == "headless"
var _log: ErrorLog = ErrorLog.new()
var _errors_on_purpose: int = 0
var _texture: ImageTexture
var _quad: QuadMesh
var _multimesh: MultiMesh


func _run_tests() -> void:
	print("  renderer: %s" % RenderingServer.get_current_rendering_method())
	OS.add_logger(_log)
	_create_resources()
	await _test_wrong_calls()
	if not _headless:
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
		await _test_draw_calls()
		await _test_same_picture()
		await _test_transform_around_the_batch()
		await _test_effects_of_the_node()
		await _test_particles()
		await _test_use()
		await _test_server()
		await _test_wrong_values()
		await _test_largest_row()
		await _test_star_map(_draw_node)
	expect_equal("\n".join(_log.take("*")), "", "no other error or warning")
	OS.remove_logger(_log)
	print("  errors on purpose: %d" % _errors_on_purpose)
	if _headless:
		_test_renderers()


func _create_resources() -> void:
	var image := Image.create_empty(32, 32, false, Image.FORMAT_RGBA8)
	image.fill(Color(1, 1, 1, 0.6))
	image.fill_rect(Rect2i(8, 8, 16, 16), Color.ORANGE)
	_texture = ImageTexture.create_from_image(image)
	_quad = QuadMesh.new()
	_quad.size = Vector2(40, 40)
	_multimesh = MultiMesh.new()
	_multimesh.mesh = _quad
	_multimesh.instance_count = 2
	_multimesh.set_instance_transform_2d(0, Transform2D(0, Vector2(140, 60)))
	_multimesh.set_instance_transform_2d(1, Transform2D(0.5, Vector2(160, 90)))


# ---- Tools

## Draws a node in a viewport of its own, then frees both. [param setup] changes the node after it was added.
func _draw_node(node: CanvasItem, setup: Callable = Callable(), size: Vector2i = SIZE) -> Drawing:
	var viewport := SubViewport.new()
	viewport.size = size
	viewport.transparent_bg = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(viewport)
	viewport.add_child(node)
	if setup.is_valid():
		setup.call(node)
	var drawing := Drawing.new()
	if _headless:
		await get_tree().process_frame
		await get_tree().process_frame
	else:
		# The render info is there after two frames.
		for _i: int in 3:
			await RenderingServer.frame_post_draw
		drawing.image = viewport.get_texture().get_image()
		drawing.draw_calls = RenderingServer.viewport_get_render_info(viewport.get_viewport_rid(), RenderingServer.VIEWPORT_RENDER_INFO_TYPE_CANVAS, RenderingServer.VIEWPORT_RENDER_INFO_DRAW_CALLS_IN_FRAME)
	viewport.free()
	return drawing


func _draw_shapes(paint: Callable, setup: Callable = Callable(), size: Vector2i = SIZE) -> Drawing:
	var painter := Painter2D.new()
	painter.paint = paint
	return await _draw_node(painter, setup, size)


func _paint_in_batch(item: CanvasItem, paint: Callable) -> void:
	item.draw_batch_start()
	paint.call(item)
	item.draw_batch_end()


## Draws the shapes without and with a batch: the picture is the same, and the batch needs exactly this number of draw calls.
func _expect_batch(paint: Callable, draw_calls: int, message: String, setup: Callable = Callable()) -> void:
	var plain: Drawing = await _draw_shapes(paint, setup)
	var batched: Drawing = await _draw_shapes(_paint_in_batch.bind(paint), setup)
	_expect_same(batched, plain, message)
	expect_equal(batched.draw_calls, draw_calls, "%s: draw calls" % message)


func _expect_same(actual: Drawing, expected: Drawing, message: String) -> void:
	if _headless:
		return
	expect(not expected.image.is_invisible(), "%s: something is drawn" % message)
	expect_equal(_describe_difference(actual.image, expected.image), "no difference", "%s: same picture" % message)


func _describe_difference(actual: Image, expected: Image) -> String:
	if actual.get_data() == expected.get_data():
		return "no difference"
	# HDR 2D pictures are linear.
	var is_linear: bool = expected.get_format() != Image.FORMAT_RGBA8
	var pixels: int = 0
	var largest: int = 0
	for y: int in expected.get_height():
		for x: int in expected.get_width():
			var a: Color = actual.get_pixel(x, y)
			var b: Color = expected.get_pixel(x, y)
			if a == b:
				continue
			if is_linear:
				a = a.linear_to_srgb()
				b = b.linear_to_srgb()
			var steps: int = roundi(maxf(maxf(absf(a.r - b.r), absf(a.g - b.g)), maxf(absf(a.b - b.b), absf(a.a - b.a))) * 255.0)
			if steps > ROUNDING_STEPS:
				pixels += 1
				largest = maxi(largest, steps)
	return "no difference" if pixels == 0 else "%d pixels differ, by up to %d of 255 steps" % [pixels, largest]


func _expect_errors(pattern: String, count: int, message: String) -> void:
	_errors_on_purpose += count
	expect_equal(_log.take(pattern).size(), count, message)


# ---- Shapes

func _paint_circles(item: CanvasItem) -> void:
	for i: int in 2000:
		item.draw_circle(Vector2(i % 50, i / 50) * Vector2(4, 5) + Vector2(2, 2), 1.8, Color.from_hsv(i / 2000.0, 1, 1))


## Every shape that joins, see-through and on top of each other.
func _paint_mixed(item: CanvasItem) -> void:
	var triangle: PackedVector2Array = [Vector2(20.3, 180.3), Vector2(100.3, 90.3), Vector2(180.3, 170.3)]
	var corners: PackedVector2Array = [Vector2(100.3, 20.3), Vector2(170.3, 60.3), Vector2(130.3, 140.3), Vector2(80.3, 100.3)]
	var path: PackedVector2Array = [Vector2(10.3, 100.3), Vector2(60.3, 150.3), Vector2(120.3, 80.3), Vector2(190.3, 130.3)]
	item.draw_rect(Rect2(10.3, 10.3, 90, 60), Color(1, 0, 0, 0.4))
	item.draw_circle(Vector2(90.3, 60.3), 40.0, Color(0, 1, 0, 0.4))
	item.draw_rect(Rect2(30.3, 30.3, 120, 90), Color(0, 0, 1, 0.4), false, 6.0)
	item.draw_circle(Vector2(110.3, 110.3), 45.0, Color(1, 1, 0, 0.4), false, 8.0)
	item.draw_arc(Vector2(60.3, 130.3), 40.0, 0.5, 4.0, 24, Color(1, 0, 1, 0.4), 10.0)
	item.draw_ellipse(Vector2(140.3, 50.3), 40.0, 20.0, Color(0, 1, 1, 0.4))
	item.draw_ellipse(Vector2(140.3, 50.3), 50.0, 30.0, Color(1, 1, 1, 0.4), false, 3.0)
	item.draw_ellipse_arc(Vector2(70.3, 60.3), 60.0, 30.0, 0.0, 3.0, 24, Color(1, 0.6, 0, 0.4), 5.0)
	item.draw_colored_polygon(triangle, Color(0.2, 0.8, 0.4, 0.4))
	item.draw_polygon(corners, [Color(1, 0, 0, 0.4), Color(0, 1, 0, 0.4), Color(0, 0, 1, 0.4), Color(1, 1, 0, 0.4)])
	item.draw_primitive(triangle, [Color(1, 0, 0, 0.4), Color(0, 1, 0, 0.4), Color(0, 0, 1, 0.4)], PackedVector2Array())
	item.draw_line(Vector2(5.3, 190.3), Vector2(195.3, 20.3), Color(1, 1, 1, 0.4), 5.0)
	item.draw_dashed_line(Vector2(5.3, 20.3), Vector2(195.3, 190.3), Color(1, 0.2, 0.6, 0.4), 4.0, 12.0)
	item.draw_polyline(path, Color(0.4, 0.4, 1, 0.4), 7.0)
	item.draw_multiline(path, Color(1, 1, 0.4, 0.4), 3.0)


func _paint_smooth_edges(item: CanvasItem) -> void:
	item.draw_rect(Rect2(10.3, 10.3, 90, 60), Color(1, 0, 0, 0.4), true, -1.0, true)
	item.draw_rect(Rect2(30.3, 30.3, 120, 90), Color(0, 0, 1, 0.4), false, 6.0, true)
	item.draw_circle(Vector2(90.3, 60.3), 40.0, Color(0, 1, 0, 0.4), true, -1.0, true)
	item.draw_circle(Vector2(110.3, 110.3), 45.0, Color(1, 1, 0, 0.4), false, 8.0, true)
	item.draw_arc(Vector2(60.3, 130.3), 40.0, 0.5, 4.0, 24, Color(1, 0, 1, 0.4), 10.0, true)
	item.draw_line(Vector2(5.3, 190.3), Vector2(195.3, 20.3), Color(1, 1, 1, 0.4), 5.0, true)
	item.draw_polyline([Vector2(10.3, 100.3), Vector2(60.3, 150.3), Vector2(120.3, 80.3)], Color(0.4, 0.4, 1, 0.4), 7.0, true)


func _paint_thin_lines(item: CanvasItem) -> void:
	item.draw_line(Vector2(5.3, 190.3), Vector2(195.3, 20.3), Color.RED)
	item.draw_rect(Rect2(30.3, 30.3, 120, 90), Color.GREEN, false)
	item.draw_circle(Vector2(110.3, 110.3), 45.0, Color.YELLOW, false)
	item.draw_arc(Vector2(60.3, 130.3), 40.0, 0.5, 4.0, 24, Color.MAGENTA)
	item.draw_polyline([Vector2(10.3, 100.3), Vector2(60.3, 150.3), Vector2(120.3, 80.3)], Color.CYAN)
	item.draw_multiline([Vector2(20.3, 10.3), Vector2(180.3, 15.3), Vector2(20.3, 180.3), Vector2(180.3, 185.3)], Color.WHITE)


func _paint_thin_lines_between(item: CanvasItem) -> void:
	item.draw_circle(Vector2(60.3, 60.3), 40.0, Color.RED)
	item.draw_line(Vector2(5.3, 190.3), Vector2(195.3, 20.3), Color.WHITE)
	item.draw_line(Vector2(5.3, 20.3), Vector2(195.3, 190.3), Color.WHITE)
	item.draw_circle(Vector2(120.3, 120.3), 40.0, Color.BLUE)


func _paint_style_boxes(item: CanvasItem) -> void:
	var flat := StyleBoxFlat.new()
	flat.bg_color = Color(0.2, 0.4, 0.8, 0.6)
	flat.border_color = Color(1, 0.8, 0.2, 0.6)
	flat.set_border_width_all(4)
	flat.set_corner_radius_all(12)
	flat.shadow_color = Color(0, 0, 0, 0.4)
	flat.shadow_size = 8
	var line := StyleBoxLine.new()
	line.color = Color(1, 0, 0, 0.6)
	line.thickness = 6
	item.draw_style_box(flat, Rect2(20, 20, 100, 60))
	item.draw_style_box(line, Rect2(30, 90, 140, 10))
	item.draw_style_box(flat, Rect2(60, 60, 120, 100))


## Text, a texture and meshes, each between two circles.
func _paint_others_between(item: CanvasItem) -> void:
	item.draw_circle(Vector2(40.3, 40.3), 30.0, Color.RED)
	item.draw_string(ThemeDB.fallback_font, Vector2(20, 50), "Star")
	item.draw_circle(Vector2(60.3, 60.3), 20.0, Color(0, 1, 0, 0.4))
	item.draw_texture(_texture, Vector2(60, 60))
	item.draw_circle(Vector2(90.3, 90.3), 20.0, Color(0, 0, 1, 0.4))
	item.draw_mesh(_quad, _texture, Transform2D(0.3, Vector2(100, 110)))
	item.draw_circle(Vector2(120.3, 120.3), 20.0, Color(1, 1, 0, 0.4))
	item.draw_multimesh(_multimesh, _texture)
	item.draw_circle(Vector2(150.3, 80.3), 20.0, Color(1, 0, 1, 0.4))


func _paint_moved(item: CanvasItem) -> void:
	for i: int in 12:
		item.draw_set_transform(Vector2(20 + i * 14, 60), i * 0.3, Vector2(1.0, 0.5))
		item.draw_circle(Vector2.ZERO, 16.0, Color.from_hsv(i / 12.0, 1, 1, 0.4))
		item.draw_rect(Rect2(-8, -8, 16, 16), Color.from_hsv(i / 12.0, 0.5, 1, 0.4), false, 3.0)
	item.draw_set_transform_matrix(Transform2D(Vector2(1, 0.4), Vector2(-0.3, 1.2), Vector2(100, 110)))
	item.draw_rect(Rect2(0, 0, 50, 40), Color(1, 1, 1, 0.4))
	item.draw_set_transform(Vector2.ZERO)
	item.draw_circle(Vector2(40.3, 150.3), 20.0, Color.GOLD)


## The first slice is hidden and moves its shape. This must not move the shapes after it.
func _paint_animation(item: CanvasItem) -> void:
	item.draw_circle(Vector2(40.3, 40.3), 20.0, Color.RED)
	item.draw_animation_slice(100000, 99999, 100000)
	item.draw_set_transform(Vector2(50, 0))
	item.draw_circle(Vector2(40.3, 80.3), 20.0, Color.GREEN)
	item.draw_animation_slice(100000, 0, 99999)
	item.draw_circle(Vector2(40.3, 120.3), 20.0, Color.BLUE)
	item.draw_end_animation()
	item.draw_circle(Vector2(40.3, 160.3), 20.0, Color.WHITE)


# ---- Tests

func _test_draw_calls() -> void:
	var plain: Drawing = await _draw_shapes(_paint_circles)
	expect_equal(plain.draw_calls, 2000, "REQ-15: 2000 circles without a batch cost as many draw calls as before")
	await _expect_batch(_paint_circles, 1, "REQ-1: 2000 circles")
	await _expect_batch(_paint_mixed, 1, "REQ-2, REQ-3: mixed see-through shapes")
	await _expect_batch(_paint_smooth_edges, 1, "REQ-5: smooth edges")
	await _expect_batch(_paint_thin_lines, 1, "REQ-6: thin lines")
	await _expect_batch(_paint_thin_lines_between, 3, "REQ-6: thin lines between circles")
	await _expect_batch(_paint_style_boxes, 1, "REQ-8: style boxes")


func _test_same_picture() -> void:
	# 5 rows of shapes, and text, texture, mesh and multimesh between them.
	await _expect_batch(_paint_others_between, 9, "REQ-7: text, texture and meshes between circles")
	await _expect_batch(_paint_moved, 1, "REQ-4: moved, turned and scaled shapes")
	await _expect_batch(_paint_animation, 3, "REQ-3: animation slices")


func _test_transform_around_the_batch() -> void:
	var paint: Callable = func(item: CanvasItem, use_batch: bool) -> void:
		item.draw_set_transform(Vector2(60, 40), 0.3)
		if use_batch:
			item.draw_batch_start()
		item.draw_circle(Vector2.ZERO, 30.0, Color.RED)
		item.draw_set_transform(Vector2(120, 100), 0.6)
		item.draw_circle(Vector2.ZERO, 30.0, Color.GREEN)
		if use_batch:
			item.draw_batch_end()
		item.draw_rect(Rect2(0, 0, 60, 30), Color.BLUE)
	var plain: Drawing = await _draw_shapes(paint.bind(false))
	var batched: Drawing = await _draw_shapes(paint.bind(true))
	_expect_same(batched, plain, "REQ-4: a transform from before the batch, and one that stays after it")

	# The first slice is hidden. The batch begins with the transform from before it.
	var paint_after_slice: Callable = func(item: CanvasItem, use_batch: bool) -> void:
		item.draw_set_transform(Vector2(60, 40))
		item.draw_animation_slice(100000, 99999, 100000)
		item.draw_set_transform(Vector2(120, 100))
		item.draw_circle(Vector2.ZERO, 30.0, Color.GREEN)
		item.draw_animation_slice(100000, 0, 99999)
		if use_batch:
			item.draw_batch_start()
		item.draw_circle(Vector2.ZERO, 30.0, Color.RED)
		if use_batch:
			item.draw_batch_end()
		item.draw_rect(Rect2(0, 0, 60, 30), Color.BLUE)
	plain = await _draw_shapes(paint_after_slice.bind(false))
	batched = await _draw_shapes(paint_after_slice.bind(true))
	_expect_same(batched, plain, "REQ-3: a batch after a hidden animation slice with its own transform")


func _test_effects_of_the_node() -> void:
	await _expect_batch(_paint_mixed, 1, "REQ-18: color of the node", _tint)
	await _expect_batch(_paint_mixed, 1, "REQ-3, REQ-18: color of the node with HDR 2D", func(painter: CanvasItem) -> void:
		_tint(painter)
		painter.get_viewport().use_hdr_2d = true)
	await _expect_batch(_paint_smooth_edges, 1, "REQ-3, REQ-18: smooth edges and color of the node with HDR 2D", func(painter: CanvasItem) -> void:
		_tint(painter)
		painter.get_viewport().use_hdr_2d = true)
	await _expect_batch(_paint_mixed, 1, "REQ-18: material", func(painter: CanvasItem) -> void:
		var shader := Shader.new()
		shader.code = "shader_type canvas_item; void fragment() { COLOR.rgb = mix(COLOR.brg, vec3(UV, 0.0), 0.3); }"
		var material := ShaderMaterial.new()
		material.shader = shader
		painter.material = material)
	await _expect_batch(_paint_mixed, 1, "REQ-18: light", func(painter: CanvasItem) -> void:
		var light := PointLight2D.new()
		light.texture = _texture
		light.texture_scale = 4.0
		light.position = Vector2(90, 90)
		light.color = Color.ORANGE
		painter.add_sibling(light))
	await _expect_batch(_paint_mixed, 1, "REQ-18: clipping", func(painter: CanvasItem) -> void:
		RenderingServer.canvas_item_set_custom_rect(painter.get_canvas_item(), true, Rect2(40, 40, 100, 80))
		RenderingServer.canvas_item_set_clip(painter.get_canvas_item(), true))


func _tint(painter: CanvasItem) -> void:
	painter.modulate = Color(0.6, 0.8, 1, 0.8)
	painter.self_modulate = Color(1, 0.7, 0.9)


## One particle that stands still, between two circles.
func _test_particles() -> void:
	var material := ParticleProcessMaterial.new()
	material.gravity = Vector3.ZERO
	var particles: RID = RenderingServer.particles_create()
	RenderingServer.particles_set_mode(particles, RenderingServer.PARTICLES_MODE_2D)
	RenderingServer.particles_set_draw_passes(particles, 1)
	RenderingServer.particles_set_draw_pass_mesh(particles, 0, _quad.get_rid())
	RenderingServer.particles_set_process_material(particles, material.get_rid())
	RenderingServer.particles_set_amount(particles, 1)
	RenderingServer.particles_set_lifetime(particles, 1000)
	RenderingServer.particles_set_explosiveness_ratio(particles, 1)
	RenderingServer.particles_set_emitting(particles, true)
	var paint: Callable = func(item: CanvasItem) -> void:
		item.draw_circle(Vector2(80.3, 80.3), 30.0, Color.RED)
		item.draw_set_transform(Vector2(100, 100))
		RenderingServer.canvas_item_add_particles(item.get_canvas_item(), particles, _texture.get_rid())
		item.draw_set_transform(Vector2.ZERO)
		item.draw_circle(Vector2(120.3, 120.3), 20.0, Color.BLUE)
	# The first drawing starts the particle, some frames later it is there.
	var is_visible: bool = false
	for _i: int in 20:
		var drawing: Drawing = await _draw_shapes(paint)
		is_visible = drawing.image.get_pixel(100, 100).to_rgba32() == Color.ORANGE.to_rgba32()
		if is_visible:
			break
	expect(is_visible, "REQ-7: the particle is visible")
	await _expect_batch(paint, 3, "REQ-7: particles between circles")
	RenderingServer.free_rid(particles)


func _test_use() -> void:
	var plain: Drawing = await _draw_shapes(_paint_mixed)
	var in_batch: Callable = _paint_in_batch.bind(_paint_mixed)

	var control := PainterControl.new()
	control.paint = in_batch
	var in_control: Drawing = await _draw_node(control)
	_expect_same(in_control, plain, "REQ-14: Control")
	expect_equal(in_control.draw_calls, 1, "REQ-14: Control: draw calls")

	var forgotten: Drawing = await _draw_shapes(func(item: CanvasItem) -> void:
		item.draw_batch_start()
		item.draw_batch_start()
		_paint_mixed(item))
	_expect_same(forgotten, plain, "REQ-9: forgotten ends")
	expect_equal(forgotten.draw_calls, 1, "REQ-9: forgotten ends: draw calls")

	await _expect_batch(_paint_in_batch.bind(_paint_moved), 1, "REQ-10: a batch inside a batch")
	await _expect_batch(func(item: CanvasItem) -> void: item.draw_circle(Vector2(90, 90), 40.0, Color.GOLD), 1, "REQ-23: one shape")

	var empty: Drawing = await _draw_shapes(_paint_in_batch.bind(func(_item: CanvasItem) -> void: pass))
	expect(empty.image.is_invisible(), "REQ-12, REQ-23: an empty batch draws nothing")
	expect_equal(empty.draw_calls, 0, "REQ-12, REQ-23: an empty batch: draw calls")


## Also runs headless, then only the errors are checked.
func _test_wrong_calls() -> void:
	var plain: Drawing = await _draw_shapes(_paint_mixed)
	var too_many: Drawing = await _draw_shapes(func(item: CanvasItem) -> void:
		_paint_in_batch(item, _paint_mixed)
		item.draw_batch_end())
	_expect_errors(NO_BATCH_IN_NODE, 1, "REQ-11: an end without a batch prints an error")
	_expect_same(too_many, plain, "REQ-11: an end without a batch")

	var outside: Drawing = await _draw_shapes(_paint_mixed, func(painter: CanvasItem) -> void:
		painter.draw_batch_start()
		painter.draw_batch_end())
	_expect_errors(OUTSIDE_OF_DRAW, 2, "REQ-11: calls outside of _draw() print the error of every draw call")
	_expect_same(outside, plain, "REQ-11: calls outside of _draw()")

	var item: RID = RenderingServer.canvas_item_create()
	RenderingServer.canvas_item_batch_end(item)
	_expect_errors(NO_BATCH_IN_SERVER, 1, "REQ-11, REQ-19: the server prints an error for an end without a batch")
	RenderingServer.canvas_item_batch_start(RID())
	RenderingServer.canvas_item_batch_end(RID())
	_expect_errors(NO_CANVAS_ITEM, 2, "REQ-19: the server prints an error without a canvas item")
	RenderingServer.canvas_item_batch_start(item)
	RenderingServer.canvas_item_clear(item)
	RenderingServer.canvas_item_batch_end(item)
	_expect_errors(NO_BATCH_IN_SERVER, 1, "REQ-19: canvas_item_clear() throws the open batch away")
	RenderingServer.canvas_item_batch_start(item)
	RenderingServer.free_rid(item)

	await _draw_shapes(func(painter: CanvasItem) -> void:
		painter.draw_batch_start()
		RenderingServer.canvas_item_clear(painter.get_canvas_item())
		painter.draw_circle(Vector2(60, 60), 30.0, Color.RED))
	_expect_errors("*", 0, "REQ-9: a forgotten end after canvas_item_clear() prints nothing")

	var wrong_polygon: Callable = func(painter: CanvasItem) -> void:
		painter.draw_colored_polygon([Vector2(0, 0), Vector2(80, 0), Vector2(0, 80), Vector2(NAN, 0)], Color.WHITE)
	await _draw_shapes(wrong_polygon)
	_expect_errors(INVALID_POLYGON, 1, "REQ-13: a polygon with NAN prints an error without a batch")
	await _draw_shapes(_paint_in_batch.bind(wrong_polygon))
	_expect_errors(INVALID_POLYGON, 1, "REQ-13: a polygon with NAN prints the same error in a batch")


## The shapes lie in canvas items of the server, the node only holds them.
func _test_server() -> void:
	var items: Array[RID] = [RenderingServer.canvas_item_create(), RenderingServer.canvas_item_create()]
	var setup: Callable = func(node: Node2D) -> void:
		for item: RID in items:
			RenderingServer.canvas_item_set_parent(item, node.get_canvas_item())
	var paint: Callable = func() -> void:
		for i: int in 100:
			RenderingServer.canvas_item_add_circle(items[0], Vector2(i % 10, i / 10) * 20.0, 12.0, Color(1, 0, 0, 0.4))
			RenderingServer.canvas_item_add_rect(items[1], Rect2(Vector2(i % 10, i / 10) * 20.0, Vector2(9, 9)), Color(0, 1, 0, 0.4))

	paint.call()
	var plain: Drawing = await _draw_node(Node2D.new(), setup)
	for item: RID in items:
		RenderingServer.canvas_item_clear(item)
		RenderingServer.canvas_item_batch_start(item)
	paint.call()
	var open: Drawing = await _draw_node(Node2D.new(), setup)
	expect(open.image.is_invisible(), "REQ-19: the shapes of an open batch are not visible yet")
	for item: RID in items:
		RenderingServer.canvas_item_batch_end(item)
	var batched: Drawing = await _draw_node(Node2D.new(), setup)
	_expect_same(batched, plain, "REQ-19: two canvas items of the server")
	expect_equal(batched.draw_calls, 2, "REQ-19: each canvas item has its own batch: draw calls")
	for item: RID in items:
		RenderingServer.free_rid(item)


func _test_wrong_values() -> void:
	await _expect_batch(func(item: CanvasItem) -> void:
		item.draw_rect(Rect2(50, 50, 0, 0), Color.RED)
		item.draw_rect(Rect2(90, 90, -40, 30), Color.GREEN)
		item.draw_circle(Vector2(50, 50), 0.0, Color.BLUE)
		item.draw_circle(Vector2(140, 140), -30.0, Color.YELLOW), 1, "REQ-23: size 0 and negative sizes")

	var paint: Callable = func(item: CanvasItem, wrong_values: Array) -> void:
		item.draw_circle(Vector2(60, 60), 30.0, Color.RED)
		for value: float in wrong_values:
			item.draw_circle(Vector2(value, 60), 30.0, Color.WHITE)
			item.draw_circle(Vector2(60, 60), value, Color.WHITE)
			item.draw_rect(Rect2(0, 0, value, 50), Color.WHITE)
			item.draw_line(Vector2(0, value), Vector2(200, 200), Color.WHITE, 4.0)
		item.draw_circle(Vector2(120, 120), 30.0, Color.BLUE)
	var wrong: Callable = paint.bind([NAN, INF, -INF])
	# Without a batch the GPU decides what a NAN looks like. So the expected picture has no such shape.
	var plain: Drawing = await _draw_shapes(paint.bind([]))
	await _draw_shapes(wrong)
	var messages: Array[String] = _log.take("*")
	var batched: Drawing = await _draw_shapes(_paint_in_batch.bind(wrong))
	expect(_log.take("*") == messages, "REQ-23: NAN and infinite shapes: the same messages as without a batch")
	_expect_same(batched, plain, "REQ-23: NAN and infinite shapes are left out")
	expect_equal(batched.draw_calls, 1, "REQ-23: NAN and infinite shapes: draw calls")


func _test_largest_row() -> void:
	var paint: Callable = func(item: CanvasItem, count: int) -> void:
		for i: int in count:
			item.draw_rect(Rect2(i % 512, i / 512, 1, 1), Color.RED if i % 3 == 0 else Color.BLUE)
	var size := Vector2i(512, 513)
	for difference: int in [-1, 0, 1]:
		var count: int = RECTS_IN_LARGEST_ROW + difference
		var plain: Drawing = await _draw_shapes(paint.bind(count), Callable(), size)
		var batched: Drawing = await _draw_shapes(_paint_in_batch.bind(paint.bind(count)), Callable(), size)
		_expect_same(batched, plain, "REQ-23, REQ-24: %d rectangles" % count)
		expect_equal(batched.draw_calls, 2 if difference > 0 else 1, "REQ-23, REQ-24: %d rectangles: draw calls" % count)


func _test_renderers() -> void:
	var no_display: bool = OS.get_name() == "Linux" and not OS.has_environment("DISPLAY") and not OS.has_environment("WAYLAND_DISPLAY")
	if no_display or not OS.has_feature("pc"):
		print("  SKIP  pictures and draw calls in the three renderers (needs a desktop with a display)")
		return
	for renderer: String in RENDERERS:
		var args: PackedStringArray = ["--rendering-method", renderer, "--audio-driver", "Dummy", "--path", ProjectSettings.globalize_path("res://"), SCENE]
		var output: Array = []
		var code: int = OS.execute(OS.get_executable_path(), args, output, true)
		var text: String = output[0]
		print(text)
		expect_equal(code, 0, "all checks pass in a window with %s" % renderer)
		expect(text.contains("renderer: " + renderer), "the window uses %s" % renderer)
		# An error before this line comes from the start of the engine, not from this test.
		var errors: int = text.get_slice("renderer: ", 1).count("ERROR:")
		expect(text.contains("errors on purpose: %d" % errors), "%s: no other error in the console" % renderer)
