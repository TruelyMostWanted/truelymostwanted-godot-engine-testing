extends FeatureTest
## Checks of Collision Chunks 3D, one function per requirement of the feature. Same checks as scripts/cs/Test.cs.
## Every check runs with Jolt Physics and, in a second process, with GodotPhysics3D.
## The blocks are cubes of 1 m. The level has 36 plates, 12 blocks, a door with a script and a round rock.

const BLOCK: PackedScene = preload("res://resources/block.tscn")
const LEVEL: PackedScene = preload("res://resources/level.tscn")
const ENGINE_SETTING: String = "physics/3d/physics_engine"
const ENGINES: Array[String] = ["Jolt Physics", "GodotPhysics3D"]
const ENGINE_FILE: String = "user://other_physics_engine.cfg" # The project settings name it as their override.
const TOLERANCE: float = 0.001
const NOTHING := Vector3(0, -100, 0)

var _level: Node3D


func _run_tests() -> void:
	print("== physics engine: %s" % ProjectSettings.get_setting(ENGINE_SETTING))
	for test: Callable in [_test_properties, _test_level, _test_window, _test_kinds, _test_tagged, _test_exceptions, _test_shapes,
			_test_two_areas, _test_never_missing, _test_same_hits, _test_parts_still_work, _test_threads]:
		await _start_level()
		await test.call()
	_level.free()
	_run_other_engine()


## An empty level. Everything after it happens before the next physics step.
func _start_level() -> void:
	if _level != null:
		_level.free()
	_level = Node3D.new()
	add_child(_level)
	await get_tree().physics_frame


func _add_block(at: Vector3, group: StringName = &"") -> StaticBody3D:
	var block: StaticBody3D = BLOCK.instantiate()
	block.position = at
	if group != &"":
		block.add_to_group(group)
	_level.add_child(block)
	return block


## Three blocks side by side.
func _add_row(z: float, group: StringName = &"") -> Array[StaticBody3D]:
	var row: Array[StaticBody3D] = []
	for column: int in 3:
		row.append(_add_block(Vector3(column, 0, z), group))
	return row


func _add_chunk(groups: Array[StringName] = []) -> CollisionChunk3D:
	var chunk := CollisionChunk3D.new()
	chunk.size = Vector3(50, 50, 50)
	chunk.collider_groups = groups
	_level.add_child(chunk)
	return chunk


## The chunk is built before the next physics step, and the step hands its shapes over.
func _settle() -> void:
	await get_tree().physics_frame
	await get_tree().physics_frame


func _get_hit(at: Vector3) -> Dictionary:
	var query := PhysicsPointQueryParameters3D.new()
	query.position = at
	var hits: Array[Dictionary] = _level.get_world_3d().direct_space_state.intersect_point(query, 1)
	return {} if hits.is_empty() else hits[0]


func _hit(at: Vector3) -> Object:
	return _get_hit(at).get("collider")


func _cast(from: Vector3, to: Vector3) -> Vector3:
	var query := PhysicsRayQueryParameters3D.create(from, to)
	return _level.get_world_3d().direct_space_state.intersect_ray(query).get("position", NOTHING)


# REQ-23
func _test_properties() -> void:
	var chunk := CollisionChunk3D.new()
	expect_equal(chunk.enabled, true, "REQ-23: enabled by default")
	expect_equal(chunk.size, Vector3(20, 20, 20), "REQ-23: size by default")
	expect_equal(chunk.collider_groups.size(), 0, "REQ-23: collider_groups by default")
	chunk.collider_groups = [&"wood"]
	chunk.collider_groups.append(&"stone")
	expect_equal(chunk.collider_groups.size(), 1, "REQ-23: the returned list is a copy")
	expect_equal(chunk.get_merged_bodies().size(), 0, "REQ-23: nothing is merged outside the tree")
	chunk.free()


