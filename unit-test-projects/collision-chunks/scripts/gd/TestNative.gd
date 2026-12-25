extends FeatureTest
## The calls of the C++ examples of the guide: godot-cpp reaches the chunk only with is_class(), set() and call().
## Base of scripts/gd/Test.gd, which calls _run_native_tests().


# REQ-22
func _run_native_tests(level: Node2D, wall: PackedScene) -> void:
	for column: int in 3:
		var body: Node2D = wall.instantiate()
		body.position = Vector2(column * 32, 0)
		body.add_to_group(&"wood")
		level.add_child(body)
	var chunk: Node = ClassDB.instantiate(&"CollisionChunk2D")
	level.add_child(chunk)
	await Signal(chunk, &"baked")
	expect(chunk.is_class("CollisionChunk2D"), "REQ-22: C++ calls: the class is known by name")
	expect_equal(chunk.call(&"get_shape_count"), 0, "REQ-22: C++ calls: without a list, the group stays single")

	var groups: Array[StringName] = [&"wood", &"stone"]
	chunk.set(&"collider_groups", groups)
	chunk.call(&"bake")
	await Signal(chunk, &"baked")
	# The caller frees the level next: let the chunk finish its signal first.
	await get_tree().process_frame
	expect_equal(chunk.call(&"get_shape_count"), 1, "REQ-22: C++ calls: set() and bake() merge the group")
