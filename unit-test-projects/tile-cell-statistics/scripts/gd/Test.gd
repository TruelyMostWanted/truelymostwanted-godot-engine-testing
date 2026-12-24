extends FeatureTest
## Test of Tile Cell Statistics. The section is a part of the editor and has no functions for scripts, so this checks the level
## of the requirements with the snippet of the guide. The section itself: playtests/run.sh. Same tests as scripts/cs/Test.cs.

const FOREST := 0
const WALLS := 1


func _run_tests() -> void:
	_test_level("shared cells", load("res://scenes/level.tscn"))
	_test_level("own cells", load("res://scenes/level_own_cells.tscn"))


func _test_level(title: String, scene: PackedScene) -> void:
	var level := scene.instantiate()
	var ground: TileMapLayer = level.get_node("Ground")
	var cells := ground.copy_cells()
	expect_equal(cells.get_used_cells().size(), 1250, "REQ-1: cells, %s" % title)
	expect_equal(cells.get_used_rect(), Rect2i(0, 0, 50, 30), "REQ-1: smallest and largest coords, %s" % title)
	expect_equal(cells.path_graph_neighbors.size(), 12, "REQ-2: cells with path exits, %s" % title)

	var counts := count_tiles(cells)
	expect_equal(counts.size(), 4, "REQ-4: different tiles, %s" % title)
	expect_equal(counts.get([FOREST, Vector2i(0, 0)]), 500, "REQ-4: grass, %s" % title)
	expect_equal(counts.get([FOREST, Vector2i(1, 0)]), 300, "REQ-4: trees, %s" % title)
	expect_equal(counts.get([FOREST, Vector2i(2, 0)]), 100, "REQ-4: water, %s" % title)
	expect_equal(counts.get([WALLS, Vector2i(0, 0)]), 350, "REQ-4: walls, %s" % title)
	level.free()


## The snippet of the guide.
func count_tiles(cells: TileMapCells) -> Dictionary:
	var counts := {}
	for coords in cells.get_used_cells():
		var key := [cells.get_cell_source_id(coords), cells.get_cell_atlas_coords(coords)]
		counts[key] = counts.get(key, 0) + 1
	return counts
