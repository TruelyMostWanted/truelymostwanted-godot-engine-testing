extends Node
## Minimal example of Tile Cell Statistics: the snippet of the wiki guide.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Tile-Cell-Statistics
## Select Ground in the editor: the section "Cell Statistics" in the inspector shows the same numbers.

@onready var ground: TileMapLayer = $Ground


func _ready() -> void:
	# Count in a game
	var counts := count_tiles(ground.shared_cells)
	for key: Array in counts:
		print("Source %d, tile %s: %d cells" % [key[0], key[1], counts[key]])
	get_tree().quit()


func count_tiles(cells: TileMapCells) -> Dictionary:
	var counts := {}
	for coords in cells.get_used_cells():
		var key := [cells.get_cell_source_id(coords), cells.get_cell_atlas_coords(coords)]
		counts[key] = counts.get(key, 0) + 1
	return counts # { [0, Vector2i(0, 0)]: 500, [0, Vector2i(1, 0)]: 300, ... }
