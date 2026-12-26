@tool
extends EditorPlugin
# Base of the editor scenarios: starts the one named by "scenario=", prints PASS and FAIL lines, saves pictures into "out=".
# The mouse is moved by input events of the engine, never by events of the system.

var scenario := ""
var out := "user://"
var mouse_pos := Vector2.ZERO

func L(msg: Variant) -> void:
	print("PT [%d] %s" % [Time.get_ticks_msec(), msg])

func _enter_tree() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("scenario="):
			scenario = a.trim_prefix("scenario=")
		if a.begins_with("out="):
			out = a.trim_prefix("out=")
	if scenario.is_empty():
		return
	L("start scenario " + scenario)
	OS.low_processor_usage_mode = false
	_run.call_deferred()

func _run() -> void:
	await wait_scan()
	await call(scenario)
	L("scenario end")
	await frames(10)
	get_tree().quit()

func check(what: String, ok: bool, detail: Variant = "") -> void:
	L("%s %s %s" % ["PASS" if ok else "FAIL", what, detail])

func shot(picture: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	get_tree().root.get_texture().get_image().save_png("%s/%s_%s.png" % [out, scenario, picture])
	L("shot " + picture)

func frames(n: int) -> void:
	for i in n:
		await get_tree().process_frame

func wait_scan() -> void:
	await frames(5)
	while EditorInterface.get_resource_filesystem().is_scanning():
		await frames(2)
	await frames(5)

func rescan() -> void:
	EditorInterface.get_resource_filesystem().scan()
	await frames(3)
	await wait_scan()

func write(path: String, text: String) -> void:
	DirAccess.make_dir_recursive_absolute(path.get_base_dir())
	FileAccess.open(path, FileAccess.WRITE).store_string(text)

func remove_dir(dir: String) -> void:
	for file in DirAccess.get_files_at(dir):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(dir + file))
	DirAccess.remove_absolute(ProjectSettings.globalize_path(dir))

func ur_of(obj: Object) -> UndoRedo:
	var manager := EditorInterface.get_editor_undo_redo()
	return manager.get_history_undo_redo(manager.get_object_history_id(obj))

func find_class(root: Node, cls: String) -> Array:
	return root.find_children("*", "", true, false).filter(func(n: Node) -> bool: return n.is_class(cls))

func visible_class(cls: String) -> Control:
	for c: Control in find_class(EditorInterface.get_base_control(), cls):
		if c.is_visible_in_tree():
			return c
	return null

func button_named(text: String) -> Button:
	for b: Button in find_class(EditorInterface.get_base_control(), "Button"):
		if b.is_visible_in_tree() and (b.accessibility_name == text or b.tooltip_text == text):
			return b
	return null

func select(node: Node) -> void:
	EditorInterface.set_main_screen_editor("2D")
	EditorInterface.get_selection().clear()
	EditorInterface.get_selection().add_node(node)
	EditorInterface.edit_node(node)
	await frames(20)

# Mouse.
func center_of(c: Control) -> Vector2:
	return c.get_global_transform_with_canvas() * (c.size / 2)

func mouse_move(pos: Vector2, mask := 0) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	motion.relative = pos - mouse_pos
	motion.button_mask = mask
	mouse_pos = pos
	Input.parse_input_event(motion)
	await frames(3)

func mouse_button(pos: Vector2, pressed: bool, index := MOUSE_BUTTON_LEFT, shift := false, double := false) -> void:
	var button := InputEventMouseButton.new()
	button.button_index = index
	button.button_mask = (1 << (index - 1)) if pressed else 0
	button.shift_pressed = shift
	button.double_click = double
	button.pressed = pressed
	button.position = pos
	button.global_position = pos
	Input.parse_input_event(button)
	await frames(3)

func click_at(pos: Vector2, index := MOUSE_BUTTON_LEFT, shift := false, double := false) -> void:
	await mouse_move(pos)
	await mouse_button(pos, true, index, shift)
	await mouse_button(pos, false, index, shift)
	if double:
		await mouse_button(pos, true, index, shift, true)
		await mouse_button(pos, false, index, shift)

func drag(from: Vector2, to: Vector2, index := MOUSE_BUTTON_LEFT) -> void:
	await mouse_move(from)
	await mouse_button(from, true, index)
	await mouse_move((from + to) / 2, 1 << (index - 1))
	await mouse_move(to, 1 << (index - 1))
	await mouse_button(to, false, index)

# A click that only the engine sees, as the older scenarios use it.
func click_control(c: Control) -> void:
	var pos := center_of(c)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	c.get_viewport().push_input(motion)
	await frames(1)
	for pressed: bool in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
		button.pressed = pressed
		button.position = pos
		button.global_position = pos
		c.get_viewport().push_input(button)
		await frames(2)

# Position of a cell in the window. The 2D view has to show it.
func cell_pos(layer: TileMapLayer, cell: Vector2i) -> Vector2:
	var view := visible_class("CanvasItemEditorViewport")
	var canvas := EditorInterface.get_editor_viewport_2d().global_canvas_transform * layer.get_global_transform()
	var pos := view.get_global_rect().position + canvas * layer.map_to_local(cell)
	check("cell %s is in view" % cell, view.get_global_rect().has_point(pos), pos)
	return pos

func shown_tooltip() -> String:
	for popup: PopupPanel in find_class(get_tree().root, "PopupPanel"):
		if popup.visible and popup.theme_type_variation == &"TooltipPanel":
			return (find_class(popup, "Label").front() as Label).text
	return ""

# The mouse rests on a control until its tooltip is open, one picture, and the mouse leaves. A picture has no mouse pointer.
# A move of the real mouse closes a tooltip, so there are three tries.
func shot_tooltip(control: Control, picture: String) -> void:
	for i in 3:
		await mouse_move(center_of(control) + Vector2(8, 0))
		await mouse_move(center_of(control))
		await get_tree().create_timer(1.0).timeout
		if not shown_tooltip().is_empty():
			break
	check("tooltip %s is open" % picture, shown_tooltip() == control.tooltip_text, shown_tooltip())
	await shot(picture)
	await mouse_move(Vector2(get_tree().root.size) * Vector2(0.25, 0.01)) # The empty part of the title bar.
	await frames(5)
