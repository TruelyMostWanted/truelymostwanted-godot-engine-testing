extends FeatureTest
## HDR 2D: a picture of ScreenshotServer has the colors of the screen, in the window and in a SubViewport (#1550). Same tests as scripts/cs/HdrTest.cs.
## Needs a window, once per renderer:
## godot --path unit-test-projects/screenshots --audio-driver Dummy --rendering-method forward_plus|mobile|gl_compatibility res://scenes/hdr_gd.tscn

const FOLDER := "user://screenshots-hdr-test"
const SCREEN_COLOR := Color(0.5, 0.25, 0.75)
const TOLERANCE := 0.03

var _view: SubViewport
var _has_linear_colors: bool


func _run_tests() -> void:
	var renderer: String = RenderingServer.get_current_rendering_method()
	print("renderer: ", renderer)
	_has_linear_colors = renderer != "gl_compatibility" # There, the colors are those of the screen, also with HDR 2D.
	if not expect(DisplayServer.get_name() != "headless", "the test has a window"):
		return
	ProjectSettings.set_setting("display/screenshots/folder", FOLDER)
	add_child(_make_color_rect())
	_view = SubViewport.new()
	_view.size = Vector2i(64, 64)
	_view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	_view.add_child(_make_color_rect())
	add_child(_view)

	# Each viewport counts for itself, so the two never have the same setting.
	for is_window_hdr: bool in [false, true]:
		get_window().use_hdr_2d = is_window_hdr
		_view.use_hdr_2d = not is_window_hdr
		await _wait_for_picture()
		_test_picture(get_window(), is_window_hdr, "window")
		_test_picture(_view, not is_window_hdr, "SubViewport")

	# As a window with HDR output does it: the renderer uses HDR 2D, the property stays off.
	get_window().use_hdr_2d = false
	RenderingServer.viewport_set_use_hdr_2d(get_window().get_viewport_rid(), true)
	await _wait_for_picture()
	_test_picture(get_window(), true, "window as with HDR output")


func _test_picture(viewport: Viewport, is_hdr: bool, viewport_name: String) -> void:
	var label: String = "%s, HDR 2D %s" % [viewport_name, "on" if is_hdr else "off"]
	var raw: Image = viewport.get_texture().get_image()
	var image: Image = ScreenshotServer.capture_viewport(viewport)
	_expect_screen_color(image, label + ": capture_viewport")
	if is_hdr and _has_linear_colors:
		expect(_get_center(raw).r < 0.3, label + ": the picture of the viewport itself is dark")
	else:
		expect(image.get_data() == raw.get_data(), label + ": the picture of the viewport is not changed")
	for format: String in ["png", "jpg", "webp"]:
		ProjectSettings.set_setting("display/screenshots/format", format)
		var path: String = ScreenshotServer.take_screenshot(viewport)
		if expect(path.ends_with("." + format), "%s: take_screenshot saves .%s" % [label, format]):
			_expect_screen_color(Image.load_from_file(path), "%s: .%s" % [label, format])
			DirAccess.remove_absolute(path)


func _expect_screen_color(image: Image, message: String) -> void:
	var color: Color = _get_center(image)
	var difference: float = maxf(absf(color.r - SCREEN_COLOR.r), maxf(absf(color.g - SCREEN_COLOR.g), absf(color.b - SCREEN_COLOR.b)))
	expect(difference < TOLERANCE, "%s has the color of the screen (expected %s, got %s)" % [message, SCREEN_COLOR, color])


func _get_center(image: Image) -> Color:
	return image.get_pixelv(image.get_size() / 2)


func _make_color_rect() -> ColorRect:
	var rect := ColorRect.new()
	rect.color = SCREEN_COLOR
	rect.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	return rect


func _wait_for_picture() -> void:
	for i: int in 3:
		await RenderingServer.frame_post_draw
