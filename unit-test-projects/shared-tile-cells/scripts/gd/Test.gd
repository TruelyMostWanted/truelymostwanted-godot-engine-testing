extends "res://scripts/gd/TestNative.gd"
## Test of Shared Tile Cells (TileMapCells, TileMapLayer.shared_cells, copy_cells()), one function for each requirement.
## Same tests as scripts/cs/Test.cs. The names for C++ are checked in scripts/gd/TestNative.gd.

const GROUND: TileSet = preload("res://resources/ground.tres")
const WALLS_PATH := "res://resources/walls.tres"
const FLOOR := Vector2i(0, 0)
const WALL := Vector2i(1, 0)
const EXITS: Dictionary = { Vector2i(1, 0): 11 }
## The cells of walls.tres: a wall at (0, 0) and at (1, 0).
const WALL_DATA := "PackedByteArray(\"AAAAAAAAAAABAAAAAAABAAAAAAABAAAAAAACAAAAAAABAAAAAAADAAAAAAABAAAAAAAEAAAAAAABAAAAAAAFAAAAAAABAAAAAAA=\")"


## Collects the messages of the errors and warnings, from any thread.
class ErrorCatcher:
	extends Logger
	var messages: PackedStringArray = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		messages.append(code if rationale.is_empty() else rationale) # A warning has its text in code.
		_mutex.unlock()


func _run_tests() -> void:
	_run_native_tests()
	_test_same_cells()
	_test_change_in_the_game()
	await _test_own_properties()
	_test_old_scene()
	_test_paths()
	_test_restart()
	_test_own_file()
	_test_wrong_data()
	await _test_without_a_layer()


## A level with Walls and WallShadow, which share the cells. Not in the scene tree yet.
func _level(cells: TileMapCells) -> Node2D:
	var level := Node2D.new()
	level.name = "Level"
	for layer_name: String in ["Walls", "WallShadow"]:
		var layer := TileMapLayer.new()
		layer.name = layer_name
		layer.tile_set = GROUND
		layer.shared_cells = cells
		level.add_child(layer)
		layer.owner = level
	return level


func _new_walls() -> TileMapCells:
	return ResourceLoader.load(WALLS_PATH, "", ResourceLoader.CACHE_MODE_IGNORE)


## Saves the level as a scene file and returns the text of the file.
func _save(level: Node, path: String) -> String:
	var scene := PackedScene.new()
	expect_equal(scene.pack(level), OK, "pack " + path)
	expect_equal(ResourceSaver.save(scene, path), OK, "save " + path)
	return FileAccess.get_file_as_string(path)


func _load(path: String) -> PackedScene:
	return ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)


func _test_same_cells() -> void:
	var walls := TileMapLayer.new()
	walls.set_cell(Vector2i(0, 0), 0, WALL)
	walls.set_cell(Vector2i(1, 0), 0, WALL, 0)
	expect_equal(walls.shared_cells, null, "REQ-1: a layer has its own cells at first")
	walls.shared_cells = walls.copy_cells()
	var shadow := TileMapLayer.new()
	shadow.set_cell(Vector2i(9, 9), 0, FLOOR)
	shadow.shared_cells = walls.shared_cells
	expect_equal(shadow.shared_cells, walls.shared_cells, "REQ-1: one resource")
	expect_equal(shadow.get_used_cells(), walls.get_used_cells(), "REQ-1: the same cells, the own ones are replaced")
	expect_equal(shadow.get_cell_atlas_coords(Vector2i(1, 0)), WALL, "REQ-1: the same tile")
	expect_equal(shadow.tile_map_data, walls.tile_map_data, "REQ-1: the same bytes")

	# Make unique, then stop sharing.
	shadow.shared_cells = shadow.copy_cells()
	walls.erase_cell(Vector2i(0, 0))
	expect_equal(shadow.get_used_cells().size(), 2, "a unique copy stays as it is")
	walls.shared_cells = null
	expect_equal(walls.get_used_cells(), [Vector2i(1, 0)] as Array[Vector2i], "a layer that stops sharing keeps its cells")
	walls.free()
	shadow.free()


