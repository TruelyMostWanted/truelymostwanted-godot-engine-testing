extends FeatureTest
## Test of Screenshot Overlays, one function per requirement of the engine issue #1424 that a project can prove. Same tests as scripts/cs/Test.cs.
## Headless there is nothing to capture: the checks that need a window print "skipped, no window". The console shows the errors of the wrong input.

const FOLDER := "user://screenshot-overlays-test"
const SETTINGS := "display/screenshots/overlay/"
const DEFAULT_TEXT := "{project} {version}\n{engine}\n{cpu}\n{gpu}\n{ram}\n{year}-{month}-{day} {hour}:{minute}:{second}"
const PICTURE_SIZE := Vector2i(1280, 720)
const PICTURE_COLOR := Color(0.5, 0.6, 0.7)
const MARGIN := 8
const FONT_SIZE := 16
const OverlayBox := preload("res://resources/overlay_box.tscn")
const OverlayWrongRoot := preload("res://resources/overlay_wrong_root.tscn")
const ValueLabel := preload("res://scripts/gd/value_label.gd")

var _has_window: bool = DisplayServer.get_name() != "headless"
var _messages := MessageCounter.new()
var _saved: Array[String] = []
var _player_position := Vector2(3, 4)
var _first_scene_time: float = 0.0


class MessageCounter extends Logger:
	var count: int = 0
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, _code: String, _rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		count += 1
		_mutex.unlock()


func _run_tests() -> void:
	OS.add_logger(_messages)
	ProjectSettings.set_setting("display/screenshots/folder", FOLDER)
	ScreenshotServer.screenshot_saved.connect(_on_screenshot_saved)
	_test_switch_and_settings()
	if _has_window:
		_measure_first_scene()
	_test_default_lines()
	_test_placeholders()
	_test_game_lines()
	_test_method_lines()
	_test_gone_object()
	_test_corners_and_scale()
	_test_one_line()
	_test_own_picture()
	_test_text_for_script()
	_test_wrong_input()
	_test_wrong_scene()
	if _has_window:
		await _test_saved_pictures()
		await _test_viewport_and_screen()
		await _test_tiny_picture()
		_test_scene_covers_picture()
		_test_scene_values()
		await _test_scene_in_saved_picture()
		_test_delivered_box()
	else:
		for requirement: String in ["REQ-1, 8, 17: saved pictures", "REQ-19: formats, viewports, screens", "REQ-20: tiny picture", "REQ-25, 29: scene", "REQ-26: values in a scene", "REQ-27: saved scene", "REQ-30: delivered box"]:
			print("  skipped, no window: ", requirement)
	_measure()
	_reset()
	ScreenshotServer.screenshot_saved.disconnect(_on_screenshot_saved)
	for path: String in _saved:
		DirAccess.remove_absolute(path)
	DirAccess.remove_absolute(FOLDER)
	OS.remove_logger(_messages)


# ---- helpers

func _reset() -> void:
	ScreenshotOverlayServer.enabled = false
	ScreenshotOverlayServer.scene = null
	ScreenshotOverlayServer.text = DEFAULT_TEXT
	ScreenshotOverlayServer.layout = ScreenshotOverlayServer.LAYOUT_BOX
	ScreenshotOverlayServer.corner = CORNER_BOTTOM_LEFT
	ScreenshotOverlayServer.text_scale = 1.0
	ScreenshotOverlayServer.line_remove_all()


func _make_picture(size: Vector2i = PICTURE_SIZE) -> Image:
	var image := Image.create_empty(size.x, size.y, false, Image.FORMAT_RGBA8)
	image.fill(PICTURE_COLOR)
	return image


func _draw(size: Vector2i = PICTURE_SIZE) -> Image:
	var image: Image = _make_picture(size)
	expect_equal(ScreenshotOverlayServer.draw_overlay(image), OK, "draw_overlay on %s returns OK" % size)
	return image


