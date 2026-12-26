extends "res://scripts/gd/TestNative.gd"
## Full API test of Collision Chunks, one function per requirement of the feature. Same tests as scripts/cs/Test.cs.
## The walls are 32 x 32 px. A row is three walls side by side.

const WALL: PackedScene = preload("res://wall.tscn")
const WALL_FILE: String = "user://chunk_wall.tscn"
const LEVEL_FILE: String = "user://chunk_level.tscn"

var _level: Node2D


func _run_tests() -> void:
	for test: Callable in [_test_properties, _test_one_collider, _test_hollow_ring, _test_kinds, _test_tagged, _test_shapes,
			_test_two_areas, _test_never_missing, _test_changes, _test_new_wall, _test_switch_off, _test_parts_still_work,
			_test_painted, _test_old_colliders, _test_threads, _test_groups, _test_group_reasons, _test_group_kinds,
			_test_freed_collider, _test_exceptions]:
		await _start_level()
		await test.call()
	await _start_level()
	await _run_native_tests(_level, WALL)
	_level.free()


## An empty level. Everything after it happens before the next physics step.
func _start_level() -> void:
	if _level != null:
		_level.free()
	_level = Node2D.new()
	add_child(_level)
	await get_tree().physics_frame


func _add_wall(at: Vector2, group: StringName = &"") -> StaticBody2D:
	var wall: StaticBody2D = WALL.instantiate()
	wall.position = at
	if group != &"":
		wall.add_to_group(group)
	_level.add_child(wall)
	return wall


func _add_row(y: float, group: StringName = &"") -> Array[StaticBody2D]:
	var row: Array[StaticBody2D] = []
	for column: int in 3:
		row.append(_add_wall(Vector2(column * 32, y), group))
	return row


func _add_chunk(groups: Array[StringName] = []) -> CollisionChunk2D:
	var chunk := CollisionChunk2D.new()
	chunk.size = Vector2(2000, 2000)
	chunk.collider_groups = groups
	_level.add_child(chunk)
	return chunk


## The chunk is built before the next physics step, and the step hands its shapes over.
func _settle() -> void:
	await get_tree().physics_frame
	await get_tree().physics_frame


func _get_hit(at: Vector2) -> Dictionary:
	var query := PhysicsPointQueryParameters2D.new()
	query.position = at
	var hits: Array[Dictionary] = _level.get_world_2d().direct_space_state.intersect_point(query, 1)
	return {} if hits.is_empty() else hits[0]


func _hit(at: Vector2) -> Object:
	return _get_hit(at).get("collider")


# REQ-22
func _test_properties() -> void:
	var chunk := CollisionChunk2D.new()
	expect_equal(chunk.enabled, true, "REQ-22: enabled by default")
	expect_equal(chunk.size, Vector2(1024, 1024), "REQ-22: size by default")
	expect_equal(chunk.bake_polygons, false, "REQ-22: bake_polygons by default")
	expect_equal(chunk.collider_groups.size(), 0, "REQ-22: collider_groups by default")
	chunk.collider_groups = [&"wood"]
	chunk.collider_groups.append(&"stone")
	expect_equal(chunk.collider_groups.size(), 1, "REQ-22: the returned list is a copy")
	expect_equal(chunk.get_merged_bodies().size(), 0, "REQ-22: nothing is merged outside the tree")
	chunk.free()


# REQ-1
func _test_one_collider() -> void:
	var row: Array[StaticBody2D] = _add_row(0)
	var chunk: CollisionChunk2D = _add_chunk()
	await chunk.baked
	await _settle()
	expect_equal(chunk.get_merged_bodies().size(), 3, "REQ-1: three walls are merged")
	expect_equal(chunk.get_shape_count(), 1, "REQ-1: one shape is left")
	expect_equal(chunk.get_skipped_bodies().size(), 0, "REQ-1: no wall stays single")
	expect_equal(chunk.get_skip_reason(row[0]), CollisionChunk2D.SKIP_REASON_NONE, "REQ-1: no reason for a merged wall")
	expect_equal(_hit(Vector2(1, 1)), chunk, "REQ-1: a hit returns the chunk")


# REQ-3
func _test_hollow_ring() -> void:
	for column: int in 5:
		for line: int in 5:
			if column in [0, 4] or line in [0, 4]:
				_add_wall(Vector2(column, line) * 32)
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_merged_bodies().size(), 16, "REQ-3: the ring is merged")
	expect(chunk.get_shape_count() < 16, "REQ-3: fewer shapes than walls")
	expect_equal(_hit(Vector2(65, 65)), null, "REQ-3: the middle is empty")
	expect_equal(_hit(Vector2(33, 33)), null, "REQ-3: the inner corner is empty")
	expect_equal(_hit(Vector2(1, 1)), chunk, "REQ-3: the ring is solid")