func _test_change_in_the_game() -> void:
	var level := _level(_new_walls())
	add_child(level)
	var walls: TileMapLayer = level.get_node("Walls")
	var shadow: TileMapLayer = level.get_node("WallShadow")
	walls.erase_cell(Vector2i(0, 0))
	expect_equal(shadow.get_cell_source_id(Vector2i(0, 0)), -1, "REQ-3: a hole in one layer is in the other")
	shadow.set_cell(Vector2i(3, 2), 0, FLOOR)
	expect_equal(walls.get_cell_atlas_coords(Vector2i(3, 2)), FLOOR, "REQ-3: also the other way round")
	walls.shared_cells.set_cell(Vector2i(4, 2), 0, WALL)
	expect_equal(walls.get_cell_source_id(Vector2i(4, 2)), 0, "REQ-3: a change of the cells reaches the first layer")
	expect_equal(shadow.get_cell_source_id(Vector2i(4, 2)), 0, "REQ-3: and the second")
	walls.clear()
	expect(shadow.get_used_cells().is_empty(), "REQ-3: clear() empties both layers")
	level.free()


func _test_own_properties() -> void:
	# A TileSet with a scene tile: each layer gets its own node of it.
	var lamp := PackedScene.new()
	var lamp_node := Node2D.new()
	expect_equal(lamp.pack(lamp_node), OK, "REQ-4: pack the scene tile")
	lamp_node.free()
	var lamps := TileSetScenesCollectionSource.new()
	var lamp_id: int = lamps.create_scene_tile(lamp)
	var tile_set: TileSet = GROUND.duplicate(true)
	var lamps_id: int = tile_set.add_source(lamps)

	var level := _level(_new_walls())
	var walls: TileMapLayer = level.get_node("Walls")
	var shadow: TileMapLayer = level.get_node("WallShadow")
	walls.tile_set = tile_set
	shadow.tile_set = tile_set
	walls.set_cell(Vector2i(5, 5), lamps_id, Vector2i(0, 0), lamp_id)
	shadow.position = Vector2(5, 5)
	shadow.self_modulate = Color(0, 0, 0, 0.42)
	shadow.collision_enabled = false
	shadow.navigation_enabled = false
	add_child(level)
	await get_tree().process_frame
	await get_tree().process_frame
	expect_equal(walls.get_child_count(), 1, "REQ-4: Walls has its scene tile")
	expect_equal(shadow.get_child_count(), 1, "REQ-4: WallShadow has its own")
	expect_equal(walls.position, Vector2.ZERO, "REQ-4: own position")
	expect_equal(walls.self_modulate, Color.WHITE, "REQ-4: own color")
	expect(walls.collision_enabled, "REQ-4: own collision")
	expect(walls.navigation_enabled, "REQ-4: own navigation")

	# A TileSet without the tile shows nothing and loses nothing.
	shadow.tile_set = TileSet.new()
	expect_equal(shadow.get_cell_tile_data(Vector2i(0, 0)), null, "REQ-4: a TileSet without the tile shows nothing")
	expect(walls.get_cell_tile_data(Vector2i(0, 0)) != null, "REQ-4: the other layer still shows it")
	expect_equal(shadow.get_used_cells().size(), 3, "REQ-4: the cell is not lost")
	level.free()


func _test_old_scene() -> void:
	var path := "user://shared_tile_cells_old.tscn"
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("[gd_scene format=4]\n\n[node name=\"Level\" type=\"Node2D\"]\n\n[node name=\"Walls\" type=\"TileMapLayer\" parent=\".\"]\ntile_map_data = %s\n" % WALL_DATA)
	file.close()
	var level: Node = _load(path).instantiate()
	var walls: TileMapLayer = level.get_node("Walls")
	expect_equal(walls.shared_cells, null, "REQ-5: an old layer does not share")
	expect_equal(walls.get_used_cells().size(), 6, "REQ-5: it has its cells")
	var text: String = _save(level, path)
	expect(text.contains("\ntile_map_data = %s\n" % WALL_DATA), "REQ-5: saved again, the cells look the same")
	expect(not text.contains("shared_cells"), "REQ-5: and nothing new is in the file")
	level.free()
	DirAccess.remove_absolute(path)


