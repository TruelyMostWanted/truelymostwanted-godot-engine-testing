extends FeatureTest
## Color tokens (ColorTokens, ColorTokenServer, ColorTokenTheme). Same tests as scripts/cs/Test.cs.
## Wrong names and files print errors, so they run in a second process (desktop only) and this console stays clean.
## The shader is checked on its picture: that needs a display and is skipped with --headless.

const INK_LIGHT: Color = Color(0.25, 0.125, 0.0)
const INK_DARK: Color = Color(0.75, 0.875, 1.0)
const FIXED: Color = Color(0.125, 0.5, 0.25)
const MAGENTA: Color = Color(1.0, 0.0, 1.0)
const ERRORS_ARGUMENT: String = "--color-token-errors"
const BROKEN_PROJECT: String = "user://color_tokens_missing_file_gd"

var _signals: int = 0
var _finished: int = 0


func _run_tests() -> void:
	if ERRORS_ARGUMENT in OS.get_cmdline_user_args():
		await _print_errors()
		return
	AccessibilitySettingsServer.set_color_scheme(AccessibilitySettingsServer.COLOR_SCHEME_DEFAULT)
	ColorTokenServer.tokens_changed.connect(func() -> void: _signals += 1)
	await _end_frame()
	_test_not_used()
	await _test_names()
	await _test_edit()
	await _test_mode()
	await _test_high_contrast()
	await _test_signal()
	await _test_own_theme()
	await _test_shader()
	_test_wrong_names()
	_test_missing_file()
	expect_equal(_finished, 10, "every test ran to its end")
	ColorTokenServer.tokens = null
	ColorTokenServer.mode = ColorTokenServer.MODE_SYSTEM


## The signal comes at the end of a frame, after process_frame: only the second one is safely behind it.
func _end_frame() -> void:
	await get_tree().process_frame
	await get_tree().process_frame


func _create_tokens() -> ColorTokens:
	var tokens: ColorTokens = ColorTokens.create_default()
	tokens.set_color(&"ink", ColorTokens.APPEARANCE_LIGHT, INK_LIGHT)
	tokens.set_color(&"ink", ColorTokens.APPEARANCE_DARK, INK_DARK)
	return tokens


func _use_tokens() -> ColorTokens:
	var tokens: ColorTokens = _create_tokens()
	ColorTokenServer.tokens = tokens
	ColorTokenServer.mode = ColorTokenServer.MODE_LIGHT
	await _end_frame()
	_signals = 0
	return tokens


func _test_not_used() -> void:
	expect_equal(ColorTokenServer.tokens, null, "REQ-18: a project without a resource has no tokens")
	expect_equal(ColorTokenServer.mode, ColorTokenServer.MODE_SYSTEM, "REQ-18: the mode is the one of the system")
	expect_equal(ThemeDB.get_project_theme(), null, "REQ-18: no theme is set for the project")
	var button: Button = Button.new()
	add_child(button)
	expect_equal(button.get_theme_color(&"font_color"), Color(0.875, 0.875, 0.875), "REQ-18: a button has the text color of Godot")
	var style: StyleBoxFlat = button.get_theme_stylebox(&"normal") as StyleBoxFlat
	expect(style != null and style == ThemeDB.get_default_theme().get_stylebox(&"normal", &"Button"), "REQ-18: a button has the style box of Godot")
	button.free()
	expect_equal(Color.RED, Color(1.0, 0.0, 0.0), "REQ-18: the fixed colors stay")
	_finished += 1


func _test_names() -> void:
	expect_equal(ColorTokenServer.get_token_names().size(), 24, "REQ-1: 24 common names without a resource")
	await _use_tokens()
	expect_equal(ColorTokenServer.get_color(&"ink"), INK_LIGHT, "REQ-1: an own name gives its color")
	expect_equal(ColorTokenServer.get_color(&"problem"), Color.hex(0xc02b2bff), "REQ-1: a common name gives its color")
	expect("ink" in ColorTokenServer.get_token_names(), "REQ-1: the own name is in the list")
	expect_equal(ColorTokenServer.get_color(&"inc", FIXED), FIXED, "REQ-16: an unknown name gives the own default")
	_finished += 1