# REQ-4
func _test_kinds() -> void:
	_add_row(0)
	var ice := PhysicsMaterial.new()
	ice.friction = 0.25
	ice.bounce = 0.5
	for wall: StaticBody2D in _add_row(32):
		wall.collision_layer = 3
		wall.collision_mask = 4
		wall.physics_material_override = ice
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_shape_count(), 2, "REQ-4: two kinds of walls do not mix")
	var plain: RID = _get_hit(Vector2(1, 1)).get("rid", RID())
	var slippery: RID = _get_hit(Vector2(1, 33)).get("rid", RID())
	expect_equal(PhysicsServer2D.body_get_collision_layer(plain), 1, "REQ-4: layer of the first kind")
	expect_equal(PhysicsServer2D.body_get_collision_layer(slippery), 3, "REQ-4: layer of the second kind")
	expect_equal(PhysicsServer2D.body_get_collision_mask(slippery), 4, "REQ-4: mask of the second kind")
	expect_equal(PhysicsServer2D.body_get_param(plain, PhysicsServer2D.BODY_PARAM_FRICTION), 1.0, "REQ-4: friction of the first kind")
	expect_equal(PhysicsServer2D.body_get_param(slippery, PhysicsServer2D.BODY_PARAM_FRICTION), 0.25, "REQ-4: friction of the second kind")
	expect_equal(PhysicsServer2D.body_get_param(slippery, PhysicsServer2D.BODY_PARAM_BOUNCE), 0.5, "REQ-4: bounce of the second kind")


# REQ-5
func _test_tagged() -> void:
	_add_row(0)
	var walls: Array[StaticBody2D] = _add_row(32)
	walls.append(_add_wall(Vector2(96, 32)))
	walls.append(_add_wall(Vector2(128, 32), &"wood"))
	var script := GDScript.new()
	script.source_code = "extends StaticBody2D\n"
	script.reload()
	walls[0].set_script(script)
	walls[1].set_meta(&"damage", 3)
	walls[2].node_tags = 1
	walls[3].tree_exited.connect(func() -> void: pass)
	walls[4].set_script(script)
	var chunk: CollisionChunk2D = _add_chunk([&"wood"])
	await _settle()
	var names: Array[String] = ["a script", "metadata", "a node tag", "a signal", "a script in a listed group"]
	for i: int in walls.size():
		expect_equal(chunk.get_skip_reason(walls[i]), CollisionChunk2D.SKIP_REASON_TAGGED, "REQ-5: reason of a wall with %s" % names[i])
		expect_equal(_hit(Vector2(i * 32 + 1, 33)), walls[i], "REQ-5: own collider of a wall with %s" % names[i])
	expect_equal(chunk.get_merged_bodies().size(), 3, "REQ-5: the others are merged")


# REQ-6
func _test_shapes() -> void:
	_add_row(0)
	var walls: Array[StaticBody2D] = _add_row(32)
	walls.append(_add_wall(Vector2(96, 32)))
	walls.append(_add_wall(Vector2(128, 32)))
	walls[0].get_node(^"CollisionShape2D").shape = CircleShape2D.new()
	walls[1].get_node(^"CollisionShape2D").shape = SegmentShape2D.new()
	walls[2].get_node(^"CollisionShape2D").one_way_collision = true
	walls[3].constant_linear_velocity = Vector2(50, 0)
	walls[4].get_node(^"CollisionShape2D").disabled = true
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_skip_reason(walls[0]), CollisionChunk2D.SKIP_REASON_SHAPE, "REQ-6: a round shape")
	expect_equal(chunk.get_skip_reason(walls[1]), CollisionChunk2D.SKIP_REASON_SHAPE, "REQ-6: a line")
	expect_equal(chunk.get_skip_reason(walls[2]), CollisionChunk2D.SKIP_REASON_ONE_WAY, "REQ-6: a one-way platform")
	expect_equal(chunk.get_skip_reason(walls[3]), CollisionChunk2D.SKIP_REASON_SURFACE_VELOCITY, "REQ-6: a conveyor belt")
	expect_equal(chunk.get_skip_reason(walls[4]), CollisionChunk2D.SKIP_REASON_DISABLED, "REQ-6: a switched-off shape")
	expect_equal(chunk.get_skipped_bodies().size(), 5, "REQ-6: all five are in the list")
	expect_equal(chunk.get_merged_bodies().size(), 3, "REQ-6: the others are merged")