func _test_paths() -> void:
	var cells := TileMapCells.new()
	for x: int in 5:
		cells.set_cell(Vector2i(x, 0), 0, FLOOR)
	var level := _level(cells)
	add_child(level)
	var options := TileMapPathGraphOptions.new()
	options.auto_update = true
	var layers: Array[TileMapLayer] = [level.get_node("Walls") as TileMapLayer, level.get_node("WallShadow") as TileMapLayer]
	var graphs: Array[TileMapPathGraph] = []
	for layer: TileMapLayer in layers:
		layer.update_internals()
		graphs.append(TileMapPathGraph.create(layer, options))
	_expect_path_sizes(layers, graphs, 5, "an open row")
	cells.path_graph_neighbors = { Vector2i(2, 0): TileMapPathGraph.NEIGHBORS_ALL & ~TileMapPathGraph.NEIGHBOR_0 }
	_expect_path_sizes(layers, graphs, 0, "a closed exit")
	cells.path_graph_neighbors = {}
	_expect_path_sizes(layers, graphs, 5, "the exit is open again")
	layers[0].erase_cell(Vector2i(3, 0))
	_expect_path_sizes(layers, graphs, 0, "a missing cell")
	level.free()


func _expect_path_sizes(layers: Array[TileMapLayer], graphs: Array[TileMapPathGraph], size: int, message: String) -> void:
	for i: int in layers.size():
		layers[i].update_internals()
		expect_equal(graphs[i].get_cell_path(Vector2i(0, 0), Vector2i(4, 0)).size(), size, "REQ-12: %s, path on %s" % [message, layers[i].name])


func _test_restart() -> void:
	var path := "user://shared_tile_cells_level.tscn"
	var cells: TileMapCells = _new_walls().duplicate()
	var level := _level(cells)
	var text: String = _save(level, path)
	level.free()
	expect(cells.resource_local_to_scene, "REQ-14: resource_local_to_scene is on by default")
	expect_equal(text.count("tile_map_data = "), 1, "REQ-14: the file has the cells once")
	expect_equal(text.count("shared_cells = SubResource("), 2, "REQ-14: both layers point to them")

	var scene: PackedScene = _load(path)
	var first: Node = scene.instantiate()
	var first_walls: TileMapLayer = first.get_node("Walls")
	var first_shadow: TileMapLayer = first.get_node("WallShadow")
	first_walls.erase_cell(Vector2i(0, 0))
	expect_equal(first_shadow.get_cell_source_id(Vector2i(0, 0)), -1, "REQ-14: the first start has the hole")
	var second: Node = scene.instantiate()
	var second_walls: TileMapLayer = second.get_node("Walls")
	var second_shadow: TileMapLayer = second.get_node("WallShadow")
	expect_equal(second_walls.get_cell_source_id(Vector2i(0, 0)), 0, "REQ-14: the next start has the wall again")
	expect_equal(second_shadow.shared_cells, second_walls.shared_cells, "REQ-14: its layers share")
	expect(second_walls.shared_cells != first_walls.shared_cells, "REQ-14: each start has its own copy")
	first.free()
	second.free()
	DirAccess.remove_absolute(path)


