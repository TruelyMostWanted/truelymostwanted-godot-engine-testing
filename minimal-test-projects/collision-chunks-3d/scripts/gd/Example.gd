extends Node3D
## Example of Collision Chunks 3D: the dungeon of the wiki guide, its snippets in order. Same as scripts/cs/Example.cs.
## With a window it stays open and shows the merged boxes. scenes/wrong_groups.tscn is the same dungeon with a misspelled
## and an empty name in the list, for a look in the editor.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Collision-Chunks-3D


## The same as "Visible Collision Shapes" in the Debug menu. It has to be on before the walls enter the tree.
func _enter_tree() -> void:
	get_tree().debug_collisions_hint = true


func _ready() -> void:
	var chunk: CollisionChunk3D = $CollisionChunk3D

	# 3. See what stayed single.
	await chunk.baked
	_print_numbers("start")
	for body: StaticBody3D in chunk.get_skipped_bodies():
		print(body.name, " stays single: ", chunk.get_skip_reason(body))

	# 4. Merge walls by group. The scene has the list already, this is the way with a script.
	merge_floors()
	await chunk.baked

	# 5. Find out what was hit.
	await _wait_for_physics(2)
	for wall: Node3D in [$Walls/Plate1, $Walls/Plank1, $Walls/Block1, $Walls/Door]:
		print(wall.name, ": ", get_hit_text(wall.position))
	paint_wood(Color.SANDY_BROWN)

	# 6. Break, move and add walls. The ball flies through the hole.
	$Walls/Block9.queue_free()
	await chunk.baked
	_print_numbers("a block broke")
	$Ball.freeze = false
	$Ball.linear_velocity = Vector3(0, 2, -12)
	await _wait_for_physics(40)
	print("the ball flew through the hole: ", $Ball.position.z < -3.0)
	build_wall(Vector3(0.5, 0.5, -1.5))
	build_wall(Vector3(1.5, 0.5, -1.5))
	await chunk.baked
	_print_numbers("two new walls")

	if DisplayServer.get_name() == "headless":
		get_tree().quit()


func merge_floors() -> void:
	var chunk: CollisionChunk3D = $CollisionChunk3D
	chunk.collider_groups = [&"wood", &"stone"]
	chunk.bake()


func get_hit_text(at: Vector3) -> String:
	var query := PhysicsPointQueryParameters3D.new()
	query.position = at
	var hits: Array[Dictionary] = get_world_3d().direct_space_state.intersect_point(query, 1)
	if hits.is_empty():
		return "nothing"
	var collider: Node = hits[0].collider
	if collider.is_in_group(&"wood"):
		return "a step on wood"
	elif collider.is_in_group(&"stone"):
		return "a step on stone"
	elif collider.is_in_group(&"doors"):
		return "a door"
	elif collider is CollisionChunk3D:
		return "a wall without a group"
	return "something else"


func paint_wood(color: Color) -> void:
	for wall: Node in get_tree().get_nodes_in_group(&"wood"):
		if wall.get_parent() is CollisionChunk3D:
			continue # The collider of the group.
		wall.get_node("Mesh").set_instance_shader_parameter(&"tint", color)


func build_wall(at: Vector3) -> void:
	var wall: StaticBody3D = preload("res://collision-chunks-3d/resources/wall.tscn").instantiate()
	wall.position = at
	$Walls.add_child(wall)
	$CollisionChunk3D.bake()


func _print_numbers(title: String) -> void:
	var chunk: CollisionChunk3D = $CollisionChunk3D
	print(title, ": ", chunk.get_merged_bodies().size(), " walls, ", chunk.get_shape_count(), " shapes")


func _wait_for_physics(step_count: int) -> void:
	for step: int in step_count:
		await get_tree().physics_frame
