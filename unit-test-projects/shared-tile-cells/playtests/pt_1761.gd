@tool
extends "res://addons/playtest/plugin.gd"
# #1761: field Shared Cells of a TileMapLayer next to the MOCKUP (#1010), one screenshot per state.
# Menu items are chosen by their signal, all other clicks are real events. Look at the pictures too: size, order, icons.

const DIR := "res://pt1761/"
const EXITS := &"path_graph_neighbors"
const CELLS_ICON := &"TileMapCells"

var walls: TileMapLayer

func sc_picker() -> EditorResourcePicker:
	for picker in find_class(EditorInterface.get_inspector(), "EditorTileMapCellsPicker"):
		if picker.is_visible_in_tree():
			return picker
	return null

func sc_menu() -> PopupMenu:
	var buttons := sc_picker().get_children().filter(func(c: Node) -> bool: return c is Button and c.visible)
	await click_control(buttons.back())
	await frames(5)
	for child in sc_picker().get_children():
		if child is PopupMenu:
			return child
	return null

func sc_items(menu: PopupMenu) -> Array:
	var items := []
	for i in menu.item_count:
		items.append("-" if menu.is_item_separator(i) else menu.get_item_text(i))
	return items

func sc_choose(text: String) -> void:
	var menu := await sc_menu()
	var id := -1
	for i in menu.item_count:
		if menu.get_item_text(i) == text:
			id = menu.get_item_id(i)
	menu.hide()
	check("1761 menu has " + text, id >= 0)
	menu.id_pressed.emit(id)
	await get_tree().create_timer(1.0).timeout # Godot merges the same action within 0.8 s into one undo step.

func sc_undo(redo := false) -> void:
	var history := ur_of(walls)
	if redo:
		history.redo()
	else:
		history.undo()
	await frames(10)

func sc_select(node: Node) -> void:
	EditorInterface.get_selection().clear()
	EditorInterface.get_selection().add_node(node)
	EditorInterface.edit_node(node)
	await frames(20)