func _test_own_file() -> void:
	# Several scenes use one file.
	var walls: TileMapCells = load(WALLS_PATH)
	expect_equal(walls.path_graph_neighbors, EXITS, "REQ-15: the exits are in the file")
	for path: String in ["user://shared_tile_cells_a.tscn", "user://shared_tile_cells_b.tscn"]:
		var level := _level(walls)
		var text: String = _save(level, path)
		level.free()
		expect(text.contains("path=\"%s\"" % WALLS_PATH), "REQ-15: the scene points to the file")
		expect(not text.contains("tile_map_data"), "REQ-15: and has no cells of its own")
		var loaded: Node = _load(path).instantiate()
		var layer: TileMapLayer = loaded.get_node("WallShadow")
		expect_equal(layer.get_used_cells().size(), 2, "REQ-15: the scene shows the cells of the file")
		loaded.free()
		DirAccess.remove_absolute(path)

	# The game saves and loads a map of its own.
	var map_path := "user://shared_tile_cells_map.tres"
	var cells := TileMapCells.new()
	cells.set_cell(Vector2i(-3, 7), 0, WALL)
	cells.path_graph_neighbors = EXITS
	expect_equal(ResourceSaver.save(cells, map_path), OK, "REQ-15: save the map")
	var map: TileMapCells = ResourceLoader.load(map_path, "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(map.tile_map_data, cells.tile_map_data, "REQ-15: loaded, the cells are the same")
	expect_equal(map.path_graph_neighbors, EXITS, "REQ-15: and the exits")
	DirAccess.remove_absolute(map_path)


func _test_wrong_data() -> void:
	var cells: TileMapCells = _new_walls()
	var level := _level(cells)
	var walls: TileMapLayer = level.get_node("Walls")
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)

	cells.set_cell(Vector2i(40000, 0), 0, WALL)
	_expect_error(catcher, "Cannot set the cell at (40000, 0)")
	walls.set_cell(Vector2i(0, -32769), 0, WALL)
	_expect_error(catcher, "Cannot set the cell at (0, -32769)")
	cells.tile_map_data = PackedByteArray([0])
	_expect_error(catcher, "Corrupted tile map data")
	cells.path_graph_neighbors = { Vector2i(0, 0): 256 }
	_expect_error(catcher, "Cannot set the exits of the cell at (0, 0)")
	expect_equal(cells.get_used_cells().size(), 2, "REQ-17: the cells from before stay")
	expect_equal(cells.path_graph_neighbors, EXITS, "REQ-17: the exits from before stay")

	cells.erase_cell(Vector2i(40000, 0))
	expect_equal(cells.get_cell_source_id(Vector2i(40000, 0)), -1, "REQ-17: no cell is out of range")
	expect(catcher.messages.is_empty(), "REQ-17: reading and erasing out of range is no error")

	# Outside the scene tree, own cells win over the shared ones, with a warning.
	walls.tile_map_data = cells.tile_map_data
	_expect_error(catcher, "\"tile_map_data\" was assigned")
	expect_equal(walls.shared_cells, null, "REQ-5: the layer no longer shares")
	expect_equal(walls.get_used_cells().size(), 2, "REQ-5: it has its own cells")

	OS.remove_logger(catcher)
	level.free()


## Exactly one error or warning since the last call, with this beginning.
func _expect_error(catcher: ErrorCatcher, beginning: String) -> void:
	expect(catcher.messages.size() == 1 and catcher.messages[0].begins_with(beginning), "REQ-17: one message \"%s\"" % beginning)
	catcher.messages.clear()


## Runs in a thread.
func _build_map() -> TileMapCells:
	var cells := TileMapCells.new()
	for x: int in 100:
		cells.set_cell(Vector2i(x, 0), 0, WALL)
	return cells


func _test_without_a_layer() -> void:
	var thread := Thread.new()
	expect_equal(thread.start(_build_map), OK, "REQ-21: start the thread")
	var cells: TileMapCells = thread.wait_to_finish()
	expect_equal(cells.get_used_cells().size(), 100, "REQ-21: all cells are there")
	expect_equal(cells.get_used_rect(), Rect2i(0, 0, 100, 1), "REQ-21: used rect")
	expect_equal(cells.get_cell_atlas_coords(Vector2i(99, 0)), WALL, "REQ-21: atlas position")
	expect_equal(cells.get_cell_alternative_tile(Vector2i(99, 0)), 0, "REQ-21: alternative tile")
	var level := _level(cells)
	add_child(level)
	var shadow: TileMapLayer = level.get_node("WallShadow")
	expect_equal(shadow.get_used_cells().size(), 100, "REQ-21: a layer shows them")
	await get_tree().process_frame
	await get_tree().process_frame

	var emissions: Array[int] = [0]
	cells.changed.connect(func() -> void: emissions[0] += 1)
	for x: int in 10:
		cells.erase_cell(Vector2i(x, 0))
	expect_equal(emissions[0], 0, "REQ-21: changed waits for the end of the frame")
	await get_tree().process_frame
	await get_tree().process_frame
	expect_equal(emissions[0], 1, "REQ-21: changed comes once for ten cells")
	cells.clear()
	expect(shadow.get_used_cells().is_empty(), "REQ-21: clear() empties the layer")
	level.free()