# REQ-1
func _test_level() -> void:
	var level: Node = LEVEL.instantiate()
	_level.add_child(level)
	var chunk: CollisionChunk3D = level.get_node(^"CollisionChunk3D")
	var door: StaticBody3D = level.get_node(^"Walls/Door")
	var rock: StaticBody3D = level.get_node(^"Walls/Rock")
	await chunk.baked
	await _settle()
	expect_equal(chunk.get_merged_bodies().size(), 48, "REQ-1: all plates and blocks are merged")
	expect_equal(chunk.get_shape_count(), 2, "REQ-1: two boxes are left, the floor and the wall")
	expect_equal(chunk.get_skip_reason(level.get_node(^"Walls/Plate1")), CollisionChunk3D.SKIP_REASON_NONE, "REQ-1: no reason for a merged plate")
	expect_equal(_hit(Vector3(0.4, -0.1, 0.4)), chunk, "REQ-1: a hit on the floor returns the chunk")
	expect_equal(_hit(Vector3(0.4, 1.4, -2.4)), chunk, "REQ-1: a hit on the wall returns the chunk")
	expect_equal(chunk.get_skip_reason(door), CollisionChunk3D.SKIP_REASON_TAGGED, "REQ-5: the door has a script")
	expect_equal(_hit(Vector3(-1.4, 0.7, 0.5)), door, "REQ-5: the door is a body of its own")
	expect_equal(chunk.get_skip_reason(rock), CollisionChunk3D.SKIP_REASON_SHAPE, "REQ-7: the rock is not a box")
	expect_equal(_hit(Vector3(1.5, 0.4, 0.5)), rock, "REQ-7: the rock is a body of its own")
	expect_equal(chunk.get_skipped_bodies().size(), 2, "REQ-1: only the door and the rock stay single")


# REQ-3
func _test_window() -> void:
	for x: int in 5:
		for y: int in 5:
			if x in [0, 4] or y in [0, 4]:
				_add_block(Vector3(x, y, 0))
	var chunk: CollisionChunk3D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_merged_bodies().size(), 16, "REQ-3: the wall with a window is merged")
	expect_equal(chunk.get_shape_count(), 4, "REQ-3: one box per side of the window")
	expect_equal(_cast(Vector3(2.1, 2.1, 5), Vector3(2.1, 2.1, -5)), NOTHING, "REQ-3: a ray through the window hits nothing")
	expect_equal(_cast(Vector3(1.1, 1.1, 5), Vector3(1.1, 1.1, -5)), NOTHING, "REQ-3: the corner of the window is open too")
	expect(_cast(Vector3(0.1, 2.1, 5), Vector3(0.1, 2.1, -5)) != NOTHING, "REQ-3: a ray beside the window hits the wall")


# REQ-4
func _test_kinds() -> void:
	_add_row(0)
	var ice := PhysicsMaterial.new()
	ice.friction = 0.25
	ice.bounce = 0.5
	for block: StaticBody3D in _add_row(1):
		block.collision_layer = 3
		block.collision_mask = 4
		block.physics_material_override = ice
	var chunk: CollisionChunk3D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_shape_count(), 2, "REQ-4: two kinds of walls do not mix")
	var plain: RID = _get_hit(Vector3(0.1, 0.1, 0.1)).get("rid", RID())
	var slippery: RID = _get_hit(Vector3(0.1, 0.1, 1.1)).get("rid", RID())
	expect_equal(PhysicsServer3D.body_get_collision_layer(plain), 1, "REQ-4: layer of the first kind")
	expect_equal(PhysicsServer3D.body_get_collision_layer(slippery), 3, "REQ-4: layer of the second kind")
	expect_equal(PhysicsServer3D.body_get_collision_mask(slippery), 4, "REQ-4: mask of the second kind")
	expect_equal(PhysicsServer3D.body_get_param(plain, PhysicsServer3D.BODY_PARAM_FRICTION), 1.0, "REQ-4: friction of the first kind")
	expect_equal(PhysicsServer3D.body_get_param(slippery, PhysicsServer3D.BODY_PARAM_FRICTION), 0.25, "REQ-4: friction of the second kind")
	expect_equal(PhysicsServer3D.body_get_param(slippery, PhysicsServer3D.BODY_PARAM_BOUNCE), 0.5, "REQ-4: bounce of the second kind")