func _pack(node: Node) -> PackedScene:
	var scene := PackedScene.new()
	scene.pack(node)
	node.free()
	return scene


func _pack_label(text: String) -> PackedScene:
	var label := Label.new()
	label.text = text
	return _pack(label)


## The part of the picture that is not the same any more.
func _get_changed_rect(before: Image, after: Image) -> Rect2i:
	var pixels_before: PackedInt32Array = _get_pixels(before)
	var pixels_after: PackedInt32Array = _get_pixels(after)
	var width: int = before.get_width()
	var rect := Rect2i()
	for y in before.get_height():
		var row_before: PackedInt32Array = pixels_before.slice(y * width, (y + 1) * width)
		var row_after: PackedInt32Array = pixels_after.slice(y * width, (y + 1) * width)
		if row_before == row_after:
			continue
		var first: int = 0
		while row_before[first] == row_after[first]:
			first += 1
		var last: int = width - 1
		while row_before[last] == row_after[last]:
			last -= 1
		var changed := Rect2i(first, y, last - first + 1, 1)
		rect = rect.merge(changed) if rect.has_area() else changed
	return rect


func _get_pixels(image: Image) -> PackedInt32Array:
	var copy := Image.new()
	copy.copy_from(image)
	copy.convert(Image.FORMAT_RGBA8)
	return copy.get_data().to_int32_array()


## The box at the bottom left: its padding is dark on every background, white letters are beside it. Works for JPG, too.
func _has_box(image: Image) -> bool:
	var unit: int = maxi(FONT_SIZE * mini(image.get_width(), image.get_height()) / 720, 8)
	var padding: Color = image.get_pixel(unit * 3 / 4, image.get_height() - 1 - unit * 3 / 4)
	var white_pixels: int = 0
	for y in range(image.get_height() - unit * 4, image.get_height() - unit):
		for x in range(unit, unit * 12):
			var color: Color = image.get_pixel(x, y)
			white_pixels += int(minf(color.r, minf(color.g, color.b)) > 0.75)
	return maxf(padding.r, maxf(padding.g, padding.b)) < 0.3 and white_pixels > 10


func _get_player_position() -> Vector2:
	return _player_position


func _on_screenshot_saved(path: String, _image: Image) -> void:
	if not _saved.has(path):
		_saved.append(path)


# ---- the lines, with and without a window

func _test_switch_and_settings() -> void:
	expect(Engine.has_singleton("ScreenshotOverlayServer"), "REQ-1: ScreenshotOverlayServer is a singleton")
	expect_equal(ScreenshotOverlayServer.enabled, false, "REQ-1: off at first")
	expect_equal(ProjectSettings.get_setting(SETTINGS + "enabled"), false, "REQ-1: the setting is off at first")
	expect_equal(ProjectSettings.get_setting(SETTINGS + "text"), DEFAULT_TEXT, "REQ-2: the setting has the six lines")
	expect_equal(ProjectSettings.get_setting(SETTINGS + "layout"), ScreenshotOverlayServer.LAYOUT_BOX, "REQ-24: the setting is the box")
	expect_equal(ProjectSettings.get_setting(SETTINGS + "corner"), CORNER_BOTTOM_LEFT, "REQ-11: the setting is bottom left")
	expect_equal(ProjectSettings.get_setting(SETTINGS + "text_scale"), 1.0, "REQ-11: the setting is the normal size")
	expect_equal(ProjectSettings.get_setting(SETTINGS + "scene"), "", "REQ-25: the setting has no scene")
	expect_equal(ScreenshotOverlayServer.text, DEFAULT_TEXT, "REQ-2: the server starts with the text of the setting")
	expect_equal(ScreenshotOverlayServer.layout, ScreenshotOverlayServer.LAYOUT_BOX, "REQ-24: the server starts with the box")
	expect_equal(ScreenshotOverlayServer.corner, CORNER_BOTTOM_LEFT, "REQ-11: the server starts bottom left")
	expect_equal(ScreenshotOverlayServer.text_scale, 1.0, "REQ-11: the server starts with the normal size")
	expect(ScreenshotOverlayServer.scene == null, "REQ-25: the server starts without a scene")


