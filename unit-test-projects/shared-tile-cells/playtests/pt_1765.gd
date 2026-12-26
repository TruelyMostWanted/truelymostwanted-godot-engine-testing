@tool
extends "res://addons/playtest/plugin.gd"
# #1765: the note SharedCellsNote of the TileMap editor next to the MOCKUP (#1010), one screenshot per state, and no painting of
# cells of another scene. Clicks into the 2D view are real events. Look at the pictures too: place, color, grey tools.
# With the mouse on the note and on the link button for the tooltips. Tooltips, tabs and the clicks on blocked cells have never run yet.

const DIR := "res://pt1765/"
const EXITS := &"path_graph_neighbors"

func sn_find(node_name: String) -> Control:
	return EditorInterface.get_base_control().find_child(node_name, true, false)

func sn_select(node: Node) -> void:
	EditorInterface.set_main_screen_editor("2D")
	EditorInterface.get_selection().clear()
	EditorInterface.get_selection().add_node(node)
	EditorInterface.edit_node(node)
	await frames(20)

func sn_layer(node_name: String) -> TileMapLayer:
	return EditorInterface.get_edited_scene_root().get_node(node_name)

func sn_check(state: String, text: String, tooltip := "") -> void:
	var note := sn_find("SharedCellsNote")
	var label := note.get_node("Text") as Label
	check("1765 %s: visible" % state, note.is_visible_in_tree() == not text.is_empty())
	check("1765 %s: text" % state, label.text == text, label.text)
	check("1765 %s: tooltip" % state, note.tooltip_text == tooltip, note.tooltip_text)

func sn_open(level: String) -> void:
	EditorInterface.open_scene_from_path(DIR + level)
	await frames(30)

# Product of the modulate alpha from the visible tiles up to the dock.
func sn_tiles_alpha() -> float:
	var alpha := 1.0
	var item: Node = find_class(EditorInterface.get_base_control(), "TileAtlasView").filter(func(c: Control) -> bool: return c.is_visible_in_tree()).front()
	while item is Control:
		alpha *= item.modulate.a
		item = item.get_parent()
	return alpha

# The link button of the field Shared Cells in the inspector.
func sn_link() -> Button:
	for picker in find_class(EditorInterface.get_inspector(), "EditorTileMapCellsPicker"):
		for child in picker.get_children():
			if child is Button and child.is_visible_in_tree() and "Left-click to make it unique." in child.tooltip_text:
				return child
	return null

# A click that cannot paint: the layer stays selected, and the note still says why.
func sn_stays(walls: TileMapLayer, what: String) -> void:
	await frames(5)
	var selected := EditorInterface.get_selection().get_selected_nodes()
	check("1765 %s keeps the layer selected" % what, selected == [walls], selected)
	sn_check("after " + what, "Cells belong to base_level.tscn", "Painting is off, it would not be saved here.\nOpen base_level.tscn, or make Shared Cells unique in the inspector.")

# A click that the 2D editor gets: the layer is deselected, and the note is gone.
func sn_deselects(what: String) -> void:
	await frames(5)
	var selected := EditorInterface.get_selection().get_selected_nodes()
	check("1765 %s deselects the layer" % what, selected.is_empty(), selected)
	check("1765 %s: the note is gone" % what, not sn_find("SharedCellsNote").is_visible_in_tree())

func sn_view() -> Transform2D:
	return EditorInterface.get_editor_viewport_2d().global_canvas_transform

func sn_space(pressed: bool) -> void:
	var key := InputEventKey.new()
	key.keycode = KEY_SPACE
	key.physical_keycode = KEY_SPACE
	key.pressed = pressed
	Input.parse_input_event(key)
	await frames(3)

