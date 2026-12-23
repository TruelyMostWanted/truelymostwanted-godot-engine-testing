extends Node
## Minimal example of Shared Tile Cells: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Shared-Tile-Cells
## Walls, WallShadow and Minimap show the cells of resources/walls.tres. With a window, each step stays for a second.

const WALL := Vector2i(1, 0)
const BOMB := Vector2i(7, 2)

@onready var walls: TileMapLayer = $Walls
@onready var shadow: TileMapLayer = $WallShadow
@onready var minimap: TileMapLayer = $Minimap


func _ready() -> void:
	# 1. Share the cells of a painted layer
	walls.shared_cells = walls.copy_cells()
	shadow.shared_cells = walls.shared_cells
	# 4. Show them in another scene
	minimap.shared_cells = walls.shared_cells
	await show_step("Cells of the shadow and the minimap: %d, %d" % [shadow.get_used_cells().size(), minimap.get_used_cells().size()])

	# 3. Break a wall in the game
	explode(BOMB)
	await show_step("Wall in the minimap after the bomb: %d" % minimap.get_cell_source_id(BOMB))

	# The level starts again: every start gets its own copy of the cells.
	var level: Node = load(scene_file_path).instantiate()
	var new_walls: TileMapLayer = level.get_node("Walls")
	print("Wall after a restart: ", new_walls.get_cell_source_id(BOMB))
	level.free()

	# 5. Give the same walls a winter look
	walls.tile_set = winter_tile_set()
	await show_step("Winter, the cells are still shared: %s" % (walls.shared_cells == shadow.shared_cells))

	# 6. Make one layer differ
	walls.shared_cells = walls.copy_cells() # Make Unique
	walls.erase_cell(Vector2i(7, 4))
	await show_step("Only Walls has the second hole: %d, %d" % [walls.get_cell_source_id(Vector2i(7, 4)), shadow.get_cell_source_id(Vector2i(7, 4))])
	walls.shared_cells = null # stop sharing, the cells stay
	print("Cells of Walls alone: ", walls.get_used_cells().size())

	# 7. Keep the cells in their own file
	ResourceSaver.save(shadow.shared_cells, "user://my_map.tres")
	walls.shared_cells = ResourceLoader.load("user://my_map.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	print("Cells of the saved map: ", walls.get_used_cells().size())

	# 8. Find paths
	var options := TileMapPathGraphOptions.new()
	options.blocked_data_layer = "blocked"
	options.empty_cells_blocked = false # The floor is no part of the walls.
	options.auto_update = true
	var graph := TileMapPathGraph.create(walls, options)
	print("Cells on the path through the hole: ", graph.get_cell_path(Vector2i(3, 3), Vector2i(11, 3)).size())

	# 9. Build a map on a loading screen
	var thread := Thread.new() # The web has no threads: call build_map() directly.
	thread.start(build_map)
	show_map(thread.wait_to_finish())
	await show_step("Cells of the new map: %d" % shadow.get_used_cells().size())
	get_tree().quit()


func show_step(text: String) -> void:
	print(text)
	if DisplayServer.get_name() != "headless":
		await get_tree().create_timer(1.0).timeout


func explode(cell: Vector2i) -> void:
	walls.erase_cell(cell)
	walls.erase_cell(cell + Vector2i.DOWN)
	print("Wall in the shadow after the bomb: ", shadow.get_cell_source_id(cell)) # -1


## The same tiles at the same places, with another color.
func winter_tile_set() -> TileSet:
	var winter: TileSet = walls.tile_set.duplicate(true)
	var atlas := winter.get_source(0) as TileSetAtlasSource
	atlas.get_tile_data(WALL, 0).modulate = Color(3.0, 2.2, 1.4)
	return winter


func build_map() -> TileMapCells: # runs in a thread
	var cells := TileMapCells.new()
	for x: int in 16:
		cells.set_cell(Vector2i(x, 0), 0, WALL)
	return cells


func show_map(cells: TileMapCells) -> void: # runs on the main thread
	walls.shared_cells = cells
	shadow.shared_cells = cells