func _test_default_lines() -> void:
	_reset()
	var lines: PackedStringArray = ScreenshotOverlayServer.make_overlay_text().split("\n")
	var expected := PackedStringArray(["screenshot-overlays 1.4.2", ScreenshotOverlayServer.get_value("engine")])
	for value: String in ["cpu", "gpu", "ram"]:
		if ScreenshotOverlayServer.get_value(value) != "":
			expected.append(ScreenshotOverlayServer.get_value(value))
	expect_equal(lines.slice(0, -1), expected, "REQ-2: title, engine, processor, graphics card, memory in this order")
	expect(expected[1].begins_with("Truely "), "REQ-2: the engine starts with Truely")
	var date := RegEx.create_from_string("^\\d{4}-\\d\\d-\\d\\d \\d\\d:\\d\\d:\\d\\d$")
	expect(date.search(lines[-1]) != null, "REQ-2: date and time are last (got %s)" % lines[-1])
	if _has_window:
		expect(ScreenshotOverlayServer.get_value("gpu") != "", "REQ-2: with a window the graphics card is known")


func _test_placeholders() -> void:
	_reset()
	ScreenshotOverlayServer.text = "{project};{version};{year};{month};{day};{hour};{minute};{second};{millisecond};{unix};{fps};{physics_frame};{unknown}"
	var values: PackedStringArray = ScreenshotOverlayServer.make_overlay_text().split(";")
	expect_equal(values.size(), 13, "REQ-3: all placeholders in one line")
	expect_equal(values[0], "screenshot-overlays", "REQ-3: {project}")
	expect_equal(values[1], "1.4.2", "REQ-3: {version}")
	expect_equal(values[2].length(), 4, "REQ-3: {year} has four digits")
	for i in range(3, 8):
		expect(values[i].length() == 2 and values[i].is_valid_int(), "REQ-3: month to second have two digits (got %s)" % values[i])
	expect_equal(values[8].length(), 3, "REQ-3: {millisecond} has three digits")
	expect(absi(values[9].to_int() - int(Time.get_unix_time_from_system())) <= 1, "REQ-3: {unix} is now")
	expect(values[10].is_valid_int(), "REQ-3: {fps} is a number")
	expect(values[11].is_valid_int(), "REQ-3: {physics_frame} is a number")
	expect_equal(values[12], "{unknown}", "REQ-3: an unknown placeholder stays as typed")
	ScreenshotOverlayServer.text = "{os}, {renderer}"
	expect(ScreenshotOverlayServer.make_overlay_text().begins_with(ScreenshotOverlayServer.get_value("os")), "REQ-3: {os} is the system")


func _test_game_lines() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm"
	ScreenshotOverlayServer.line_set("Level", "Forest")
	ScreenshotOverlayServer.line_set("Seed", 48151623)
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm\nLevel: Forest\nSeed: 48151623", "REQ-5: added lines are below the others")
	ScreenshotOverlayServer.line_set("Level", "Cave")
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm\nLevel: Cave\nSeed: 48151623", "REQ-5: a changed line keeps its place")
	ScreenshotOverlayServer.line_set("Level", "")
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm\nSeed: 48151623", "REQ-5: an empty line is left out")
	ScreenshotOverlayServer.line_remove("Seed")
	ScreenshotOverlayServer.line_remove("Nothing")
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm", "REQ-5: a removed line is gone")
	ScreenshotOverlayServer.line_set("Seed", 1)
	ScreenshotOverlayServer.line_remove_all()
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm", "REQ-5: line_remove_all keeps the lines of the text")