func _test_edit() -> void:
	var tokens: ColorTokens = await _use_tokens()
	tokens.set_color(&"road", ColorTokens.APPEARANCE_LIGHT, FIXED)
	expect_equal(ColorTokenServer.get_color(&"road"), FIXED, "REQ-3: a new name has a color at once")
	expect(tokens.has_color(&"road", ColorTokens.APPEARANCE_LIGHT), "REQ-3: the new name has a color for light")
	expect(not tokens.has_color(&"road", ColorTokens.APPEARANCE_DARK), "REQ-3: and none for dark")
	expect_equal(tokens.get_color(&"road", ColorTokens.APPEARANCE_DARK), FIXED, "REQ-3: dark takes the color for light")
	tokens.rename_token(&"road", &"path")
	expect_equal(ColorTokenServer.get_color(&"path"), FIXED, "REQ-3: the color goes with the new name")
	expect(not tokens.has_token(&"road"), "REQ-3: the old name is gone")
	tokens.set_color(&"path", ColorTokens.APPEARANCE_DARK, INK_DARK)
	tokens.clear_color(&"path", ColorTokens.APPEARANCE_LIGHT)
	expect_equal(ColorTokenServer.get_color(&"path"), INK_DARK, "REQ-3: without its color for light the name takes the one for dark")
	tokens.remove_token(&"path")
	expect(not "path" in ColorTokenServer.get_token_names(), "REQ-3: a removed name is not in the list")
	tokens.set_color(&"text", ColorTokens.APPEARANCE_LIGHT, FIXED)
	tokens.remove_token(&"text")
	var text_color: Color = ColorTokens.create_default().light[&"text"]
	expect_equal(ColorTokenServer.get_color(&"text"), text_color, "REQ-3: a removed common name has its default color again")
	_finished += 1


func _test_mode() -> void:
	await _use_tokens()
	var button: Button = Button.new()
	button.theme = ColorTokenTheme.new()
	add_child(button)
	await _end_frame()
	expect_equal(button.get_theme_color(&"font_color"), ColorTokenServer.get_color(&"text"), "REQ-5: a button has the color of the text")
	expect(not ColorTokenServer.is_dark(), "REQ-5: light is not dark")

	# What a drawing and a button show at the end of the frame of the signal, before it is drawn.
	var seen: Dictionary = {}
	var look: Callable = func() -> void:
		seen.frame = Engine.get_process_frames()
		seen.drawing = ColorTokenServer.get_color(&"ink")
		seen.button = button.get_theme_color(&"font_color")
	var on_changed: Callable = func() -> void:
		seen.signal_frame = Engine.get_process_frames()
		look.call_deferred()
	ColorTokenServer.tokens_changed.connect(on_changed)
	ColorTokenServer.mode = ColorTokenServer.MODE_DARK
	expect(ColorTokenServer.is_dark(), "REQ-5: dark at once")
	expect_equal(ColorTokenServer.get_appearance(), ColorTokens.APPEARANCE_DARK, "REQ-5: the look is dark")
	expect_equal(ColorTokenServer.get_color(&"ink"), INK_DARK, "REQ-5: the color is the one for dark at once")
	var text_color: Color = ColorTokenServer.get_color(&"text")
	await _end_frame()
	ColorTokenServer.tokens_changed.disconnect(on_changed)
	expect_equal(seen.get("frame"), seen.get("signal_frame", -1), "REQ-5: drawing and menu change in the same frame")
	expect_equal(seen.get("drawing"), INK_DARK, "REQ-5: the drawing is dark")
	expect_equal(seen.get("button"), text_color, "REQ-5: the button is dark")

	ColorTokenServer.mode = ColorTokenServer.MODE_SYSTEM
	var is_dark: bool = DisplayServer.is_dark_mode() if DisplayServer.is_dark_mode_supported() else true
	expect_equal(ColorTokenServer.is_dark(), is_dark, "REQ-5: as the system, or dark if it does not tell")
	button.free()
	_finished += 1


func _test_high_contrast() -> void:
	var tokens: ColorTokens = await _use_tokens()
	tokens.set_color(&"surface", ColorTokens.APPEARANCE_HIGH_CONTRAST_DARK, Color(0.125, 0.125, 0.0))
	var button: Button = Button.new()
	button.theme = ColorTokenTheme.new()
	add_child(button)
	AccessibilitySettingsServer.set_color_scheme(AccessibilitySettingsServer.COLOR_SCHEME_HIGH_CONTRAST_DARK)
	await _end_frame()
	expect_equal(ColorTokenServer.get_appearance(), ColorTokens.APPEARANCE_HIGH_CONTRAST_DARK, "REQ-7: the look is high contrast")
	expect_equal(ColorTokenServer.mode, ColorTokenServer.MODE_LIGHT, "REQ-7: the mode is kept, but does not count")
	expect_equal(ColorTokenServer.get_color(&"text"), Color.WHITE, "REQ-7: the text is white")
	expect_equal(button.get_theme_color(&"font_color"), Color.WHITE, "REQ-7: the text of a button too")
	expect_equal(ColorTokenServer.get_color(&"surface"), Color(0.125, 0.125, 0.0), "REQ-7: a color of the project counts")
	for role: StringName in [&"text", &"surface", &"accent", &"border", &"focus", &"problem"]:
		expect_equal(ColorTokenServer.get_color(role), AccessibilitySettingsServer.get_scheme_color(role), "REQ-7: %s is the same for drawings and menus" % role)
	AccessibilitySettingsServer.set_color_scheme(AccessibilitySettingsServer.COLOR_SCHEME_DEFAULT)
	await _end_frame()
	expect_equal(ColorTokenServer.get_appearance(), ColorTokens.APPEARANCE_LIGHT, "REQ-7: without the scheme the mode counts again")
	button.free()
	_finished += 1


