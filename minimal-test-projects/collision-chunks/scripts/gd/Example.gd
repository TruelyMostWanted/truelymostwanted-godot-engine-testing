extends Node2D
## Minimal example of Collision Chunks: the snippets of the wiki guide, in order.
## A floor of 12 walls in three materials, a painted ramp and a door. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Collision-Chunks


func _ready() -> void:
	var chunk: CollisionChunk2D = $CollisionChunk2D

	# 2. See what stayed single. The door is in a group that is not listed.
	await chunk.baked
	_print_numbers("start")
	for body: StaticBody2D in chunk.get_skipped_bodies():
		print(body.name, " stays single: ", chunk.get_skip_reason(body))

	# 4. Merge walls by group. The scene has the list already, this is the way with a script.
	merge_floors()
	await chunk.baked

	# 5. Find out what was hit.
	await _wait_for_physics()
	for wall: Node2D in [$Walls/Wall2, $Walls/Plank2, $Walls/Stone2, $Walls/Door]:
		print(wall.name, ": ", get_hit_text(wall.position))
	paint_wood(Color.SANDY_BROWN)

	# 6. Break, move and add walls.
	$Walls/Plank2.queue_free()
	await chunk.baked
	_print_numbers("a plank broke")
	build_wall(Vector2(96, 608))
	await chunk.baked
	_print_numbers("a new wall")

	get_tree().quit()


func merge_floors() -> void:
	var chunk: CollisionChunk2D = $CollisionChunk2D
	chunk.collider_groups = [&"wood", &"stone"]
	chunk.bake()


func get_hit_text(at: Vector2) -> String:
	var query := PhysicsPointQueryParameters2D.new()
	query.position = at
	var hits: Array[Dictionary] = get_world_2d().direct_space_state.intersect_point(query, 1)
	if hits.is_empty():
		return "nothing"
	var collider: Node = hits[0].collider
	if collider.is_in_group(&"wood"):
		return "a step on wood"
	elif collider.is_in_group(&"stone"):
		return "a step on stone"
	elif collider.is_in_group(&"doors"):
		return "a door"
	elif collider is CollisionChunk2D:
		return "a wall without a group"
	return "something else"


func paint_wood(color: Color) -> void:
	for wall: Node in get_tree().get_nodes_in_group(&"wood"):
		if wall.get_parent() is CollisionChunk2D:
			continue # The collider of the group.
		(wall as CanvasItem).modulate = color


func build_wall(at: Vector2) -> void:
	var wall: StaticBody2D = preload("res://collision-chunks/wall.tscn").instantiate()
	wall.position = at
	$Walls.add_child(wall)
	$CollisionChunk2D.bake()


func _print_numbers(title: String) -> void:
	var chunk: CollisionChunk2D = $CollisionChunk2D
	print(title, ": ", chunk.get_merged_bodies().size(), " walls, ", chunk.get_shape_count(), " shapes")


## A query sees the new shapes after the next physics step.
func _wait_for_physics() -> void:
	await get_tree().physics_frame
	await get_tree().physics_frame