func _test_method_lines() -> void:
	_reset()
	ScreenshotOverlayServer.text = ""
	ScreenshotOverlayServer.line_set("Position", _get_player_position)
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Position: (3.0, 4.0)", "REQ-6: the line asks the method")
	_player_position = Vector2(5, 6)
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Position: (5.0, 6.0)", "REQ-6: it asks again for each text")
	expect_equal(ScreenshotOverlayServer.get_value("Position"), "(5.0, 6.0)", "REQ-6: get_value asks the method")
	ScreenshotOverlayServer.line_set("Position", func() -> String: return "")
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "", "REQ-6: an empty answer leaves the line out")


func _test_gone_object() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm"
	var level := Node.new()
	ScreenshotOverlayServer.line_set("In the tree", level.is_inside_tree)
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm\nIn the tree: false", "REQ-7: the line of the level is there")
	level.free()
	var before: int = _messages.count
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), "Farm", "REQ-7: the level is gone, its line too")
	expect_equal(_messages.count, before, "REQ-7: without an error")


# ---- box and line on a picture that the game already has

func _test_corners_and_scale() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm\nForest"
	var clean: Image = _make_picture()
	for corner: Corner in [CORNER_TOP_LEFT, CORNER_TOP_RIGHT, CORNER_BOTTOM_RIGHT, CORNER_BOTTOM_LEFT]:
		ScreenshotOverlayServer.corner = corner
		var rect: Rect2i = _get_changed_rect(clean, _draw())
		var is_left: bool = corner == CORNER_TOP_LEFT or corner == CORNER_BOTTOM_LEFT
		var is_top: bool = corner == CORNER_TOP_LEFT or corner == CORNER_TOP_RIGHT
		expect_equal(rect.position.x if is_left else PICTURE_SIZE.x - rect.end.x, MARGIN, "REQ-11: corner %d, distance to the side" % corner)
		expect_equal(rect.position.y if is_top else PICTURE_SIZE.y - rect.end.y, MARGIN, "REQ-11: corner %d, distance to top or bottom" % corner)
		expect(rect.size.x < PICTURE_SIZE.x / 2 and rect.size.y < PICTURE_SIZE.y / 2, "REQ-11: corner %d, the rest stays the same" % corner)
	_reset()
	ScreenshotOverlayServer.text = "Farm\nForest"
	var normal: Rect2i = _get_changed_rect(clean, _draw())
	ScreenshotOverlayServer.text_scale = 2.0
	var large: Rect2i = _get_changed_rect(clean, _draw())
	expect(large.size.x > normal.size.x and large.size.y > normal.size.y, "REQ-11: text_scale 2 makes the box larger (%s, %s)" % [normal.size, large.size])


func _test_one_line() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm\nForest\nCave"
	var clean: Image = _make_picture()
	var box: Rect2i = _get_changed_rect(clean, _draw())
	ScreenshotOverlayServer.layout = ScreenshotOverlayServer.LAYOUT_LINE
	var line: Rect2i = _get_changed_rect(clean, _draw())
	expect(line.size.x > box.size.x and line.size.y < box.size.y, "REQ-24: one line is wider and lower than the box (%s, %s)" % [box.size, line.size])
	ScreenshotOverlayServer.text = "%s\n%s\n%s" % ["Farm ".repeat(15), "Forest ".repeat(15), "Cave ".repeat(15)]
	var rows: Rect2i = _get_changed_rect(clean, _draw())
	expect(rows.size.y > line.size.y, "REQ-24: a line that is too long goes on in the next row (%s, %s)" % [line.size, rows.size])
	expect(rows.size.x <= PICTURE_SIZE.x - 2 * MARGIN, "REQ-24: the rows stay in the picture")
	expect_equal(ScreenshotOverlayServer.LAYOUT_MAX, 2, "REQ-24: two layouts")