# REQ-5
func _test_tagged() -> void:
	_add_row(0)
	var blocks: Array[StaticBody3D] = _add_row(1)
	blocks[0].set_meta(&"damage", 3)
	blocks[1].node_tags = 1
	blocks[2].tree_exited.connect(func() -> void: pass)
	var chunk: CollisionChunk3D = _add_chunk()
	await _settle()
	var names: Array[String] = ["metadata", "a node tag", "a signal"]
	for i: int in blocks.size():
		expect_equal(chunk.get_skip_reason(blocks[i]), CollisionChunk3D.SKIP_REASON_TAGGED, "REQ-5: reason of a wall with %s" % names[i])
		expect_equal(_hit(Vector3(i + 0.1, 0.1, 1.1)), blocks[i], "REQ-5: own collider of a wall with %s" % names[i])
	expect_equal(chunk.get_merged_bodies().size(), 3, "REQ-5: the others are merged")


# REQ-6
func _test_exceptions() -> void:
	var row: Array[StaticBody3D] = _add_row(0)
	var player := CharacterBody3D.new()
	var shape := CollisionShape3D.new()
	shape.shape = SphereShape3D.new()
	(shape.shape as SphereShape3D).radius = 0.25
	player.add_child(shape)
	player.position = Vector3(0, 0, 2)
	_level.add_child(player)
	player.add_collision_exception_with(row[0])
	var chunk: CollisionChunk3D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_skip_reason(row[0]), CollisionChunk3D.SKIP_REASON_TAGGED, "REQ-6: reason of the wall with an exception")
	expect_equal(chunk.get_merged_bodies().size(), 2, "REQ-6: the others are merged")
	expect_equal(player.move_and_collide(Vector3(0, 0, -4)), null, "REQ-6: the player passes the wall it has an exception for")
	expect(player.position.z < -1.9, "REQ-6: it is on the other side")
	player.position = Vector3(2, 0, 2)
	expect(player.move_and_collide(Vector3(0, 0, -4)) != null, "REQ-6: a merged wall stops the player")


# REQ-7
func _test_shapes() -> void:
	_add_row(0)
	var blocks: Array[StaticBody3D] = _add_row(1)
	blocks[0].get_node(^"CollisionShape3D").shape = CylinderShape3D.new()
	blocks[1].constant_linear_velocity = Vector3(1, 0, 0)
	blocks[2].get_node(^"CollisionShape3D").disabled = true
	var chunk: CollisionChunk3D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_skip_reason(blocks[0]), CollisionChunk3D.SKIP_REASON_SHAPE, "REQ-7: a round shape")
	expect_equal(chunk.get_skip_reason(blocks[1]), CollisionChunk3D.SKIP_REASON_SURFACE_VELOCITY, "REQ-7: a conveyor belt")
	expect_equal(chunk.get_skip_reason(blocks[2]), CollisionChunk3D.SKIP_REASON_DISABLED, "REQ-7: a switched-off shape")
	expect_equal(chunk.get_skipped_bodies().size(), 3, "REQ-7: all three are in the list")
	expect_equal(chunk.get_merged_bodies().size(), 3, "REQ-7: the others are merged")


# REQ-9
func _test_two_areas() -> void:
	var blocks: Array[StaticBody3D] = []
	for x: int in 6:
		blocks.append(_add_block(Vector3(x, 0, 0)))
	var first := CollisionChunk3D.new()
	first.position = Vector3(1, 0, 0)
	first.size = Vector3(3, 3, 3)
	_level.add_child(first)
	var second := CollisionChunk3D.new()
	second.position = Vector3(3.5, 0, 0)
	second.size = Vector3(4, 3, 3)
	_level.add_child(second)
	await _settle()
	expect_equal(first.get_merged_bodies().size(), 3, "REQ-9: the first chunk has the wall in both areas")
	expect_equal(second.get_merged_bodies().size(), 3, "REQ-9: the second one has only the others")
	expect_equal(second.get_skip_reason(blocks[2]), CollisionChunk3D.SKIP_REASON_OTHER_CHUNK, "REQ-9: the second one tells why")
	expect_equal(_hit(Vector3(2.1, 0.1, 0.1)), first, "REQ-9: a hit on the wall returns the first one")
	expect_equal(_hit(Vector3(2.7, 0.1, 0.1)), second, "REQ-9: its neighbor belongs to the second one")


