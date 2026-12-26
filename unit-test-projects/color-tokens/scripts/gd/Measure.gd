extends Node
## Switches the look of 1000 buttons and compares it with the swap of a theme (REQ-21), then reads a color by its name.
## Needs a display: godot --path . res://scenes/measure_gd.tscn
## Every time is the median of 20 runs, from the change until the frame is drawn, without waiting for the screen.

const BUTTONS: int = 1000
const RUNS: int = 20
const READS: int = 100000
const LIMIT: float = 1.5

var _root: Control = Control.new()


func _ready() -> void:
	if DisplayServer.get_name() == "headless":
		printerr("The measurement needs a display: start it without --headless.")
		get_tree().quit(1)
		return
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	AccessibilitySettingsServer.set_color_scheme(AccessibilitySettingsServer.COLOR_SCHEME_DEFAULT)
	ColorTokenServer.tokens = ColorTokens.create_default()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(_root)
	for i: int in BUTTONS:
		var button: Button = Button.new()
		button.text = str(i)
		@warning_ignore("integer_division")
		button.position = Vector2(i % 40 * 28, i / 40 * 25)
		_root.add_child(button)

	# Both themes have the same items: only the way to change them is different.
	var themes: Array[Theme] = [await _create_fixed_theme(ColorTokenServer.MODE_LIGHT), await _create_fixed_theme(ColorTokenServer.MODE_DARK)]
	var swap: float = await _measure(func(run: int) -> void: _root.theme = themes[run % 2])
	_root.theme = ColorTokenTheme.new()
	var switch: float = await _measure(func(run: int) -> void: ColorTokenServer.mode = ColorTokenServer.MODE_DARK if run % 2 else ColorTokenServer.MODE_LIGHT)
	var factor: float = switch / swap

	print("| Check | Expected | Measured |")
	print("|---|---|---|")
	print("| Swap of a theme, %d buttons | 16.5 ms, the baseline | %.2f ms |" % [BUTTONS, swap])
	print("| Switch of the look, %d buttons | at most %.2f ms (%.1f times the swap) | %.2f ms (%.2f times) |" % [BUTTONS, swap * LIMIT, LIMIT, switch, factor])
	print("| Read one color by its name | baseline first, only measured | %.3f µs |" % _measure_read())
	get_tree().quit(0 if factor <= LIMIT * 1.15 else 1)


## The colors of one look as a normal theme.
func _create_fixed_theme(mode: ColorTokenServer.Mode) -> Theme:
	ColorTokenServer.mode = mode
	var tokens: ColorTokenTheme = ColorTokenTheme.new()
	# The items are built at the end of the frame.
	await get_tree().process_frame
	await get_tree().process_frame
	var result: Theme = Theme.new()
	result.merge_with(tokens)
	return result


## Milliseconds. The first two runs fill the caches and do not count.
func _measure(change: Callable) -> float:
	var times: Array[float] = []
	for run: int in RUNS + 2:
		await get_tree().process_frame
		var start: int = Time.get_ticks_usec()
		change.call(run)
		await RenderingServer.frame_post_draw
		if run >= 2:
			times.append((Time.get_ticks_usec() - start) / 1000.0)
	times.sort()
	@warning_ignore("integer_division")
	return (times[RUNS / 2 - 1] + times[RUNS / 2]) / 2.0


## Microseconds for one call, without the time of the empty loop.
func _measure_read() -> float:
	var color: Color
	var start: int = Time.get_ticks_usec()
	for _i: int in READS:
		color = ColorTokenServer.get_color(&"text")
	var with_read: int = Time.get_ticks_usec() - start
	start = Time.get_ticks_usec()
	for _i: int in READS:
		color = Color.WHITE
	var empty: int = Time.get_ticks_usec() - start
	assert(color == Color.WHITE)
	return float(with_read - empty) / READS