func _test_own_picture() -> void:
	_reset()
	ScreenshotOverlayServer.line_set("Level", "Forest")
	var image: Image = _make_picture()
	image.convert(Image.FORMAT_RGB8)
	expect_equal(ScreenshotOverlayServer.draw_overlay(image), OK, "REQ-14, 21: draw_overlay works on a picture of the game, the switch is off")
	expect(_has_box(image), "REQ-14, 21: the picture has the box")
	expect_equal(image.get_size(), PICTURE_SIZE, "REQ-14: the size stays")
	expect_equal(image.get_format(), Image.FORMAT_RGB8, "REQ-14: the format stays")
	ScreenshotOverlayServer.enabled = true
	var clean: Image = _make_picture()
	var path: String = ScreenshotServer.save_screenshot(clean, FOLDER.path_join("clean.png"))
	expect_equal(_get_changed_rect(clean, Image.load_from_file(path)), Rect2i(), "REQ-14: save_screenshot adds no lines, the switch is on")


func _test_text_for_script() -> void:
	_reset()
	ScreenshotOverlayServer.text = "{project} {version}"
	ScreenshotOverlayServer.line_set("Level", "Forest")
	var text: String = ScreenshotOverlayServer.make_overlay_text()
	expect_equal(text, "screenshot-overlays 1.4.2\nLevel: Forest", "REQ-16: the lines as text, the switch is off")
	ScreenshotOverlayServer.enabled = true
	expect_equal(ScreenshotOverlayServer.enabled, true, "REQ-17: a script switches the lines on")
	expect_equal(ScreenshotOverlayServer.make_overlay_text(), text, "REQ-16: the same text, the switch is on")
	expect_equal(ScreenshotOverlayServer.get_value("Level"), "Forest", "REQ-16: get_value of a line of the game")
	expect_equal(ScreenshotOverlayServer.get_value("project"), "screenshot-overlays", "REQ-16: get_value of a placeholder")
	expect_equal(ScreenshotOverlayServer.get_value("Nothing"), "", "REQ-16: get_value of an unknown name is empty")


func _test_wrong_input() -> void:
	_reset()
	print("  expected errors: seven, one for each wrong input")
	var before: int = _messages.count
	ScreenshotOverlayServer.line_set("", "Forest")
	ScreenshotOverlayServer.set_layout(7 as ScreenshotOverlayServer.Layout)
	ScreenshotOverlayServer.set_corner(7 as Corner)
	ScreenshotOverlayServer.text_scale = NAN
	expect_equal(ScreenshotOverlayServer.make_overlay_text().contains("Forest"), false, "REQ-20: a line without a name is not added")
	expect_equal(ScreenshotOverlayServer.layout, ScreenshotOverlayServer.LAYOUT_BOX, "REQ-20: an unknown layout changes nothing")
	expect_equal(ScreenshotOverlayServer.corner, CORNER_BOTTOM_LEFT, "REQ-20: an unknown corner changes nothing")
	expect_equal(ScreenshotOverlayServer.text_scale, 1.0, "REQ-20: a wrong size changes nothing")
	expect_equal(ScreenshotOverlayServer.draw_overlay(null), ERR_INVALID_PARAMETER, "REQ-20: no picture")
	var bytes := PackedByteArray()
	bytes.resize(8192)
	var compressed := Image.create_from_data(128, 128, false, Image.FORMAT_DXT1, bytes)
	expect_equal(ScreenshotOverlayServer.draw_overlay(compressed), ERR_UNAVAILABLE, "REQ-20: a compressed picture")
	var tiny: Image = _make_picture(Vector2i(95, 200))
	expect_equal(ScreenshotOverlayServer.draw_overlay(tiny), ERR_UNAVAILABLE, "REQ-20: a side below 96 pixels")
	expect_equal(_get_changed_rect(_make_picture(Vector2i(95, 200)), tiny), Rect2i(), "REQ-20: the tiny picture stays as it was")
	expect_equal(_messages.count, before + 7, "REQ-20: one message for each wrong input")


