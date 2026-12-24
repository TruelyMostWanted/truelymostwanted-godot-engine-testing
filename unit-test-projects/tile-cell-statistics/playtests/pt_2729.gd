@tool
extends "res://addons/playtest/section.gd"
# #2729: the section "Cell Statistics" with the level of the requirements.

const HOUSE := "res://scenes/house.tscn"
const PICTURE_ROWS: PackedStringArray = [
	"forest.png (ID: 0) | 900 | 72.0 %", "-  | 500 | 40.0 %", "-  | 300 | 24.0 %", "-  | 100 | 8.0 %",
	"walls.png (ID: 1) | 350 | 28.0 %", "-  | 350 | 28.0 %",
]
const NAME_ROWS: PackedStringArray = [
	"forest.png (ID: 0) | 900 | 72.0 %", "- (0, 0) | 500 | 40.0 %", "- (1, 0) | 300 | 24.0 %", "- (2, 0) | 100 | 8.0 %",
	"walls.png (ID: 1) | 350 | 28.0 %", "- (0, 0) | 350 | 28.0 %",
]
const NUMBER_ROWS: PackedStringArray = [
	"Source 0 | 900 | 72.0 %", "- (0, 0) | 500 | 40.0 %", "- (1, 0) | 300 | 24.0 %", "- (2, 0) | 100 | 8.0 %",
	"Source 1 | 350 | 28.0 %", "- (0, 0) | 350 | 28.0 %",
]

func st_values(title: String) -> void:
	expect_value("REQ-1: cells, %s" % title, "Cells", "1,250")
	expect_value("REQ-1: smallest coords, %s" % title, "Smallest Coords", "(0, 0)")
	expect_value("REQ-1: largest coords, %s" % title, "Largest Coords", "(49, 29)")
	expect_value("REQ-1: filled, %s" % title, "Filled", "83.3 % of 50 x 30")
	expect_value("REQ-2: path exits, %s" % title, "Path Exits", "12 cells")

func st_hashes() -> Array:
	return [FileAccess.get_md5(LEVEL), FileAccess.get_md5(CELLS)]

func st_save(cells: TileMapCells) -> void:
	EditorInterface.save_scene()
	ResourceSaver.save(cells, CELLS)
	await frames(10)

# A scene with a picture, saved by the editor, which makes its preview.
func st_make_house() -> PackedScene:
	write(HOUSE, """[gd_scene load_steps=2 format=3]

[ext_resource type="Texture2D" path="res://resources/forest.png" id="1"]

[node name="House" type="Sprite2D"]
texture_filter = 1
scale = Vector2(8, 8)
texture = ExtResource("1")
""")
	await rescan()
	EditorInterface.set_main_screen_editor("2D")
	var sprite: Sprite2D = await open_scene(HOUSE)
	# The editor saves the middle of the 2D view as the picture of the scene.
	var view := EditorInterface.get_editor_viewport_2d()
	sprite.position = view.global_canvas_transform.affine_inverse() * (Vector2(view.size) / 2)
	await frames(10)
	EditorInterface.save_scene()
	await wait(1.0)
	EditorInterface.close_scene()
	await frames(10)
	return load(HOUSE)