# REQ-10
func _test_never_missing() -> void:
	_add_row(0)
	var chunk: CollisionChunk3D = _add_chunk()
	await get_tree().physics_frame
	expect(_cast(Vector3(1.1, 5, 0.1), Vector3(1.1, -5, 0.1)) != NOTHING, "REQ-10: a ray hits the wall in the first physics step")
	expect_equal(_hit(Vector3(1.1, 0.1, 0.1)), chunk, "REQ-10: it is merged by then")
	var is_solid: bool = true
	for step: int in 10:
		chunk.enabled = not chunk.enabled
		await get_tree().physics_frame
		is_solid = is_solid and _hit(Vector3(1.1, 0.1, 0.1)) != null
	expect(is_solid, "REQ-10: solid in every step while the chunk is switched")


# REQ-14
func _test_same_hits() -> void:
	var level: Node = LEVEL.instantiate()
	var chunk: CollisionChunk3D = level.get_node(^"CollisionChunk3D")
	chunk.enabled = false
	_level.add_child(level)
	await _settle()
	expect_equal(chunk.get_shape_count(), 0, "REQ-14: switched off, no merged box is left")
	expect_equal(_hit(Vector3(0.4, -0.1, 0.4)), level.get_node(^"Walls/Plate22"), "REQ-14: switched off, a hit returns the plate")
	var single_hits: PackedVector3Array = _cast_rays()
	var single_ball: Vector3 = await _drop_ball()

	chunk.enabled = true
	await _settle()
	expect_equal(chunk.get_shape_count(), 2, "REQ-14: switched on, two boxes are left")
	var merged_hits: PackedVector3Array = _cast_rays()
	var difference: float = 0.0
	for i: int in single_hits.size():
		difference = maxf(difference, single_hits[i].distance_to(merged_hits[i]))
	expect(difference < TOLERANCE, "REQ-14: %d rays hit the same points, less than 1 mm apart" % single_hits.size())
	var merged_ball: Vector3 = await _drop_ball()
	expect(single_ball.distance_to(merged_ball) < TOLERANCE, "REQ-14: a ball falls to the same place")

	chunk.free()
	await _settle()
	expect_equal(_hit(Vector3(0.4, -0.1, 0.4)), level.get_node(^"Walls/Plate22"), "REQ-14: the same with the chunk deleted")


## Rays from above and from the front, also beside the level.
func _cast_rays() -> PackedVector3Array:
	var hits := PackedVector3Array()
	for x: int in 14:
		for i: int in 14:
			var at := Vector3(x * 0.5 - 3.25, i * 0.25 - 0.6, i * 0.5 - 3.25)
			hits.append(_cast(Vector3(at.x, 5, at.z), Vector3(at.x, -5, at.z)))
			hits.append(_cast(Vector3(at.x, at.y, 5), Vector3(at.x, at.y, -5)))
	return hits


## Returns where the ball lies after one second.
func _drop_ball() -> Vector3:
	var ball := RigidBody3D.new()
	var shape := CollisionShape3D.new()
	shape.shape = SphereShape3D.new()
	(shape.shape as SphereShape3D).radius = 0.25
	ball.add_child(shape)
	ball.position = Vector3(0.5, 1, 1.5)
	_level.add_child(ball)
	for step: int in 60:
		await get_tree().physics_frame
	var place: Vector3 = ball.position
	ball.free()
	return place


# REQ-15
func _test_parts_still_work() -> void:
	var single: Dictionary = await _use_parts(false)
	await _start_level()
	var merged: Dictionary = await _use_parts(true)
	expect_equal(single.merged_count, 0, "REQ-15: the first run is without merged walls")
	expect_equal(merged.merged_count, 7, "REQ-15: walls with a joint and without clicks are merged")
	expect_equal(single.clicks, ["behind"], "REQ-15: a click passes only the wall that is not pickable")
	expect_equal(merged.clicks, single.clicks, "REQ-15: a click gives the same with merged walls")
	expect(single.lamp.distance_to(Vector3(1, 1.5, 0)) < 0.1, "REQ-15: the hinge holds the lamp")
	expect(single.lamp.distance_to(merged.lamp) < TOLERANCE, "REQ-15: it holds the lamp at the same place on a merged wall")
	expect(single.polygon_count > 0, "REQ-15: the navigation mesh has polygons")
	expect_equal(merged.polygon_count, single.polygon_count, "REQ-15: the navigation mesh is the same with merged walls")
	expect_equal(merged.vertices, single.vertices, "REQ-15: its points are the same too")