func _test_wrong_scene() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm\nForest"
	var box: Image = _draw()
	print("  expected: an error for the wrong root, a warning if there is no window")
	var before: int = _messages.count
	ScreenshotOverlayServer.scene = OverlayWrongRoot
	expect_equal(_get_changed_rect(box, _draw()), Rect2i(), "REQ-28: a wrong root gives the box")
	expect_equal(_get_changed_rect(box, _draw()), Rect2i(), "REQ-28: a wrong root gives the box again")
	expect_equal(_messages.count, before + 1, "REQ-28: one message for two pictures")
	if not _has_window:
		ScreenshotOverlayServer.scene = OverlayBox
		expect_equal(_get_changed_rect(box, _draw()), Rect2i(), "REQ-28: without a window there is the box")
		expect_equal(_get_changed_rect(box, _draw()), Rect2i(), "REQ-28: without a window there is the box again")
		expect_equal(_messages.count, before + 2, "REQ-28: one message without a window")


# ---- with a window

func _test_saved_pictures() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm\nForest"
	await RenderingServer.frame_post_draw
	var clean: Image = ScreenshotServer.capture_viewport()
	var path: String = ScreenshotServer.take_screenshot()
	expect_equal(_get_changed_rect(clean, Image.load_from_file(path)), Rect2i(), "REQ-1: the switch is off, the file is as before")
	ScreenshotOverlayServer.enabled = true
	path = ScreenshotServer.take_screenshot()
	var after: Image = ScreenshotServer.capture_viewport()
	expect_equal(_get_changed_rect(clean, after), Rect2i(), "REQ-8, 14: capture_viewport right after it is clean")
	var picture := Image.load_from_file(path)
	var rect: Rect2i = _get_changed_rect(clean, picture)
	expect(_has_box(picture), "REQ-1, 17: the switch is on, the file has the box")
	expect(rect.has_area() and rect.end.x < clean.get_width() / 2 and rect.position.y > clean.get_height() / 2, "REQ-1: only the corner is changed (%s)" % rect)
	await RenderingServer.frame_post_draw
	expect_equal(_get_changed_rect(clean, ScreenshotServer.capture_viewport()), Rect2i(), "REQ-8: the next frame is clean")
	ScreenshotOverlayServer.enabled = false
	path = ScreenshotServer.take_screenshot()
	expect_equal(_get_changed_rect(clean, Image.load_from_file(path)), Rect2i(), "REQ-17: switched off again, the file is clean")


func _test_viewport_and_screen() -> void:
	_reset()
	ScreenshotOverlayServer.text = "Farm\nForest"
	ScreenshotOverlayServer.enabled = true
	for format: String in ["png", "jpg", "webp"]:
		ProjectSettings.set_setting("display/screenshots/format", format)
		var path: String = ScreenshotServer.take_screenshot()
		expect_equal(path.get_extension(), format, "REQ-19: the file is a .%s" % format)
		expect(_has_box(Image.load_from_file(path)), "REQ-19: the .%s has the box" % format)
	ProjectSettings.set_setting("display/screenshots/format", "png")
	var viewport: SubViewport = await _add_viewport(Vector2i(320, 240))
	var viewport_picture := Image.load_from_file(ScreenshotServer.take_screenshot(viewport))
	expect_equal(viewport_picture.get_size(), Vector2i(320, 240), "REQ-19: the picture of a sub viewport")
	expect(_has_box(viewport_picture), "REQ-19: the picture of a sub viewport has the box")
	viewport.queue_free()
	if OS.get_name() != "Windows":
		print("  skipped, not Windows: REQ-19: screens, some platforms cannot capture them")
		return
	var screen: Image = ScreenshotServer.capture_screen(0)
	var screen_picture := Image.load_from_file(ScreenshotServer.take_screen_screenshot(0))
	expect_equal(screen_picture.get_size(), screen.get_size(), "REQ-19: the picture of a whole screen")
	expect(_has_box(screen_picture), "REQ-19: the picture of a whole screen has the box")