func pt_1761() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(DIR))
	var file_cells := TileMapCells.new()
	file_cells.set_cell(Vector2i(9, 9), 0, Vector2i.ZERO)
	ResourceSaver.save(file_cells, DIR + "walls.tres")
	ResourceSaver.save(TileSet.new(), DIR + "dungeon.tres")
	write(DIR + "level.tscn", "[gd_scene load_steps=2 format=3]\n\n[ext_resource type=\"TileSet\" path=\"res://pt1761/dungeon.tres\" id=\"1\"]\n\n[node name=\"Level\" type=\"Node2D\"]\n\n[node name=\"Walls\" type=\"TileMapLayer\" parent=\".\"]\ntile_set = ExtResource(\"1\")\n")
	await rescan()
	EditorInterface.open_scene_from_path(DIR + "level.tscn")
	await frames(30)
	walls = EditorInterface.get_edited_scene_root().get_node("Walls")
	walls.set_cell(Vector2i(1, 2), 0, Vector2i.ZERO)
	walls.set_cell(Vector2i(3, 2), 0, Vector2i.ZERO)
	walls.set_meta(EXITS, {Vector2i(1, 2): 3})
	var own := walls.tile_map_data

	await sc_select(walls)
	check("1761 one field", find_class(EditorInterface.get_inspector(), "EditorTileMapCellsPicker").size() == 1)
	await shot("1_own_cells")

	var menu := await sc_menu()
	var theme := EditorInterface.get_editor_theme()
	check("1761 TileMapCells has a class icon", theme.has_icon(CELLS_ICON, &"EditorIcons"))
	var icon := theme.get_icon(CELLS_ICON, &"EditorIcons")
	check("1761 the class icon in the menu", menu.get_item_icon(0) == icon and icon != theme.get_icon(&"TileMapLayer", &"EditorIcons"))
	check("1761 menu of the empty field", sc_items(menu).slice(0, 3) == ["New TileMapCells", "Quick Load...", "Load..."], sc_items(menu))
	await shot("2_start_sharing")
	menu.hide()

	await sc_choose("New TileMapCells")
	check("1761 REQ-6 the cells move along", walls.shared_cells != null and walls.tile_map_data == own)
	check("1761 REQ-6 the exits move along", walls.shared_cells.path_graph_neighbors == {Vector2i(1, 2): 3})
	await sc_undo()
	check("1761 REQ-11 undo New", walls.shared_cells == null and walls.tile_map_data == own and walls.get_meta(EXITS, {}) == {Vector2i(1, 2): 3})
	await sc_undo(true)
	check("1761 REQ-11 redo New", walls.shared_cells != null and walls.tile_map_data == own)

	var shadow: TileMapLayer = walls.duplicate()
	shadow.name = "WallShadow"
	walls.get_parent().add_child(shadow)
	shadow.owner = walls.owner
	check("1761 a duplicate shares", shadow.shared_cells == walls.shared_cells)
	EditorInterface.save_scene()
	EditorInterface.reload_scene_from_path(DIR + "level.tscn") # Counts the places again.
	await frames(30)
	walls = EditorInterface.get_edited_scene_root().get_node("Walls")
	shadow = EditorInterface.get_edited_scene_root().get_node("WallShadow")
	await sc_select(walls)
	var link: Button = sc_picker().get_children().filter(func(c: Node) -> bool: return c is Button and c.visible and "2 places" in c.tooltip_text).front()
	check("1761 link button", link != null and link.tooltip_text == "This TileMapCells is used in 2 places.\nLeft-click to make it unique.", link.tooltip_text if link else "")
	check("1761 the class icon in the field", sc_picker().get_children().any(func(c: Node) -> bool: return c is Button and c.is_visible_in_tree() and c.icon == icon))
	await shot("3_shared")
	menu = await sc_menu()
	check("1761 menu of the shared field", sc_items(menu).slice(0, 11) == ["New TileMapCells", "Quick Load...", "Load...", "-", "Edit", "Clear", "Make Unique", "Save", "Save As...", "-", "Copy"], sc_items(menu))
	await shot("4_make_unique")
	menu.hide()

	var shared := walls.shared_cells
	await sc_choose("Make Unique")
	check("1761 REQ-8 own copy", walls.shared_cells != shared and shadow.shared_cells == shared and walls.tile_map_data == own)
	await sc_undo()
	check("1761 REQ-11 undo Make Unique", walls.shared_cells == shared)
	await sc_choose("Clear")
	check("1761 REQ-9 Clear keeps the cells", walls.shared_cells == null and walls.tile_map_data == own)
	await sc_undo()
	check("1761 REQ-11 undo Clear", walls.shared_cells == shared)
	await sc_undo(true)

	# Load into a painted layer, as the Load... dialog and a dropped file do it.
	var picker := sc_picker()
	picker.edited_resource = load(DIR + "walls.tres")
	picker.resource_changed.emit(picker.edited_resource)
	await frames(10)
	check("1761 Load shows the file", walls.get_used_cells() == [Vector2i(9, 9)], walls.get_used_cells())
	await sc_undo()
	check("1761 REQ-11 undo Load: old cells", walls.shared_cells == null and walls.tile_map_data == own, walls.get_used_cells())
	check("1761 REQ-11 undo Load: old exits", walls.get_meta(EXITS, {}) == {Vector2i(1, 2): 3}, walls.get_meta(EXITS, {}))

	# Quick Load on a layer with own cells, then Cancel: nothing may change.
	await sc_choose("Quick Load...")
	var dialogs := find_class(get_tree().root, "EditorQuickOpenDialog").filter(func(d: Window) -> bool: return d.visible)
	check("1761 Quick Load is open", dialogs.size() == 1, dialogs)
	for dialog: Window in dialogs:
		await shot("5_quick_load")
		check("1761 Quick Load shows the class icon", find_class(dialog, "TextureRect").any(func(r: TextureRect) -> bool: return r.is_visible_in_tree() and r.texture == icon))
		dialog.notification(NOTIFICATION_WM_CLOSE_REQUEST) # What the X of the window does. The signal close_requested alone closes nothing.
	await frames(10)
	check("1761 Quick Load is closed", dialogs.all(func(d: Window) -> bool: return not d.visible))
	check("1761 Quick Load, Cancel", walls.shared_cells == null and walls.tile_map_data == own)

	# Several layers selected: no Shared Cells field, the other fields stay.
	EditorInterface.get_selection().clear()
	EditorInterface.get_selection().add_node(walls)
	EditorInterface.get_selection().add_node(shadow)
	await frames(30)
	var fields := []
	for field in find_class(EditorInterface.get_inspector(), "EditorProperty"):
		fields.append(String(field.get_edited_property()))
	check("1761 two layers: both are edited", EditorInterface.get_inspector().get_edited_object().get_class() == "MultiNodeEdit")
	check("1761 two layers: no Shared Cells", not fields.has("shared_cells"), fields)
	check("1761 two layers: other fields", fields.has("enabled") and fields.has("tile_set") and fields.has("y_sort_origin"), fields)
	await shot("6_two_layers")

	EditorInterface.save_scene()
	EditorInterface.close_scene()
	await frames(10)
	for file in DirAccess.get_files_at(DIR):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(DIR + file))
	DirAccess.remove_absolute(ProjectSettings.globalize_path(DIR))
