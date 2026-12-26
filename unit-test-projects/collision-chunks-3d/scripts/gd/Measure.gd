extends Node
## Measures Collision Chunks 3D on a closed floor of 96 x 96 plates with 200 characters: single and merged, then with 1, 4 and
## 12 groups, and bake() against a GridMap with the same cells. Prints each value next to the expected one of issue #1506
## (REQ-20, REQ-21, REQ-31), first with Jolt Physics, then with GodotPhysics3D. It never fails.
## Run it alone on the machine: --headless --path unit-test-projects/collision-chunks-3d res://scenes/measure.tscn

const OtherEngine := preload("res://scripts/gd/OtherEngine.gd")
const PLATE_COUNT: int = 96
const PLATE_SIZE := Vector3(1, 0.25, 1)
const CHARACTER_COUNT: int = 200
const ROUNDS: int = 20
const STEPS: int = 30
## Single and merged floor in ms, from the research.
const EXPECTED: Dictionary[String, Array] = {
	"Jolt Physics": ["5.3 to 6.0 ms", "2.8 to 3.3 ms"],
	"GodotPhysics3D": ["24.4 to 29.0 ms", "8.4 to 9.6 ms"],
}

var _plate_shape := BoxShape3D.new()
var _start: int = 0


func _ready() -> void:
	_plate_shape.size = PLATE_SIZE
	var engine: String = OtherEngine.get_current()
	print("== physics engine: %s" % engine)
	var single: float = await _measure_move(0, false)
	var merged: float = await _measure_move(0, true)
	var groups: Dictionary[int, float] = {}
	for count: int in [1, 4, 12]:
		groups[count] = await _measure_move(count, true)
	var bake_time: float = await _measure_bake()
	var grid_time: float = await _measure_grid_map()

	print("| Check | Expected | Measured |")
	print("|---|---|---|")
	print("| 200 characters, single plates | %s | %.2f ms |" % [EXPECTED[engine][0], single])
	print("| 200 characters, chunk | %s, at most %.2f ms (70 %%) | %.2f ms |" % [EXPECTED[engine][1], single * 0.7, merged])
	print("| 1 group | baseline | %.2f ms |" % groups[1])
	print("| 4 groups | at most %.2f ms (10 %% more) | %.2f ms |" % [groups[1] * 1.1, groups[4]])
	print("| 12 groups | at most %.2f ms (10 %% more) | %.2f ms |" % [groups[1] * 1.1, groups[12]])
	print("| GridMap with 9216 cells | baseline | %.2f ms |" % grid_time)
	print("| bake() of 9216 plates | at most %.2f ms (1.5 times the GridMap) | %.2f ms |" % [grid_time * 1.5, bake_time])
	if OtherEngine.can_run():
		OtherEngine.run(scene_file_path)
	get_tree().quit()


## The groups lie side by side in stripes. With 0, no plate is in a group.
func _add_floor(level: Node3D, group_count: int) -> void:
	for z: int in PLATE_COUNT:
		for x: int in PLATE_COUNT:
			var plate := StaticBody3D.new()
			plate.position = Vector3(x + 0.5, -0.125, z + 0.5)
			if group_count > 0:
				plate.add_to_group("group_%d" % (z * group_count / PLATE_COUNT))
			var shape := CollisionShape3D.new()
			shape.shape = _plate_shape
			plate.add_child(shape)
			level.add_child(plate)


func _add_chunk(level: Node3D, group_count: int) -> CollisionChunk3D:
	var groups: Array[StringName] = []
	for i: int in group_count:
		groups.append(StringName("group_%d" % i))
	var chunk := CollisionChunk3D.new()
	chunk.position = Vector3(PLATE_COUNT, 0, PLATE_COUNT) / 2.0
	chunk.size = Vector3(PLATE_COUNT + 2, 4, PLATE_COUNT + 2)
	chunk.collider_groups = groups
	level.add_child(chunk)
	return chunk


## Returns the median time of all move_and_slide() calls of one step, in ms.
func _measure_move(group_count: int, is_merged: bool) -> float:
	var level := Node3D.new()
	add_child(level)
	_add_floor(level, group_count)
	var chunk: CollisionChunk3D = _add_chunk(level, group_count) if is_merged else null
	var characters: Array[CharacterBody3D] = []
	var capsule := CapsuleShape3D.new()
	capsule.radius = 0.4
	capsule.height = 1.8
	# In the middle of a stripe, so nobody crosses the border of a group.
	for i: int in CHARACTER_COUNT:
		var character := CharacterBody3D.new()
		character.position = Vector3(8 + i % 20 * 4.13, 0.95, 10 + i / 20 * 8)
		character.collision_layer = 2
		var shape := CollisionShape3D.new()
		shape.shape = capsule
		character.add_child(shape)
		level.add_child(character)
		characters.append(character)
	for step: int in 30:
		await get_tree().physics_frame
	var expected_count: int = maxi(group_count, 1)
	if chunk != null and chunk.get_shape_count() != expected_count:
		push_warning("The chunk has %d boxes, expected %d." % [chunk.get_shape_count(), expected_count])

	var times: Array[float] = []
	for round_index: int in ROUNDS:
		var usec: int = 0
		var direction: float = 4.0 if round_index % 2 == 0 else -4.0
		for step: int in STEPS:
			await get_tree().physics_frame
			var start: int = Time.get_ticks_usec()
			for character: CharacterBody3D in characters:
				character.velocity = Vector3(direction, -2, direction)
				character.move_and_slide()
			usec += Time.get_ticks_usec() - start
		times.append(usec / 1000.0 / STEPS)
	level.free()
	await get_tree().physics_frame
	return _median(times)


## Returns the median time of bake() in ms. The build is a deferred call, so the clock starts in the one before it.
func _measure_bake() -> float:
	var level := Node3D.new()
	add_child(level)
	_add_floor(level, 0)
	var chunk: CollisionChunk3D = _add_chunk(level, 0)
	await chunk.baked
	var times: Array[float] = []
	for round_index: int in ROUNDS:
		await get_tree().physics_frame
		_start_clock.call_deferred()
		chunk.bake()
		await chunk.baked
		times.append((Time.get_ticks_usec() - _start) / 1000.0)
	# This still runs inside the signal of the chunk.
	await get_tree().physics_frame
	level.free()
	return _median(times)


## Returns the median time in ms that a GridMap needs to build the same floor. It is a deferred call too.
func _measure_grid_map() -> float:
	var library := MeshLibrary.new()
	library.create_item(0)
	library.set_item_shapes(0, [_plate_shape, Transform3D.IDENTITY])
	var times: Array[float] = []
	for round_index: int in ROUNDS:
		await get_tree().physics_frame
		var grid := GridMap.new()
		grid.mesh_library = library
		grid.cell_size = PLATE_SIZE
		add_child(grid)
		await get_tree().physics_frame
		_start_clock.call_deferred()
		for z: int in PLATE_COUNT:
			for x: int in PLATE_COUNT:
				grid.set_cell_item(Vector3i(x, 0, z), 0)
		_add_time.bind(times).call_deferred()
		await get_tree().physics_frame
		grid.free()
	return _median(times)


func _start_clock() -> void:
	_start = Time.get_ticks_usec()


func _add_time(times: Array[float]) -> void:
	times.append((Time.get_ticks_usec() - _start) / 1000.0)


func _median(values: Array[float]) -> float:
	var sorted: Array[float] = values.duplicate()
	sorted.sort()
	return sorted[sorted.size() / 2]