func _test_tiny_picture() -> void:
	_reset()
	ScreenshotOverlayServer.enabled = true
	var viewport: SubViewport = await _add_viewport(Vector2i(64, 64))
	var clean: Image = ScreenshotServer.capture_viewport(viewport)
	print("  expected warning: the picture is too small")
	var path: String = ScreenshotServer.take_screenshot(viewport)
	expect(FileAccess.file_exists(path), "REQ-20: a tiny picture is saved anyway")
	expect_equal(_get_changed_rect(clean, Image.load_from_file(path)), Rect2i(), "REQ-20: a tiny picture has no lines")
	viewport.queue_free()


func _add_viewport(size: Vector2i) -> SubViewport:
	var viewport := SubViewport.new()
	viewport.size = size
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	var background := ColorRect.new()
	background.color = PICTURE_COLOR
	background.size = size
	viewport.add_child(background)
	add_child(viewport)
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	return viewport


func _test_scene_covers_picture() -> void:
	_reset()
	var cover := ColorRect.new()
	cover.color = Color.GREEN
	ScreenshotOverlayServer.scene = _pack(cover)
	for size: Vector2i in [PICTURE_SIZE, Vector2i(720, 1280), Vector2i(1920, 1080), Vector2i(320, 180)]:
		var expected: Image = _make_picture(size)
		expected.fill(Color.GREEN)
		expect_equal(_get_changed_rect(expected, _draw(size)), Rect2i(), "REQ-25, 29: the scene covers a picture of %s" % size)
	ScreenshotOverlayServer.scene = _pack_label("{project}")
	var running: Image = _draw()
	get_tree().paused = true
	var paused: Image = _draw()
	get_tree().paused = false
	expect(_get_changed_rect(_make_picture(), running).has_area(), "REQ-29: the scene is in the picture")
	expect_equal(_get_changed_rect(running, paused), Rect2i(), "REQ-29: the same picture in a paused game")


func _test_scene_values() -> void:
	_reset()
	ScreenshotOverlayServer.line_set("Level", "Forest")
	ScreenshotOverlayServer.scene = _pack_label("Forest, screenshot-overlays")
	var expected: Image = _draw()
	expect(_get_changed_rect(_make_picture(), expected).has_area(), "REQ-26: the scene is in the picture")
	ScreenshotOverlayServer.scene = _pack_label("{Level}, {project}")
	expect_equal(_get_changed_rect(expected, _draw()), Rect2i(), "REQ-26: placeholders without a script")
	ScreenshotOverlayServer.scene = _pack(ValueLabel.new())
	expect_equal(_get_changed_rect(expected, _draw()), Rect2i(), "REQ-26: a script asks for the values")
	ScreenshotOverlayServer.line_set("Seed", 7)
	ScreenshotOverlayServer.scene = _pack_label("Level: Forest\nSeed: 7")
	expected = _draw()
	ScreenshotOverlayServer.scene = _pack_label("{lines}")
	expect_equal(_get_changed_rect(expected, _draw()), Rect2i(), "REQ-26: {lines} are all lines of the game")


func _test_scene_in_saved_picture() -> void:
	_reset()
	var cover := ColorRect.new()
	cover.color = Color.GREEN
	ScreenshotOverlayServer.scene = _pack(cover)
	ScreenshotOverlayServer.enabled = true
	await RenderingServer.frame_post_draw
	var clean: Image = ScreenshotServer.capture_viewport()
	var path: String = ScreenshotServer.take_screenshot()
	expect(FileAccess.file_exists(path), "REQ-27: the call returns the path of the file")
	var expected: Image = _make_picture(clean.get_size())
	expected.fill(Color.GREEN)
	expect_equal(_get_changed_rect(expected, Image.load_from_file(path)), Rect2i(), "REQ-27: the file is complete, with the scene")
	expect_equal(_get_changed_rect(clean, ScreenshotServer.capture_viewport()), Rect2i(), "REQ-8: the scene is not on the screen")
	await RenderingServer.frame_post_draw
	expect_equal(_get_changed_rect(clean, ScreenshotServer.capture_viewport()), Rect2i(), "REQ-8: nor in the next frame")