func _test_signal() -> void:
	var tokens: ColorTokens = await _use_tokens()
	ColorTokenServer.mode = ColorTokenServer.MODE_DARK
	tokens.set_color(&"ink", ColorTokens.APPEARANCE_DARK, FIXED)
	tokens.set_color(&"road", ColorTokens.APPEARANCE_DARK, FIXED)
	expect_equal(_signals, 0, "REQ-8: no signal before the end of the frame")
	await _end_frame()
	expect_equal(_signals, 1, "REQ-8: one signal for three changes")
	ColorTokenServer.mode = ColorTokenServer.MODE_LIGHT
	ColorTokenServer.mode = ColorTokenServer.MODE_DARK
	await _end_frame()
	expect_equal(_signals, 1, "REQ-8: no signal if the colors are the same as before")
	_finished += 1


func _test_own_theme() -> void:
	await _use_tokens()
	var box: StyleBoxFlat = StyleBoxFlat.new()
	box.bg_color = FIXED
	var source: Theme = Theme.new()
	source.set_color(&"font_color", &"Label", FIXED)
	source.set_stylebox(&"normal", &"Button", box)
	source.set_type_variation(&"DangerButton", &"Button")
	var theme: ColorTokenTheme = ColorTokenTheme.new()
	theme.source = source
	theme.set_color_link("DangerButton/styles/normal:bg_color", &"problem")
	theme.set_color_link("Label/colors/font_shadow_color", &"ink")
	await _end_frame()
	expect_equal(theme.get_color(&"font_color", &"Label"), FIXED, "REQ-10: a color of my theme stays")
	expect_equal((theme.get_stylebox(&"normal", &"Button") as StyleBoxFlat).bg_color, FIXED, "REQ-10: a style box of my theme stays")
	expect_equal(theme.get_color(&"font_shadow_color", &"Label"), INK_LIGHT, "REQ-10: a linked color follows its name")
	expect_equal((theme.get_stylebox(&"normal", &"DangerButton") as StyleBoxFlat).bg_color, ColorTokenServer.get_color(&"problem"), "REQ-10: a linked style box too")
	expect_equal(theme.get_color_link("Label/colors/font_shadow_color"), &"ink", "REQ-10: the link can be read")
	expect_equal(theme.get_color_link("Label/colors/font_color"), &"", "REQ-10: a color of my theme has no link")
	ColorTokenServer.mode = ColorTokenServer.MODE_DARK
	await _end_frame()
	expect_equal(theme.get_color(&"font_color", &"Label"), FIXED, "REQ-10: my color stays in dark")
	expect_equal(theme.get_color(&"font_shadow_color", &"Label"), INK_DARK, "REQ-10: the linked color is dark")
	expect_equal(box.bg_color, FIXED, "REQ-10: my style box is not changed")
	theme.clear_color_link("Label/colors/font_shadow_color")
	theme.built_in_links = false
	await _end_frame()
	expect_equal(theme.color_links.size(), 1, "REQ-10: a link can be removed")
	expect_equal(theme.get_color_link("LineEdit/colors/font_color"), &"", "REQ-10: the links of the engine can be off")
	_finished += 1


func _test_shader() -> void:
	if DisplayServer.get_name() == "headless":
		print("  SKIP  REQ-12: the shader (needs a display)")
		_finished += 1
		return
	await _use_tokens()
	var shader: Shader = Shader.new()
	shader.code = "shader_type canvas_item;\nglobal uniform vec4 token_ink : source_color;\nvoid fragment() {\n\tCOLOR = token_ink;\n}\n"
	var river: ColorRect = ColorRect.new()
	river.size = Vector2(16, 16)
	river.material = ShaderMaterial.new()
	(river.material as ShaderMaterial).shader = shader
	var viewport: SubViewport = SubViewport.new()
	viewport.size = Vector2i(16, 16)
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	viewport.add_child(river)
	add_child(viewport)
	_expect_near(await _get_pixel(viewport), INK_LIGHT, "REQ-12: the shader has the color for light")
	ColorTokenServer.mode = ColorTokenServer.MODE_DARK
	_expect_near(await _get_pixel(viewport), INK_DARK, "REQ-12: the shader has the color for dark")
	viewport.free()
	_finished += 1


