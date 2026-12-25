@tool
extends "res://addons/playtest/plugin.gd"
# #786: the 2D view of the MOCKUP: before, three walls painted, and after Make Unique. Real strokes of the mouse. Never run yet.

const Level := preload("level.gd")
const DIR := "res://pt786view/"

var walls: TileMapLayer
var shadow: TileMapLayer

func vw_all(layer: TileMapLayer, row: Array[Vector2i]) -> bool:
	return row.all(func(cell: Vector2i) -> bool: return layer.get_cell_source_id(cell) == 0)

func vw_any(layer: TileMapLayer, row: Array[Vector2i]) -> bool:
	return row.any(func(cell: Vector2i) -> bool: return layer.get_cell_source_id(cell) != -1)

func vw_stroke(row: Array[Vector2i]) -> void:
	var steps := ur_of(walls).get_history_count()
	await drag(cell_pos(walls, row.front()), cell_pos(walls, row.back()))
	await frames(5)
	check("786 view: three walls painted", vw_all(walls, row), row)
	check("786 view: one stroke, one step", ur_of(walls).get_history_count() == steps + 1, ur_of(walls).get_history_count() - steps)

func pt_786_view() -> void:
	Level.save(DIR)
	await rescan()
	EditorInterface.open_scene_from_path(DIR + "level.tscn")
	await frames(30)
	walls = EditorInterface.get_edited_scene_root().get_node("Walls")
	shadow = EditorInterface.get_edited_scene_root().get_node("WallShadow")
	await select(walls)
	# Without them the shadow is dimmed, and lines lie on the tiles.
	for text: String in ["Highlight Selected TileMap Layer", "Toggle grid visibility."]:
		var toggle := button_named(text)
		if toggle.button_pressed:
			await click_at(center_of(toggle))
		check("786 view: off: " + text, not toggle.button_pressed)
	check("786 view: the two layers share", walls.shared_cells != null and walls.shared_cells == shadow.shared_cells)

	# Choose the paint tool and the brick in the atlas.
	await click_at(center_of(button_named("Paint Tool")))
	var tile: Control = null
	for item: Control in visible_class("TileAtlasView").find_children("*", "Control", true, false):
		if item.is_visible_in_tree() and item.size == Vector2(Level.TILE, Level.TILE):
			tile = item
	check("786 view: the brick is in the atlas", tile != null)
	if tile:
		await click_at(center_of(tile))
	await shot("1_before")

	var first: Array[Vector2i] = [Vector2i(10, 2), Vector2i(11, 2), Vector2i(12, 2)]
	await vw_stroke(first)
	check("786 view: the shadow follows", vw_all(shadow, first))
	await shot("2_painted")

	# The link button of the Shared Cells field makes the cells unique.
	var link: Button = null
	for picker in find_class(EditorInterface.get_inspector(), "EditorTileMapCellsPicker"):
		for child in picker.get_children():
			if child is Button and child.visible and "Left-click to make it unique." in child.tooltip_text:
				link = child
	check("786 view: link button", link != null)
	if link:
		await click_at(center_of(link))
		await frames(10)
	check("786 view: unique", walls.shared_cells != shadow.shared_cells)
	check("786 view: the walls painted before keep their shadow", vw_all(walls, first) and vw_all(shadow, first))
	var second: Array[Vector2i] = [Vector2i(3, 8), Vector2i(4, 8), Vector2i(5, 8)]
	await vw_stroke(second)
	check("786 view: new walls get no shadow", not vw_any(shadow, second))
	await shot("3_after_make_unique")

	EditorInterface.save_scene()
	EditorInterface.close_scene()
	await frames(10)
	remove_dir(DIR)