func _test_delivered_box() -> void:
	_reset()
	ScreenshotOverlayServer.line_set("Level", "Forest")
	ScreenshotOverlayServer.line_set("Seed", 48151623)
	var box: Image
	var scene: Image
	var second: int = -1
	while second != int(Time.get_unix_time_from_system()): # Both pictures need the same time.
		second = int(Time.get_unix_time_from_system())
		ScreenshotOverlayServer.scene = null
		box = _draw()
		ScreenshotOverlayServer.scene = OverlayBox
		scene = _draw()
	var clean: Image = _make_picture()
	var corner: Rect2i = _get_changed_rect(clean, box).merge(_get_changed_rect(clean, scene))
	expect(corner.get_area() < clean.get_width() * clean.get_height() / 4, "REQ-30: the delivered scene changes only the corner (%s)" % corner)
	var different: int = 0
	for y in range(corner.position.y, corner.end.y):
		for x in range(corner.position.x, corner.end.x):
			var a: Color = box.get_pixel(x, y)
			var b: Color = scene.get_pixel(x, y)
			different += int(maxf(absf(a.r - b.r), maxf(absf(a.g - b.g), absf(a.b - b.b))) > 0.05)
	var percent: float = 100.0 * different / corner.get_area()
	expect(percent <= 2.0, "REQ-30: the delivered scene looks like the box, at most 2 %% different (got %.2f %%)" % percent)


# ---- REQ-23 and REQ-31: numbers for the guide, they never fail the run

func _prepare_measurement() -> Image:
	_reset()
	ScreenshotOverlayServer.line_set("Level", "Forest")
	ScreenshotOverlayServer.line_set("Seed", 48151623)
	var picture: Image = FastNoiseLite.new().get_image(1920, 1080)
	picture.convert(Image.FORMAT_RGBA8)
	return picture


## The first scene of a game takes longer, so this runs before all other scenes.
func _measure_first_scene() -> void:
	var picture: Image = _prepare_measurement()
	ScreenshotOverlayServer.scene = OverlayBox
	_first_scene_time = _get_milliseconds(func() -> void: ScreenshotOverlayServer.draw_overlay(picture))


func _measure() -> void:
	var picture: Image = _prepare_measurement()
	print("  Measured: 1920 x 1080, eight lines, median of 20, %s, debug build: %s" % [OS.get_processor_name(), OS.is_debug_build()])
	print("  | Check | Expected | Measured |")
	_print_time("Box (REQ-23)", 4.2, _get_median(func() -> void: ScreenshotOverlayServer.draw_overlay(picture)))
	if _has_window:
		ScreenshotOverlayServer.scene = OverlayBox
		_print_time("Scene, the first one", 25.0, _first_scene_time)
		_print_time("Scene (REQ-31)", 5.5, _get_median(func() -> void: ScreenshotOverlayServer.draw_overlay(picture)))
	else:
		print("  skipped, no window: Scene (REQ-31)")
	_print_row("Save as PNG (baseline, no limit)", 42.4, _get_median(func() -> void: ScreenshotServer.save_screenshot(picture, FOLDER.path_join("measure.png"))))


func _get_milliseconds(action: Callable) -> float:
	var start: int = Time.get_ticks_usec()
	action.call()
	return (Time.get_ticks_usec() - start) / 1000.0


func _get_median(action: Callable) -> float:
	var times: Array[float] = []
	for i in 20:
		times.append(_get_milliseconds(action))
	times.sort()
	return (times[9] + times[10]) / 2.0


func _print_time(check: String, expected: float, measured: float) -> void:
	_print_row(check, expected, measured)
	expect(measured <= expected, "%s: at most %.1f ms" % [check, expected])


func _print_row(check: String, expected: float, measured: float) -> void:
	print("  | %s | at most %.1f ms | %.1f ms |" % [check, expected, measured])