func _get_pixel(viewport: SubViewport) -> Color:
	await _end_frame()
	await RenderingServer.frame_post_draw
	return viewport.get_texture().get_image().get_pixel(8, 8)


## A picture has 8 bits per channel.
func _expect_near(actual: Color, expected: Color, message: String) -> void:
	var is_near: bool = absf(actual.r - expected.r) < 0.01 and absf(actual.g - expected.g) < 0.01 and absf(actual.b - expected.b) < 0.01
	expect(is_near, "%s (expected %s, got %s)" % [message, expected, actual])


## Runs in the second process: the results stand in lines with PROBE, the messages of the engine between them.
func _print_errors() -> void:
	var tokens: ColorTokens = await _use_tokens()
	print("PROBE unknown %s" % (ColorTokenServer.get_color(&"inc") == MAGENTA))
	print("PROBE again %s" % (ColorTokenServer.get_color(&"inc") == MAGENTA))
	tokens.set_color(&"1 ink", ColorTokens.APPEARANCE_LIGHT, FIXED)
	print("PROBE refused %s" % (not tokens.has_token(&"1 ink")))
	var theme: ColorTokenTheme = ColorTokenTheme.new()
	theme.set_color_link("Label/font_color", &"ink")
	print("PROBE no link %s" % theme.color_links.is_empty())
	theme.set_color_link("DangerButon/styles/normal:bg_color", &"problem")
	theme.set_color_link("Label/colors/font_color", &"ink")
	await _end_frame()
	print("PROBE goes on %s" % (theme.get_color(&"font_color", &"Label") == INK_LIGHT))


func _test_wrong_names() -> void:
	if not OS.has_feature("pc"):
		print("  SKIP  REQ-16, REQ-17: wrong names (needs a desktop platform to start a second process)")
		_finished += 1
		return
	var text: String = _execute(["--headless", "--path", ProjectSettings.globalize_path("res://"), scene_file_path, "--", ERRORS_ARGUMENT])
	expect(text.contains("PROBE unknown true"), "REQ-16: an unknown name gives magenta")
	expect(text.contains("PROBE again true"), "REQ-16: also the second time")
	expect_equal(text.count("no token \"inc\""), 1, "REQ-16: one warning for two calls")
	expect(text.contains("PROBE refused true"), "REQ-17: a name that is not allowed is not added")
	expect(text.contains("The color token name \"1 ink\" is not allowed"), "REQ-17: the error names it")
	expect(text.contains("PROBE no link true"), "REQ-17: a wrong path is no link")
	expect(text.contains("\"Label/font_color\" is no path of a color"), "REQ-17: the error names the path")
	expect(text.contains("no style box for the link \"DangerButon/styles/normal:bg_color\""), "REQ-17: the error names the link to nothing")
	expect(text.contains("PROBE goes on true"), "REQ-17: the other links work")
	_finished += 1


func _test_missing_file() -> void:
	if not OS.has_feature("pc"):
		print("  SKIP  REQ-17: a missing file (needs a desktop platform to start a second process)")
		_finished += 1
		return
	var folder: String = ProjectSettings.globalize_path(BROKEN_PROJECT)
	DirAccess.make_dir_recursive_absolute(folder)
	_write(folder.path_join("project.godot"), "config_version=5\n\n[application]\n\nconfig/name=\"color-tokens\"\n\n[gui]\n\ncolors/tokens=\"res://theme/color_tokens.tres\"\n")
	_write(folder.path_join("probe.gd"), "extends SceneTree\n\n\nfunc _init() -> void:\n\tprint(\"PROBE names %d\" % ColorTokenServer.get_token_names().size())\n\tquit()\n")
	var text: String = _execute(["--headless", "--path", folder, "--script", "res://probe.gd"])
	expect_equal(text.count("cannot load \"res://theme/color_tokens.tres\""), 1, "REQ-17: one error names the missing file")
	expect(text.contains("PROBE names 24"), "REQ-17: the game goes on with the common names")
	_remove_folder(folder)
	_finished += 1


func _execute(arguments: Array[String]) -> String:
	var output: Array = []
	var code: int = OS.execute(OS.get_executable_path(), arguments, output, true)
	expect_equal(code, 0, "the second process ends without a failure")
	return "".join(output)


func _write(path: String, text: String) -> void:
	var file: FileAccess = FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


func _remove_folder(folder: String) -> void:
	var dir: DirAccess = DirAccess.open(folder)
	dir.include_hidden = true
	for file: String in dir.get_files():
		dir.remove(file)
	for sub_folder: String in dir.get_directories():
		_remove_folder(folder.path_join(sub_folder))
	DirAccess.remove_absolute(folder)