# REQ-8
func _test_two_areas() -> void:
	var row: Array[StaticBody2D] = _add_row(0)
	var first: CollisionChunk2D = _add_chunk()
	var second: CollisionChunk2D = _add_chunk()
	var outside: StaticBody2D = _add_wall(Vector2(1010, 0))
	await _settle()
	expect_equal(first.get_merged_bodies().size(), 3, "REQ-8: the first chunk in the tree has the walls")
	expect_equal(second.get_merged_bodies().size(), 0, "REQ-8: the second one has none")
	expect_equal(second.get_skip_reason(row[1]), CollisionChunk2D.SKIP_REASON_OTHER_CHUNK, "REQ-8: the second one tells why")
	expect_equal(_hit(Vector2(33, 1)), first, "REQ-8: a hit returns the first one")
	expect_equal(first.get_skip_reason(outside), CollisionChunk2D.SKIP_REASON_OUTSIDE, "REQ-8: the center decides")
	expect_equal(_hit(Vector2(996, 1)), outside, "REQ-8: a wall on the border is not cut")


# REQ-9
func _test_never_missing() -> void:
	_add_row(0)
	var chunk: CollisionChunk2D = _add_chunk()
	await get_tree().physics_frame
	expect_equal(_hit(Vector2(33, 1)), chunk, "REQ-9: merged before the first physics step")
	var is_solid: bool = true
	for step: int in 10:
		chunk.enabled = not chunk.enabled
		await get_tree().physics_frame
		is_solid = is_solid and _hit(Vector2(33, 1)) != null
	expect(is_solid, "REQ-9: solid in every step while the chunk is switched")


# REQ-10
func _test_changes() -> void:
	var row: Array[StaticBody2D] = _add_row(0)
	row.append(_add_wall(Vector2(96, 0)))
	row.append(_add_wall(Vector2(128, 0)))
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	row[4].position = Vector2(128, 200)
	row[2].queue_free()
	await _settle()
	expect_equal(_hit(Vector2(129, 1)), null, "REQ-10: nothing is left where the moved wall was")
	expect_equal(_hit(Vector2(129, 201)), row[4], "REQ-10: the moved wall is solid at its new place")
	expect_equal(chunk.get_skip_reason(row[4]), CollisionChunk2D.SKIP_REASON_CHANGED, "REQ-10: reason of the moved wall")
	expect_equal(_hit(Vector2(65, 1)), null, "REQ-10: nothing is left where the freed wall was")
	expect_equal(_hit(Vector2(33, 1)), chunk, "REQ-10: the neighbors stay merged")


# REQ-12
func _test_new_wall() -> void:
	_add_row(0)
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	var wall: StaticBody2D = _add_wall(Vector2(96, 0))
	await _settle()
	expect_equal(_hit(Vector2(97, 1)), wall, "REQ-12: a new wall works at once")
	expect_equal(chunk.get_skip_reason(wall), CollisionChunk2D.SKIP_REASON_OUTSIDE, "REQ-12: it is new since the last build")
	chunk.bake()
	await _settle()
	expect_equal(_hit(Vector2(97, 1)), chunk, "REQ-12: bake() merges it")
	expect_equal(chunk.get_shape_count(), 1, "REQ-12: still one shape")


# REQ-13
func _test_switch_off() -> void:
	var row: Array[StaticBody2D] = _add_row(0)
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	chunk.enabled = false
	await _settle()
	expect_equal(_hit(Vector2(33, 1)), row[1], "REQ-13: switched off, every wall has its own collider")
	expect_equal(chunk.get_shape_count(), 0, "REQ-13: no merged shape is left")
	chunk.enabled = true
	await _settle()
	expect_equal(_hit(Vector2(33, 1)), chunk, "REQ-13: switched on again")
	chunk.free()
	await _settle()
	expect_equal(_hit(Vector2(33, 1)), row[1], "REQ-13: the same with the chunk deleted")