# Every other input on the blocked layer does what it did before.
func sn_other_input(walls: TileMapLayer) -> void:
	var empty := Vector2i(5, 3)
	await click_at(center_of(button_named("Move Mode")))
	await click_at(cell_pos(walls, empty))
	# The Move tool takes the press itself, so a click never deselects. A drag moves the layer: the 2D editor gets the input.
	var before := walls.tile_map_data
	await sn_stays(walls, "a click with the Move tool")
	check("1765 a click with the Move tool moves nothing", walls.position == Vector2.ZERO, walls.position)
	var start := cell_pos(walls, empty)
	await drag(start, start + Vector2(60, 40))
	check("1765 a drag with the Move tool moves the layer", walls.position != Vector2.ZERO, walls.position)
	await sn_stays(walls, "a drag with the Move tool")
	check("1765 the Move tool paints nothing", walls.tile_map_data == before, walls.get_used_cells())
	await sn_undo(walls)
	check("1765 undo moves the layer back", walls.position == Vector2.ZERO, walls.position)
	await click_at(center_of(button_named("Select Mode")))

	var ground := sn_layer("Floor")
	await sn_select(ground)
	await click_at(center_of(button_named("Selection Tool")))
	await sn_select(walls)
	await click_at(cell_pos(walls, empty))
	await sn_deselects("a click with the Selection Tool")

	# A layer with own cells still paints, one cell, and stays selected.
	await sn_select(ground)
	await click_at(center_of(button_named("Paint Tool")))
	var tile: Control = null
	for item: Control in visible_class("TileAtlasView").find_children("*", "Control", true, false):
		if item.is_visible_in_tree() and item.size == Vector2(16, 16):
			tile = item
	check("1765 the tile is in the atlas", tile != null)
	if tile:
		await click_at(center_of(tile))
	var cells := ground.get_used_cells().size()
	await click_at(cell_pos(ground, empty))
	check("1765 own cells: a click paints one cell", ground.get_used_cells().size() == cells + 1 and ground.get_cell_source_id(empty) == 0, ground.get_used_cells())
	check("1765 own cells: the layer stays selected", EditorInterface.get_selection().get_selected_nodes() == [ground], EditorInterface.get_selection().get_selected_nodes())
	await sn_undo(ground)

	# Pan and zoom, each forth and back.
	await sn_select(walls)
	var from := cell_pos(walls, empty)
	var to := from + Vector2(60, 40)
	var view := sn_view()
	await drag(from, to, MOUSE_BUTTON_MIDDLE)
	check("1765 the middle button pans", sn_view().origin != view.origin, sn_view())
	await sn_stays(walls, "the middle button")
	await drag(to, from, MOUSE_BUTTON_MIDDLE)
	view = sn_view()
	await sn_space(true)
	await drag(from, to)
	await sn_space(false)
	check("1765 Space and drag pans", sn_view().origin != view.origin, sn_view())
	await sn_stays(walls, "Space and drag")
	await sn_space(true)
	await drag(to, from)
	await sn_space(false)
	view = sn_view()
	await click_at(from, MOUSE_BUTTON_WHEEL_UP)
	await frames(20) # The zoom may be animated.
	check("1765 the wheel zooms", sn_view().get_scale() != view.get_scale(), sn_view())
	await sn_stays(walls, "the wheel")
	await click_at(from, MOUSE_BUTTON_WHEEL_DOWN)
	await frames(20)

	await click_at(cell_pos(walls, empty), MOUSE_BUTTON_RIGHT)
	await frames(5)
	var menus := visible_class("CanvasItemEditor").get_children().filter(func(c: Node) -> bool: return c is PopupMenu and c.visible)
	check("1765 the right button opens the menu of the 2D editor", menus.size() == 1, menus)
	for menu: PopupMenu in menus:
		menu.hide()
	await sn_select(walls)

# Patterns and Terrains while painting is blocked: grey, and neither the list nor the 2D view takes a click.
func sn_blocked_tab(walls: TileMapLayer, title: String, list_class: String, picture: String) -> void:
	var editor := visible_class("TileMapLayerEditor")
	var bar: TabBar = find_class(editor, "TabBar").front()
	var tab := range(bar.tab_count).filter(func(i: int) -> bool: return bar.get_tab_title(i) == title).front() as int
	await click_at(bar.get_global_transform_with_canvas() * bar.get_tab_rect(tab).get_center())
	check("1765 %s: the tab opens" % title, bar.current_tab == tab, bar.current_tab)
	await frames(20) # The preview of the pattern.
	var list: Control = find_class(editor, list_class).filter(func(c: Control) -> bool: return c.is_visible_in_tree()).front()
	var alpha := 1.0
	var item: Node = list
	while item is Control:
		alpha *= item.modulate.a
		item = item.get_parent()
	check("1765 %s: grey" % title, alpha < 1.0, alpha)
	check("1765 %s: the note stays" % title, sn_find("SharedCellsNote").is_visible_in_tree())
	await shot(picture)
	var before := walls.tile_map_data
	if list is ItemList:
		await click_at(list.get_global_transform_with_canvas() * (list as ItemList).get_item_rect(0).get_center())
		check("1765 %s: nothing can be chosen" % title, (list as ItemList).get_selected_items().is_empty())
	await sn_click(walls, Vector2i(5, 3))
	check("1765 %s: a click paints nothing" % title, walls.tile_map_data == before, walls.get_used_cells())
	await sn_stays(walls, "a click in the tab " + title)

