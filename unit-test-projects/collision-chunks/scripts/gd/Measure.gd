extends Node
## Measures Collision Chunks: 720 walls of 32 px in 12 rows, single and merged, with 1, 4 and 12 groups, and bake() against
## a TileMapLayer with the same tiles. Prints each value next to the expected one of issue #1203 (REQ-21, REQ-30).
## Run it without a window: --headless --path unit-test-projects/collision-chunks res://scenes/measure_gd.tscn

const COLUMNS: int = 60
const ROWS: int = 12
const ROW_HEIGHT: int = 160
const WALL_SIZE := Vector2(32, 32)
const MOVER_SIZE := Vector2(24, 24)
const STEPS: int = 120
const ROUNDS: int = 3
const BAKES: int = 10

var _bake_start: int = 0


func _ready() -> void:
	var single_100: Array[float] = []
	var merged_100: Array[float] = []
	var groups_1: Array[float] = []
	var groups_4: Array[float] = []
	var groups_12: Array[float] = []
	for _round: int in ROUNDS:
		single_100.append(await _measure_move(100, 0, false))
		merged_100.append(await _measure_move(100, 0, true))
		groups_1.append(await _measure_move(400, 1, true))
		groups_4.append(await _measure_move(400, 4, true))
		groups_12.append(await _measure_move(400, 12, true))
	var bake_usec: float = await _measure_bake()
	var tiles_usec: float = await _measure_tiles()

	print("| Check | Expected | Measured |")
	print("|---|---|---|")
	print("| 100 characters, single walls | 3.0 to 3.1 ms | %.2f ms |" % _median(single_100))
	print("| 100 characters, chunk | at least 1.9 ms, at most %.2f ms | %.2f ms |" % [_median(single_100), _median(merged_100)])
	print("| bake() of 720 walls | at most 1.5 times the TileMapLayer (%.2f ms) | %.2f times (%.2f ms) |" % [
			tiles_usec / 1000.0, bake_usec / tiles_usec, bake_usec / 1000.0])
	print("| 400 characters, 1 group | baseline | %.2f ms |" % _median(groups_1))
	print("| 400 characters, 4 groups | at most %.2f ms | %.2f ms |" % [_median(groups_1) * 1.1, _median(groups_4)])
	print("| 400 characters, 12 groups | 8.8 to 9.1 ms, at most %.2f ms | %.2f ms |" % [_median(groups_1) * 1.1, _median(groups_12)])
	get_tree().quit()


## Every row is in one of [param group_count] groups, so no group has a border to another one. With 0, no wall is in a group.
func _add_walls(level: Node2D, group_count: int) -> void:
	for row: int in ROWS:
		for column: int in COLUMNS:
			var wall := StaticBody2D.new()
			wall.position = Vector2(column * WALL_SIZE.x, row * ROW_HEIGHT)
			if group_count > 0:
				wall.add_to_group("group_%d" % (row % group_count))
			_add_shape(wall, WALL_SIZE)
			level.add_child(wall)


func _add_shape(body: CollisionObject2D, size: Vector2) -> void:
	var rectangle := RectangleShape2D.new()
	rectangle.size = size
	var shape := CollisionShape2D.new()
	shape.shape = rectangle
	body.add_child(shape)


func _add_chunk(level: Node2D, group_count: int) -> CollisionChunk2D:
	var chunk := CollisionChunk2D.new()
	chunk.position = Vector2(COLUMNS * WALL_SIZE.x, ROWS * ROW_HEIGHT) / 2.0
	chunk.size = Vector2(4000, 4000)
	var groups: Array[StringName] = []
	for i: int in group_count:
		groups.append(StringName("group_%d" % i))
	chunk.collider_groups = groups
	level.add_child(chunk)
	return chunk