# REQ-14
func _test_parts_still_work() -> void:
	var row: Array[StaticBody2D] = _add_row(0)
	var picture := Polygon2D.new()
	row[0].add_child(picture)
	var lamp := RigidBody2D.new()
	lamp.position = Vector2(32, 60)
	_level.add_child(lamp)
	var joint := PinJoint2D.new()
	joint.position = Vector2(32, 30)
	joint.disable_collision = false
	_level.add_child(joint)
	joint.node_a = joint.get_path_to(row[1])
	joint.node_b = joint.get_path_to(lamp)
	var chunk: CollisionChunk2D = _add_chunk()
	for step: int in 30:
		await get_tree().physics_frame
	expect_equal(chunk.get_merged_bodies().size(), 3, "REQ-14: walls with a picture and a joint are merged")
	expect(picture.is_visible_in_tree(), "REQ-14: the picture is visible")
	expect(lamp.position.distance_to(Vector2(32, 60)) < 5.0, "REQ-14: the joint holds the lamp")
	var geometry := NavigationMeshSourceGeometryData2D.new()
	NavigationServer2D.parse_source_geometry_data(NavigationPolygon.new(), geometry, _level)
	expect_equal(geometry.get_obstruction_outlines().size(), 3, "REQ-14: the walls count for the navigation")


# REQ-15
func _test_painted() -> void:
	var wall := StaticBody2D.new()
	var painted := Polygon2D.new()
	painted.polygon = PackedVector2Array([Vector2(0, 0), Vector2(64, 0), Vector2(64, 64), Vector2(0, 64)])
	wall.add_child(painted)
	_level.add_child(wall)
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(_hit(Vector2(33, 33)), null, "REQ-15: a painted wall is not solid by default")
	chunk.bake_polygons = true
	chunk.bake()
	await _settle()
	expect_equal(_hit(Vector2(33, 33)), chunk, "REQ-15: it is solid on request")


# REQ-16
func _test_old_colliders() -> void:
	expect_equal(_save_wall(0), OK, "REQ-16: save the wall scene")
	for column: int in 3:
		var wall: Node2D = ResourceLoader.load(WALL_FILE).instantiate()
		wall.position = Vector2(column * 32, 0)
		wall.add_to_group(&"wood", true)
		_level.add_child(wall)
		wall.owner = _level
	var chunk: CollisionChunk2D = _add_chunk([&"wood"])
	chunk.name = "Chunk"
	chunk.owner = _level
	await _settle()
	expect_equal(chunk.get_shape_count(), 1, "REQ-16: merged before the level is saved")
	var packed := PackedScene.new()
	expect_equal(packed.pack(_level), OK, "REQ-16: pack the running level")
	expect_equal(packed.get_state().get_node_count(), 5, "REQ-16: the collider of the group is not saved")
	expect_equal(ResourceSaver.save(packed, LEVEL_FILE), OK, "REQ-16: save the level")

	expect_equal(_save_wall(200), OK, "REQ-16: change the wall scene")
	await _start_level()
	var changed: PackedScene = ResourceLoader.load(LEVEL_FILE, "", ResourceLoader.CACHE_MODE_IGNORE_DEEP)
	var level: Node = changed.instantiate()
	_level.add_child(level)
	await _settle()
	expect_equal(_hit(Vector2(33, 1)), null, "REQ-16: no old collider is left")
	var collider := _hit(Vector2(33, 201)) as Node
	expect(collider != null and collider.get_parent() == level.get_node(^"Chunk"), "REQ-16: the changed wall is merged at its new place")
	DirAccess.remove_absolute(LEVEL_FILE)
	DirAccess.remove_absolute(WALL_FILE)


func _save_wall(shape_y: float) -> Error:
	var wall: Node = WALL.instantiate()
	wall.get_node(^"CollisionShape2D").position.y = shape_y
	var packed := PackedScene.new()
	packed.pack(wall)
	wall.free()
	return ResourceSaver.save(packed, WALL_FILE)


# REQ-23
func _test_threads() -> void:
	_add_row(0)
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(ProjectSettings.get_setting("physics/2d/run_on_separate_thread"), false, "REQ-23: physics on the main thread")
	expect_equal(ProjectSettings.get_setting("threading/worker_pool/max_threads"), 1, "REQ-23: as few threads as possible")
	expect_equal(chunk.get_shape_count(), 1, "REQ-23: merged on the main thread")


# REQ-24
func _test_groups() -> void:
	_add_row(0, &"wood")
	_add_row(32, &"stone")
	_add_row(64)
	var chunk: CollisionChunk2D = _add_chunk([&"wood", &"stone"])
	await _settle()
	var wood := _hit(Vector2(1, 1)) as StaticBody2D
	var stone := _hit(Vector2(1, 33)) as StaticBody2D
	if not expect(wood != null and stone != null, "REQ-24: a hit on a group returns a StaticBody2D"):
		return
	expect(wood.is_in_group(&"wood") and not wood.is_in_group(&"stone"), "REQ-24: a hit tells the group wood")
	expect(stone.is_in_group(&"stone") and not stone.is_in_group(&"wood"), "REQ-24: a hit tells the group stone")
	expect_equal(_hit(Vector2(65, 1)), wood, "REQ-24: one collider for all walls of a group")
	expect_equal(_hit(Vector2(1, 65)), chunk, "REQ-24: without a group, a hit returns the chunk")
	expect_equal(wood.get_parent(), chunk, "REQ-24: the collider is below the chunk")
	expect_equal(chunk.get_child_count(), 0, "REQ-24: but hidden")
	expect_equal(get_tree().get_nodes_in_group(&"wood").size(), 4, "REQ-24: three walls and the collider are in the group")
	expect_equal(chunk.get_merged_bodies().size(), 9, "REQ-24: merged walls of all groups")
	expect_equal(chunk.get_shape_count(), 3, "REQ-24: shapes of all groups")