## A beam with a lamp on a hinge, a floor for the navigation, and a wall in front of another one that waits for clicks.
func _use_parts(is_merged: bool) -> Dictionary:
	var beam: Array[StaticBody3D] = []
	for x: int in 3:
		beam.append(_add_block(Vector3(x, 3, 0)))
	var lamp := RigidBody3D.new()
	var shape := CollisionShape3D.new()
	shape.shape = SphereShape3D.new()
	(shape.shape as SphereShape3D).radius = 0.25
	lamp.add_child(shape)
	lamp.position = Vector3(1, 1.5, 0)
	_level.add_child(lamp)
	var hinge := HingeJoint3D.new()
	hinge.position = Vector3(1, 2.5, 0)
	hinge.exclude_nodes_from_collision = false
	_level.add_child(hinge)
	hinge.node_a = hinge.get_path_to(beam[1])
	hinge.node_b = hinge.get_path_to(lamp)

	# The left half of the front wall can be clicked, the right half lets clicks through.
	var clicks: Array[String] = []
	for x: int in 4:
		var front: StaticBody3D = _add_block(Vector3(x, 0, 10))
		front.input_ray_pickable = x < 2
	var behind: StaticBody3D = _add_block(Vector3(1.5, 0, 8))
	var wide := BoxShape3D.new()
	wide.size = Vector3(6, 1, 1)
	behind.get_node(^"CollisionShape3D").shape = wide
	behind.input_event.connect(func(_camera: Node, event: InputEvent, _at: Vector3, _normal: Vector3, _shape: int) -> void:
		if event is InputEventMouseButton:
			clicks.append("behind"))
	var view := SubViewport.new()
	view.physics_object_picking = true
	var camera := Camera3D.new()
	camera.position = Vector3(1.5, 0, 15)
	view.add_child(camera)
	_level.add_child(view)
	camera.make_current()

	var chunk: CollisionChunk3D = _add_chunk()
	chunk.enabled = is_merged
	await _settle()
	view.notify_mouse_entered()
	for x: float in [0.1, 2.9]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		click.position = camera.unproject_position(Vector3(x, 0.1, 10.5))
		view.push_input(click, true)
	for step: int in 30:
		await get_tree().physics_frame

	var geometry := NavigationMeshSourceGeometryData3D.new()
	var mesh := NavigationMesh.new()
	mesh.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	mesh.agent_radius = 0.25
	NavigationServer3D.parse_source_geometry_data(mesh, geometry, _level)
	NavigationServer3D.bake_from_source_geometry_data(mesh, geometry)
	return {
		merged_count = chunk.get_merged_bodies().size(),
		clicks = clicks,
		lamp = lamp.position,
		polygon_count = mesh.get_polygon_count(),
		vertices = mesh.get_vertices(),
	}


# REQ-24
func _test_threads() -> void:
	_add_row(0)
	var chunk: CollisionChunk3D = _add_chunk()
	await _settle()
	expect_equal(ProjectSettings.get_setting("physics/3d/run_on_separate_thread"), false, "REQ-24: physics on the main thread")
	expect_equal(ProjectSettings.get_setting("threading/worker_pool/max_threads"), 1, "REQ-24: as few threads as possible")
	expect_equal(chunk.get_shape_count(), 1, "REQ-24: merged on the main thread")


# REQ-22. The physics engine is chosen before the project starts, so the other one needs a second process.
func _run_other_engine() -> void:
	if OS.get_cmdline_user_args().has("--other-engine"):
		return
	if not OS.has_feature("pc"):
		print("  SKIP  other physics engine (needs a desktop platform to start a second process)")
		return
	var other: String = ENGINES[1 - ENGINES.find(ProjectSettings.get_setting(ENGINE_SETTING))]
	var file := ConfigFile.new()
	file.set_value("physics", "3d/physics_engine", other)
	expect_equal(file.save(ENGINE_FILE), OK, "REQ-22: choose %s" % other)
	var output: Array = []
	var args: PackedStringArray = ["--headless", "--path", ProjectSettings.globalize_path("res://"), scene_file_path, "--", "--other-engine"]
	var code: int = OS.execute(OS.get_executable_path(), args, output, true)
	DirAccess.remove_absolute(ENGINE_FILE)
	var text: String = "".join(output)
	print(text)
	expect(text.contains("== physics engine: %s" % other), "REQ-22: the second run used %s" % other)
	expect_equal(code, 0, "REQ-22: every check passes with %s" % other)