## Characters and as many boxes on the rows. Returns the time of all move_and_slide() calls of one step, in ms.
func _measure_move(count: int, group_count: int, is_merged: bool) -> float:
	var level := Node2D.new()
	add_child(level)
	_add_walls(level, group_count)
	var chunk: CollisionChunk2D = _add_chunk(level, group_count) if is_merged else null
	var characters: Array[CharacterBody2D] = []
	for i: int in count:
		var character := CharacterBody2D.new()
		character.collision_layer = 2
		_add_mover(level, character, Vector2(_get_mover_x(i * 37), _get_mover_y(i)))
		characters.append(character)
		var box := RigidBody2D.new()
		box.can_sleep = false
		box.collision_layer = 4
		_add_mover(level, box, Vector2(_get_mover_x(i * 53), _get_mover_y(i)))
	for _step: int in 30:
		await get_tree().physics_frame
	if chunk != null and chunk.get_shape_count() != ROWS:
		push_error("The chunk has %d shapes, expected %d." % [chunk.get_shape_count(), ROWS])

	var usec: int = 0
	for step: int in STEPS:
		await get_tree().physics_frame
		var start: int = Time.get_ticks_usec()
		for i: int in count:
			var direction: float = 120.0 if (step / 30 + i) % 2 == 0 else -120.0
			characters[i].velocity = Vector2(direction, 200)
			characters[i].move_and_slide()
		usec += Time.get_ticks_usec() - start
	level.free()
	await get_tree().physics_frame
	return usec / 1000.0 / STEPS


func _add_mover(level: Node2D, body: CollisionObject2D, at: Vector2) -> void:
	body.collision_mask = 1
	body.position = at
	_add_shape(body, MOVER_SIZE)
	level.add_child(body)


func _get_mover_x(offset: int) -> float:
	return 100 + offset % (COLUMNS * int(WALL_SIZE.x) - 200)


func _get_mover_y(index: int) -> float:
	return (index % (ROWS - 1)) * ROW_HEIGHT + ROW_HEIGHT - 30


## Returns the median time of bake() in microseconds. The build is a deferred call, so the clock starts in the one before it.
func _measure_bake() -> float:
	var level := Node2D.new()
	add_child(level)
	_add_walls(level, 0)
	var chunk: CollisionChunk2D = _add_chunk(level, 0)
	await chunk.baked
	var times: Array[float] = []
	for _round: int in BAKES:
		await get_tree().physics_frame
		_start_clock.call_deferred()
		chunk.bake()
		await chunk.baked
		times.append(Time.get_ticks_usec() - _bake_start)
	# Let the chunk finish its signal before it is freed.
	await get_tree().process_frame
	level.free()
	return _median(times)


func _start_clock() -> void:
	_bake_start = Time.get_ticks_usec()


## Returns the median time in microseconds that a TileMapLayer needs for the same walls as tiles.
func _measure_tiles() -> float:
	var tile_set := TileSet.new()
	tile_set.tile_size = Vector2i(WALL_SIZE)
	tile_set.add_physics_layer()
	var atlas := TileSetAtlasSource.new()
	atlas.texture = ImageTexture.create_from_image(Image.create_empty(32, 32, false, Image.FORMAT_RGBA8))
	atlas.texture_region_size = Vector2i(WALL_SIZE)
	atlas.create_tile(Vector2i.ZERO)
	var source: int = tile_set.add_source(atlas)
	var tile: TileData = atlas.get_tile_data(Vector2i.ZERO, 0)
	tile.add_collision_polygon(0)
	tile.set_collision_polygon_points(0, 0, PackedVector2Array([Vector2(-16, -16), Vector2(16, -16), Vector2(16, 16), Vector2(-16, 16)]))
	var times: Array[float] = []
	for _round: int in BAKES:
		var layer := TileMapLayer.new()
		layer.tile_set = tile_set
		add_child(layer)
		await get_tree().physics_frame
		for row: int in ROWS:
			for column: int in COLUMNS:
				layer.set_cell(Vector2i(column, row * ROW_HEIGHT / int(WALL_SIZE.y)), source, Vector2i.ZERO)
		var start: int = Time.get_ticks_usec()
		layer.update_internals()
		times.append(Time.get_ticks_usec() - start)
		layer.free()
	return _median(times)


func _median(values: Array[float]) -> float:
	var sorted: Array[float] = values.duplicate()
	sorted.sort()
	return sorted[sorted.size() / 2]