# REQ-25
func _test_group_reasons() -> void:
	var wood: Array[StaticBody2D] = _add_row(0, &"wood")
	wood[2].add_to_group(&"stone")
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_skip_reason(wood[0]), CollisionChunk2D.SKIP_REASON_GROUP, "REQ-25: with an empty list, the group stays single")
	expect_equal(_hit(Vector2(1, 1)), wood[0], "REQ-25: it keeps its own collider")
	chunk.collider_groups = [&"wood", &"stone"]
	chunk.bake()
	await _settle()
	expect_equal(chunk.get_skip_reason(wood[0]), CollisionChunk2D.SKIP_REASON_NONE, "REQ-25: a listed group is merged")
	expect_equal(chunk.get_skip_reason(wood[2]), CollisionChunk2D.SKIP_REASON_GROUP, "REQ-25: a wall in two listed groups stays single")
	expect_equal(_hit(Vector2(65, 1)), wood[2], "REQ-25: it keeps its own collider too")


# REQ-26
func _test_group_kinds() -> void:
	_add_row(0, &"wood")
	var ice := PhysicsMaterial.new()
	ice.friction = 0.25
	for wall: StaticBody2D in _add_row(32, &"wood"):
		wall.collision_layer = 3
		wall.physics_material_override = ice
	_add_chunk([&"wood"])
	await _settle()
	var plain := _hit(Vector2(1, 1)) as StaticBody2D
	var slippery := _hit(Vector2(1, 33)) as StaticBody2D
	if not expect(plain != null and slippery != null and plain != slippery, "REQ-26: one collider per kind"):
		return
	expect(plain.is_in_group(&"wood") and slippery.is_in_group(&"wood"), "REQ-26: both tell the group")
	expect_equal(plain.collision_layer, 1, "REQ-26: layer of the first kind")
	expect_equal(slippery.collision_layer, 3, "REQ-26: layer of the second kind")
	expect_equal(slippery.physics_material_override, ice, "REQ-26: material of the second kind")


# REQ-27
func _test_freed_collider() -> void:
	var wood: Array[StaticBody2D] = _add_row(0, &"wood")
	var chunk: CollisionChunk2D = _add_chunk([&"wood"])
	await _settle()
	var collider := _hit(Vector2(33, 1)) as StaticBody2D
	if not expect(collider != null and collider != wood[1], "REQ-27: the group has a collider"):
		return
	collider.queue_free()
	await get_tree().physics_frame
	expect_equal(_hit(Vector2(33, 1)), wood[1], "REQ-27: the wall is solid again in the next step")
	expect_equal(chunk.get_skip_reason(wood[1]), CollisionChunk2D.SKIP_REASON_CHANGED, "REQ-27: reason of the wall")


# REQ-31
func _test_exceptions() -> void:
	var row: Array[StaticBody2D] = _add_row(0)
	row.append(_add_wall(Vector2(96, 0)))
	var player := CharacterBody2D.new()
	_level.add_child(player)
	player.add_collision_exception_with(row[3])
	var lamp := RigidBody2D.new()
	lamp.position = Vector2(0, 60)
	_level.add_child(lamp)
	var joint := PinJoint2D.new()
	_level.add_child(joint)
	joint.node_a = joint.get_path_to(row[0])
	joint.node_b = joint.get_path_to(lamp)
	var chunk: CollisionChunk2D = _add_chunk()
	await _settle()
	expect_equal(chunk.get_skip_reason(row[3]), CollisionChunk2D.SKIP_REASON_TAGGED, "REQ-31: a wall the player passes through")
	expect_equal(chunk.get_skip_reason(row[0]), CollisionChunk2D.SKIP_REASON_TAGGED, "REQ-31: a wall with a joint")
	expect_equal(chunk.get_merged_bodies().size(), 2, "REQ-31: the others are merged")
