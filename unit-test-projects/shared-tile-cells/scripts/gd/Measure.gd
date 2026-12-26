extends Node
## Measurement of shared cells (REQ-19): 10 layers with 10,000 cells each, copied and shared. Prints the median of 5 runs.
## The copied layers are the baseline, measured on the same computer in the same run.
## Expected and measured values: the Measurements section of the wiki guide Shared-Tile-Cells.

const GROUND: TileSet = preload("res://resources/ground.tres")
const LAYERS: int = 10
const SIDE: int = 100
const RUNS: int = 5


func _ready() -> void:
	_measure("copied", false)
	_measure("shared", true)
	get_tree().quit()


func _measure(label: String, shared: bool) -> void:
	var path: String = "user://shared_tile_cells_%s.tscn" % label
	_save_level(path, shared)
	var file := FileAccess.open(path, FileAccess.READ)
	var file_size: int = file.get_length()
	file.close()

	var load_times: Array[int] = []
	var create_times: Array[int] = []
	var memory_sizes: Array[int] = []
	for _run: int in RUNS:
		var memory: int = OS.get_static_memory_usage()
		var start: int = Time.get_ticks_usec()
		var scene: PackedScene = ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)
		load_times.append(Time.get_ticks_usec() - start)
		start = Time.get_ticks_usec()
		var level: Node = scene.instantiate()
		create_times.append(Time.get_ticks_usec() - start)
		memory_sizes.append(OS.get_static_memory_usage() - memory)
		level.free()
	DirAccess.remove_absolute(path)
	print("%s: scene file %d KB, load %.1f ms, create the nodes %.1f ms, memory %.1f MB" % [label, roundi(file_size / 1024.0), _median(load_times) / 1000.0, _median(create_times) / 1000.0, _median(memory_sizes) / 1048576.0])


func _save_level(path: String, shared: bool) -> void:
	var cells := TileMapCells.new()
	for y: int in SIDE:
		for x: int in SIDE:
			cells.set_cell(Vector2i(x, y), 0, Vector2i(x % 3, 0))
	var level := Node2D.new()
	level.name = "Level"
	for i: int in LAYERS:
		var layer := TileMapLayer.new()
		layer.name = "Layer%d" % i
		layer.tile_set = GROUND
		if shared:
			layer.shared_cells = cells
		else:
			layer.tile_map_data = cells.tile_map_data
		level.add_child(layer)
		layer.owner = level
	var scene := PackedScene.new()
	scene.pack(level)
	ResourceSaver.save(scene, path)
	level.free()


func _median(values: Array[int]) -> int:
	values.sort()
	@warning_ignore("integer_division")
	return values[RUNS / 2]
