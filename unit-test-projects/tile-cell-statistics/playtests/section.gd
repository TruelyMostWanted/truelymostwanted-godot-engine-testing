@tool
extends "res://addons/playtest/plugin.gd"
# Reads the section "Cell Statistics" of the inspector, as a person sees it.

const LEVEL := "res://scenes/level.tscn"
const OWN_CELLS := "res://scenes/level_own_cells.tscn"
const CELLS := "res://resources/ground_cells.tres"

# Without a window the root is 64 x 64, and buttons outside of it miss the mouse.
func _run() -> void:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1700, 1000)
		await frames(10)
	await super()

func section() -> FoldableContainer:
	for container: FoldableContainer in find_class(EditorInterface.get_inspector(), "FoldableContainer"):
		if container.is_visible_in_tree() and container.title == "Cell Statistics":
			return container
	return null

# The dock slot with the inspector, a direct child of a split.
func inspector_slot() -> Control:
	var slot: Control = EditorInterface.get_inspector()
	while not slot.get_parent() is SplitContainer:
		slot = slot.get_parent_control()
	return slot

func list() -> Tree:
	return find_class(section(), "Tree").front()

# The text beside a name, "" when the line is not there.
func value(line: String) -> String:
	for label: Label in find_class(section(), "Label"):
		if label.text == line and label.is_visible_in_tree():
			var control := label.get_parent().get_child(label.get_index() + 1)
			return (control.get_child(0) as Label).text if control is ProgressBar else control.text
	return ""

func hint() -> String:
	for label: Label in find_class(section(), "Label"):
		if label.is_visible_in_tree() and label.autowrap_mode != TextServer.AUTOWRAP_OFF:
			return label.text
	return ""

# Every row as "text | cells | share", the tiles of a source with a leading "- ".
func rows() -> PackedStringArray:
	var result: PackedStringArray = []
	for group in list().get_root().get_children():
		result.append("%s | %s | %s" % [group.get_text(0), group.get_text(1), group.get_text(2)])
		for tile in group.get_children():
			result.append("- %s | %s | %s" % [tile.get_text(0), tile.get_text(1), tile.get_text(2)])
	return result

func expect_rows(what: String, expected: PackedStringArray) -> void:
	check(what, rows() == expected, rows())

func expect_value(what: String, line: String, expected: String) -> void:
	check(what, value(line) == expected, value(line))

func wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout

func click_row(item: TreeItem) -> void:
	EditorInterface.get_inspector().ensure_control_visible(list())
	await frames(5)
	list().scroll_to_item(item)
	await frames(5)
	var area := list().get_item_area_rect(item, 1)
	await click_at(list().get_global_transform_with_canvas() * area.get_center())
	await frames(10)

func press_key(keycode: Key) -> void:
	for pressed: bool in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.physical_keycode = keycode
		event.pressed = pressed
		Input.parse_input_event(event)
		await frames(3)

func open_scene(path: String) -> Node:
	EditorInterface.open_scene_from_path(path)
	await frames(30)
	return EditorInterface.get_edited_scene_root()
