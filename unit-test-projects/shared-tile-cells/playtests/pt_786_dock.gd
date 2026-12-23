@tool
extends "res://addons/playtest/plugin.gd"
# #786: the note with a long file name while the TileMap dock is in a vertical slot, and back at the bottom. Never run yet.

const Level := preload("level.gd")
const DIR := "res://pt786dock/"
const FILE := DIR + "walls_of_the_old_northern_dungeon_second_floor_west.tres"
const SIDE := 2 # EditorDock slot LEFT_UR: a column of its own beside the Scene dock.
const BOTTOM := 8

func dk_slot() -> TabContainer:
	return visible_class("TileMapLayerEditor").get_parent()

# The steps of a right click on the tab and a click on a slot, by their signals.
func dk_move(slot: int) -> void:
	var from := dk_slot()
	from.get_tab_bar().tab_rmb_clicked.emit(from.get_tab_idx_from_control(visible_class("TileMapLayerEditor")))
	await frames(3)
	find_class(get_tree().root, "DockSlotGrid").front().emit_signal("slot_clicked", slot)
	await frames(20)
	check("786 dock moved to slot %d" % slot, dk_slot() != from)

func dk_text_width(label: Label) -> float:
	return label.get_theme_font("font").get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1, label.get_theme_font_size("font_size")).x

func dk_note(state: String, whole: bool) -> void:
	var note: Control = visible_class("TileMapLayerEditor").find_child("SharedCellsNote", true, false)
	var label: Label = note.get_node("Text")
	check("786 %s: note" % state, note.is_visible_in_tree() and label.text == "Shared file " + FILE.get_file(), label.text)
	check("786 %s: %s" % [state, "the whole text fits" if whole else "the text is trimmed"], (label.size.x >= floorf(dk_text_width(label))) == whole, [label.size.x, dk_text_width(label)])
	check("786 %s: the note is inside the dock" % state, dk_slot().get_global_rect().encloses(note.get_global_rect()), [dk_slot().get_global_rect(), note.get_global_rect()])
	check("786 %s: tooltip has the full name" % state, note.tooltip_text == "Painting here changes every scene that uses\n%s." % FILE, note.tooltip_text)

func pt_786_dock() -> void:
	Level.save(DIR)
	var cells := TileMapCells.new()
	cells.set_cell(Vector2i(2, 2), 0, Vector2i.ZERO)
	ResourceSaver.save(cells, FILE)
	await rescan()
	EditorInterface.open_scene_from_path(DIR + "level.tscn")
	await frames(30)
	var level := EditorInterface.get_edited_scene_root()
	var walls: TileMapLayer = level.get_node("Walls")
	walls.shared_cells = load(FILE)

	await select(walls)
	dk_note("bottom", true)
	await shot("1_bottom")

	await select(level.get_node("Floor"))
	await dk_move(SIDE)
	var width := dk_slot().size.x
	await shot("2_side_own_cells")
	await select(walls)
	dk_note("side", false)
	check("786 side: the note does not widen the dock", is_equal_approx(dk_slot().size.x, width), [width, dk_slot().size.x])
	await shot("3_side_long_name")

	await dk_move(BOTTOM)
	dk_note("bottom again", true)
	await shot("4_bottom_again")

	EditorInterface.save_scene()
	EditorInterface.close_scene()
	await frames(10)
	remove_dir(DIR)