func pt_2729() -> void:
	var house := await st_make_house()
	var own := await open_scene(OWN_CELLS)
	await select(own.get_node("Ground"))
	await wait(0.7)
	st_values("own cells")
	expect_rows("REQ-3, REQ-4: rows, own cells", PICTURE_ROWS)
	await shot("1_own_cells")
	EditorInterface.close_scene()
	await frames(10)

	# The first two saves write the files as this editor writes them, the second one adds the uid of new files.
	# No statistics were shown for this level yet.
	var level := await open_scene(LEVEL)
	var ground: TileMapLayer = level.get_node("Ground")
	var cells := ground.shared_cells
	await st_save(cells)
	await st_save(cells)
	var before := st_hashes()

	await select(ground)
	await wait(0.7)
	st_values("shared cells")
	expect_rows("REQ-3, REQ-4, REQ-5: pictures are the default", PICTURE_ROWS)
	var editable := false
	for group in list().get_root().get_children():
		for item: TreeItem in [group] + group.get_children():
			for column in 3:
				editable = editable or item.is_editable(column)
	check("REQ-8: no cell of the list can be edited", not editable)
	# The popup menu and the list have their own hidden fields.
	var fields := (find_class(section(), "LineEdit") + find_class(section(), "SpinBox")).filter(func(c: Control) -> bool: return c.is_visible_in_tree())
	check("REQ-8: no field to type in", fields.is_empty(), fields)
	await shot("2_pictures")
	inspector_slot().custom_minimum_size.x = 430 * EditorInterface.get_editor_scale() # As in the mockup.
	await frames(10)
	await shot("2_pictures_wide")
	await click_control(button_named("Show tiles as names"))
	await frames(5)
	await shot("3_names_wide")
	await click_control(button_named("Show tiles as pictures"))
	inspector_slot().custom_minimum_size.x = 0
	await frames(10)

	await click_control(button_named("Show tiles as names"))
	await frames(5)
	expect_rows("REQ-5: names", NAME_ROWS)
	await shot("3_names")
	await click_control(button_named("Show tiles as pictures"))
	await frames(5)
	expect_rows("REQ-5: pictures again", PICTURE_ROWS)
	section().fold()
	await frames(5)
	await shot("4_folded")
	section().expand()
	await wait(0.7)

	# A click on a row selects cells, which is an undo step and no change.
	var water := list().get_root().get_child(0).get_child(2)
	check("REQ-18: tooltip in a layer", water.get_tooltip_text(0) == "forest.png (ID: 0), tile (2, 0)\n100 cells, 8.0 %\nClick to select these cells in the map.", water.get_tooltip_text(0))
	await click_row(water)
	check("REQ-15: the Selection tool is on", button_named("Selection Tool").button_pressed)
	await shot("5_water_selected")

	# The cells file alone.
	EditorInterface.edit_resource(cells)
	await wait(0.7)
	st_values("cells file")
	expect_rows("REQ-9: rows, cells file", PICTURE_ROWS)
	expect_value("REQ-9: Shown With", "Shown With", "forest.tres (Ground, GroundShadow)")
	water = list().get_root().get_child(0).get_child(2)
	check("REQ-17: the tooltip offers no click", water.get_tooltip_text(0) == "forest.png (ID: 0), tile (2, 0)\n100 cells, 8.0 %", water.get_tooltip_text(0))
	await shot("6_cells_file")
	var shown_with: OptionButton = find_class(section(), "OptionButton").front()
	check("REQ-10: one entry per TileSet", shown_with.item_count == 2 and shown_with.get_item_text(1) == "winter.tres (GroundWinter)", shown_with.item_count)
	shown_with.select(1)
	shown_with.item_selected.emit(1)
	await wait(0.7)
	check("REQ-10: names of the other TileSet", rows()[0] == "winter.png (ID: 0) | 900 | 72.0 %" and rows()[4] == "walls_snow.png (ID: 1) | 350 | 28.0 %", rows())
	st_values("other TileSet")
	await shot("7_winter")

	await st_save(cells)
	check("REQ-7: the scene and the cells file have the same bytes", st_hashes() == before, [before, st_hashes()])

	# From here on the level changes.
	await select(ground)
	await wait(0.7)
	var undo_redo := EditorInterface.get_editor_undo_redo()
	undo_redo.create_action("Paint 10 grass cells", UndoRedo.MERGE_DISABLE, ground)
	for x in range(23, 33):
		undo_redo.add_do_method(ground, "set_cell", Vector2i(x, 17), 0, Vector2i(0, 0))
		undo_redo.add_undo_method(ground, "erase_cell", Vector2i(x, 17))
	undo_redo.commit_action()
	await wait(0.6)
	expect_value("REQ-14: cells after painting", "Cells", "1,260")
	check("REQ-14: grass after painting", rows()[1] == "-  | 510 | 40.5 %", rows()[1])
	ur_of(ground).undo()
	await wait(0.6)
	expect_value("REQ-14: cells after undo", "Cells", "1,250")
	check("REQ-14: grass after undo", rows()[1] == "-  | 500 | 40.0 %", rows()[1])
	var forest: TileSet = ground.tile_set
	forest.get_source(0).resource_name = "Woods"
	await wait(0.6)
	check("REQ-14: new name of the source", rows()[0] == "Woods (ID: 0) | 900 | 72.0 %", rows()[0])
	forest.get_source(0).resource_name = ""
	await wait(0.6)

	await click_row(list().get_root().get_child(0).get_child(2))
	await press_key(KEY_DELETE)
	await wait(0.7)
	expect_value("REQ-15: Delete removes the 100 water cells", "Cells", "1,150")
	check("REQ-15: no water is left", rows()[3] == "walls.png (ID: 1) | 350 | 30.4 %", rows())
	ur_of(ground).undo()
	await wait(0.7)
	expect_value("REQ-15: one undo brings them back", "Cells", "1,250")
	await click_row(list().get_root().get_child(0))
	await press_key(KEY_DELETE)
	await wait(0.7)
	expect_value("REQ-15: the source row selects 900 cells", "Cells", "350")
	ur_of(ground).undo()
	await wait(0.7)

	(forest.get_source(0) as TileSetAtlasSource).remove_tile(Vector2i(2, 0))
	await wait(0.7)
	expect_rows("REQ-12: missing tiles stand first", [
		"Not in forest.tres | 100 | 8.0 %", "- Source 0, (2, 0) | 100 | 8.0 %",
		"forest.png (ID: 0) | 800 | 64.0 %", "-  | 500 | 40.0 %", "-  | 300 | 24.0 %",
		"walls.png (ID: 1) | 350 | 28.0 %", "-  | 350 | 28.0 %",
	])
	await shot("8_missing")
	await click_row(list().get_root().get_child(0).get_child(0))
	await press_key(KEY_DELETE)
	await wait(0.7)
	expect_value("REQ-16: the row of a missing tile selects its cells", "Cells", "1,150")
	ur_of(ground).undo()
	await wait(0.7)

	# Keyboard: the arrows move through the rows, Enter does what a click does.
	list().grab_focus()
	list().set_selected(list().get_root().get_child(0), 0)
	await press_key(KEY_DOWN)
	check("REQ-21: Down goes to the next row", list().get_selected() == list().get_root().get_child(0).get_child(0))
	await press_key(KEY_ENTER)
	await press_key(KEY_DELETE)
	await wait(0.7)
	expect_value("REQ-21: Enter selects the cells of the row", "Cells", "1,150")
	ur_of(ground).undo()
	await wait(0.7)
	check("REQ-21: Tab reaches the switch, Shown With and the list", [button_named("Show tiles as pictures"), button_named("Show tiles as names"), list()].all(func(c: Control) -> bool: return c.focus_mode == Control.FOCUS_ALL))

	var empty := TileMapLayer.new()
	empty.name = "Empty"
	empty.tile_set = forest
	level.add_child(empty)
	empty.owner = level
	await select(empty)
	await wait(0.7)
	expect_value("REQ-13: no cells", "Cells", "0")
	check("REQ-13: only the line", hint() == "No painted cells." and value("Filled") == "" and not list().is_visible_in_tree(), hint())
	await shot("9_empty")

	var many := TileSetAtlasSource.new()
	var colors := Image.create(214 * 16, 16, false, Image.FORMAT_RGBA8)
	for x in 214:
		colors.fill_rect(Rect2i(x * 16, 0, 16, 16), Color.from_hsv(x / 214.0, 0.6, 0.8))
	many.texture = ImageTexture.create_from_image(colors)
	many.texture_region_size = Vector2i(16, 16)
	var many_set := TileSet.new()
	many_set.add_source(many, 0)
	for x in 214:
		many.create_tile(Vector2i(x, 0))
		empty.set_cell(Vector2i(x, 0), 0, Vector2i(x, 0))
	empty.tile_set = many_set
	await wait(0.7)
	check("REQ-19: 214 tiles", list().get_root().get_child(0).get_child_count() == 214)
	var twelfth := list().get_root().get_child(0).get_child(10)
	var end := list().get_item_area_rect(twelfth).end.y + list().get_theme_stylebox("panel").get_margin(SIDE_BOTTOM)
	check("REQ-19: the list is 12 rows high", absf(list().size.y - end) < 8.0, [list().size.y, end])
	await shot("10_many_tiles")

	await select(empty)
	EditorInterface.get_selection().add_node(ground)
	await wait(0.7)
	var edited := EditorInterface.get_inspector().get_edited_object()
	check("REQ-24: the inspector edits both layers", edited != null and edited.get_class() == "MultiNodeEdit", edited)
	check("REQ-24: no section for several layers", section() == null)

	# A scene tile. The second selection finds the preview that the first one asked for.
	var houses := TileMapLayer.new()
	houses.name = "Houses"
	houses.tile_set = TileSet.new()
	var scenes := TileSetScenesCollectionSource.new()
	houses.tile_set.add_source(scenes, 0)
	scenes.create_scene_tile(house, 1)
	level.add_child(houses)
	houses.owner = level
	for x in 3:
		houses.set_cell(Vector2i(x, 0), 0, Vector2i.ZERO, 1)
	for i in 2:
		await select(houses)
		await wait(1.5)
		expect_rows("REQ-4: a scene tile, selection %d" % (i + 1), ["Scene Collection Source (ID: 0) | 3 | 100.0 %", "-  | 3 | 100.0 %"])
		await shot("11_scene_tile_%d" % (i + 1))
		await select(ground)
		await wait(0.7)
	await select(houses)
	await wait(0.7)
	await click_control(button_named("Show tiles as names"))
	await frames(5)
	expect_rows("REQ-5: a scene tile has the name of its scene", ["Scene Collection Source (ID: 0) | 3 | 100.0 %", "- house.tscn | 3 | 100.0 %"])
	await click_control(button_named("Show tiles as pictures"))
	await frames(5)
	await select(ground)
	level.remove_child(houses)
	houses.free()
	level.remove_child(empty)
	empty.free()

	# No open scene shows the cells.
	EditorInterface.close_scene()
	await frames(20)
	EditorInterface.edit_resource(load(CELLS))
	await wait(0.7)
	st_values("no open scene")
	expect_rows("REQ-11: numbers only", NUMBER_ROWS)
	check("REQ-11: the hint", hint() == "No open scene shows these cells. Open one to see pictures and names.", hint())
	check("REQ-11: the switch is off", button_named("Show tiles as names").disabled and button_named("Show tiles as pictures").disabled)
	await shot("12_no_open_scene")

	# For pt_2729_restart: the TileSet has the tile of REQ-12 again, saving the scene writes it too.
	(forest.get_source(0) as TileSetAtlasSource).create_tile(Vector2i(2, 0))

	# For pt_2729_restart: names and folded. Closing the editor writes the project metadata.
	level = await open_scene(OWN_CELLS)
	await select(level.get_node("Ground"))
	await wait(0.7)
	await click_control(button_named("Show tiles as names"))
	section().fold()
	await frames(5)
	EditorInterface.save_scene()
	await frames(10)