# A real click in the middle of a cell.
func sn_click(layer: TileMapLayer, cell: Vector2i) -> void:
	var view: Control = find_class(EditorInterface.get_base_control(), "CanvasItemEditorViewport").front()
	var canvas := EditorInterface.get_editor_viewport_2d().global_canvas_transform * layer.get_global_transform()
	var pos := view.get_global_rect().position + canvas * layer.map_to_local(cell)
	check("1765 cell %s is in view" % cell, view.get_global_rect().has_point(pos), pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	await frames(3)
	for pressed: bool in [true, false]:
		var button := InputEventMouseButton.new()
		button.button_index = MOUSE_BUTTON_LEFT
		button.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
		button.pressed = pressed
		button.position = pos
		button.global_position = pos
		Input.parse_input_event(button)
		await frames(3)

func sn_key(redo: bool) -> void:
	for pressed: bool in [true, false]:
		var k := InputEventKey.new()
		k.keycode = KEY_Z
		k.physical_keycode = KEY_Z
		k.ctrl_pressed = true
		k.shift_pressed = redo
		k.pressed = pressed
		Input.parse_input_event(k)
		await frames(2)
	await frames(10)

func sn_undo(_node: Node, redo := false) -> void:
	await sn_key(redo)

func pt_1765() -> void:
	# A TileSet with one tile.
	var image := Image.create(16, 16, false, Image.FORMAT_RGBA8)
	image.fill(Color.ORANGE)
	var source := TileSetAtlasSource.new()
	source.texture = ImageTexture.create_from_image(image)
	source.texture_region_size = Vector2i(16, 16)
	source.create_tile(Vector2i.ZERO)
	var tile_set := TileSet.new()
	tile_set.add_source(source, 0)
	# One pattern and one terrain, or their tabs would be empty.
	var pattern := TileMapPattern.new()
	# The last argument is needed: its default is -1, that is no tile, and such a pattern has no preview (#2802).
	pattern.set_cell(Vector2i(0, 0), 0, Vector2i.ZERO, 0)
	pattern.set_cell(Vector2i(1, 0), 0, Vector2i.ZERO, 0)
	tile_set.add_pattern(pattern)
	tile_set.add_terrain_set()
	tile_set.add_terrain(0)
	tile_set.set_terrain_name(0, 0, "Bricks")
	tile_set.set_terrain_color(0, 0, Color.ORANGE)
	source.get_tile_data(Vector2i.ZERO, 0).terrain_set = 0
	source.get_tile_data(Vector2i.ZERO, 0).terrain = 0
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(DIR))
	ResourceSaver.save(tile_set, DIR + "dungeon.tres")

	var level := Node2D.new()
	level.name = "Level"
	for node_name: String in ["Floor", "WallShadow", "Walls"]:
		var layer := TileMapLayer.new()
		layer.name = node_name
		layer.tile_set = load(DIR + "dungeon.tres")
		layer.set_cell(Vector2i(2, 2), 0, Vector2i.ZERO)
		level.add_child(layer)
		layer.owner = level
	var cells: TileMapCells = level.get_node("Walls").copy_cells()
	level.get_node("Walls").shared_cells = cells
	level.get_node("WallShadow").shared_cells = cells
	var scene := PackedScene.new()
	scene.pack(level)
	ResourceSaver.save(scene, DIR + "base_level.tscn")
	level.free()
	write(DIR + "ice_level.tscn", "[gd_scene format=3]\n\n[ext_resource type=\"PackedScene\" path=\"%sbase_level.tscn\" id=\"1\"]\n\n[node name=\"Level\" instance=ExtResource(\"1\")]\n" % DIR)
	await rescan()

	# 1 and 2: own cells, shared by 2 layers.
	await sn_open("base_level.tscn")
	await sn_select(sn_layer("Floor"))
	sn_check("own cells", "")
	await shot("1_own_cells")
	await sn_select(sn_layer("Walls"))
	var two := "Painting here changes every layer with these cells:\nWallShadow (dungeon.tres)\nWalls (dungeon.tres)"
	sn_check("shared", "Shared by 2 layers", two)
	var note := sn_find("SharedCellsNote")
	var selector := find_class(EditorInterface.get_base_control(), "TileMapLayerEditor").front().find_children("*", "OptionButton", true, false).filter(func(b: OptionButton) -> bool: return b.tooltip_text == "TileMap Layers").front() as OptionButton
	check("1765 the note is left of the layer list", note.get_index() + 1 == selector.get_parent().get_index())
	await shot("2_shared")
	await shot_tooltip(note, "2_shared_tooltip")
	var link := sn_link()
	check("1765 link button: used in 2 places", link != null and link.tooltip_text == "This TileMapCells is used in 2 places.\nLeft-click to make it unique.", link.tooltip_text if link else "")
	if link:
		await shot_tooltip(link, "2_link_tooltip")

	# Always up to date: end the sharing in the other layer, undo, rename.
	var shadow := sn_layer("WallShadow")
	var undo := EditorInterface.get_editor_undo_redo()
	undo.create_action("1765 clear", UndoRedo.MERGE_DISABLE, shadow)
	undo.add_do_property(shadow, "shared_cells", null)
	undo.add_undo_property(shadow, "shared_cells", shadow.shared_cells)
	undo.commit_action()
	await frames(10)
	sn_check("one layer alone", "")
	await sn_undo(shadow)
	sn_check("undo", "Shared by 2 layers", two)
	shadow.name = "Shade"
	await frames(10)
	sn_check("renamed", "Shared by 2 layers", two.replace("WallShadow", "Shade"))
	shadow.name = "WallShadow"
	var copy := sn_layer("Walls").duplicate() as TileMapLayer
	copy.name = "Minimap"
	EditorInterface.get_edited_scene_root().add_child(copy)
	copy.owner = EditorInterface.get_edited_scene_root()
	await frames(10)
	sn_check("a third layer", "Shared by 3 layers", two + "\nMinimap (dungeon.tres)")
	copy.free()
	await frames(10)
	sn_check("removed again", "Shared by 2 layers", two)

	check("1765 the tiles are not grey", sn_tiles_alpha() == 1.0, sn_tiles_alpha())

	# 4: the level inherits.
	EditorInterface.save_scene()
	await sn_open("ice_level.tscn")
	var walls := sn_layer("Walls")
	await sn_select(walls)
	sn_check("another scene", "Cells belong to base_level.tscn", "Painting is off, it would not be saved here.\nOpen base_level.tscn, or make Shared Cells unique in the inspector.")
	check("1765 the tiles are grey", sn_tiles_alpha() < 1.0, sn_tiles_alpha())
	await shot("4_another_scene")
	await shot_tooltip(sn_find("SharedCellsNote"), "4_another_scene_tooltip")
	var before := walls.tile_map_data
	await sn_click(walls, Vector2i(5, 3))
	check("1765 REQ-16 a click paints nothing", walls.tile_map_data == before, walls.get_used_cells())
	check("1765 REQ-16 the layer did not move", walls.position == Vector2.ZERO, walls.position)
	await sn_stays(walls, "a blocked click")
	check("1765 the tiles are still grey", sn_tiles_alpha() < 1.0, sn_tiles_alpha())
	await shot("4c_after_blocked_click")
	await click_at(cell_pos(walls, Vector2i(2, 2)))
	await sn_stays(walls, "a click on a painted cell")
	await click_at(cell_pos(walls, Vector2i(5, 3)), MOUSE_BUTTON_LEFT, false, true)
	await sn_stays(walls, "a double click")
	await click_at(cell_pos(walls, Vector2i(5, 3)), MOUSE_BUTTON_LEFT, true)
	await sn_stays(walls, "Shift and click")
	check("1765 REQ-16 none of these clicks paints", walls.tile_map_data == before, walls.get_used_cells())
	await sn_blocked_tab(walls, "Patterns", "ItemList", "4d_blocked_patterns")
	await sn_blocked_tab(walls, "Terrains", "Tree", "4e_blocked_terrains")
	var tabs: TabBar = find_class(visible_class("TileMapLayerEditor"), "TabBar").front()
	await click_at(tabs.get_global_transform_with_canvas() * tabs.get_tab_rect(0).get_center())
	check("1765 back to the tab Tiles", tabs.current_tab == 0)
	await sn_other_input(walls)

	# After Make Unique the cells belong to this level.
	undo.create_action("1765 make unique", UndoRedo.MERGE_DISABLE, walls)
	undo.add_do_property(walls, "shared_cells", walls.copy_cells())
	undo.add_undo_property(walls, "shared_cells", walls.shared_cells)
	undo.commit_action()
	await frames(10)
	sn_check("unique", "")
	check("1765 the tiles are back", sn_tiles_alpha() == 1.0, sn_tiles_alpha())
	await shot("4b_unique")
	await sn_undo(walls)
	check("1765 undo blocks again", sn_find("SharedCellsNote").is_visible_in_tree())
	await sn_undo(walls, true)

	# 3: cells in their own file, one layer.
	ResourceSaver.save(walls.copy_cells(), DIR + "walls.tres")
	await rescan()
	walls.shared_cells = load(DIR + "walls.tres")
	await frames(10)
	sn_check("own file", "Shared file walls.tres", "Painting here changes every scene that uses\n%swalls.tres." % DIR)
	await shot("3_own_file")
	await shot_tooltip(sn_find("SharedCellsNote"), "3_own_file_tooltip")

	EditorInterface.save_scene()
	EditorInterface.close_scene()
	EditorInterface.close_scene()
	await frames(10)
	for file in DirAccess.get_files_at(DIR):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(DIR + file))
	DirAccess.remove_absolute(ProjectSettings.globalize_path(DIR))
