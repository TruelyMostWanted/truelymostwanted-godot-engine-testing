extends Node2D
## Minimal example of Free Paths in 2D: the snippets of the wiki guide, in order. The script of the guard.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Paths-In-2D
## "Draw the roads", "One-way, slow and closed" and "Try a way" are editor-only: their result is resources/village_roads.tres.
## Turn on "Visible Paths" in the Debug menu to see the roads. The yellow line is the way of the guard, drawn by this script.

# 7. Walk from level to level
var levels := {1: "res://levels/gate.tscn", 5: "res://levels/shop.tscn"}

# 4. Let the guard walk
@export var speed := 120.0
@onready var roads: PathGraph2D = $"../Roads"
@onready var shop: Marker2D = $"../Shop"
var way: PackedVector2Array


func _ready() -> void:
	var home := global_position
	find_way()
	print("Way to the shop: ", way)

	# 5. Close the bridge, when the guard is at the crossroads
	while way.size() > 2:
		await get_tree().process_frame
	_on_bridge_broken()
	print("Bridge broken: ", way)
	while not way.is_empty():
		await get_tree().process_frame
	print("Guard at the shop: ", global_position)
	print("Way back: ", roads.get_global_path(shop.global_position, home))
	global_position = home
	_on_bridge_repaired()
	print("Bridge repaired: ", way)

	# 6. If there is no way
	roads.set_point_disabled(3)
	roads.set_point_disabled(4)
	roads.set_point_disabled(6)
	print("No way: ", roads.get_global_path(global_position, shop.global_position))
	way = roads.get_global_path(global_position, shop.global_position, true)
	print("As far as possible: ", way)
	while not way.is_empty():
		await get_tree().process_frame
	roads.set_point_disabled(3, false)
	roads.set_point_disabled(6, false)

	# 7. Walk from level to level, the bridge is still closed
	print("Next levels after the crossroads: ", get_next_levels(2))
	print("Level of the shop: ", levels[5])

	# 8. Build a graph by script
	build_road([Vector2(96, 480), Vector2(288, 480), Vector2(672, 320)])
	print("Way on the new road: ", roads.get_global_path(Vector2(96, 480), shop.global_position))
	get_tree().quit()


# 4. Let the guard walk
func find_way() -> void:
	way = roads.get_global_path(global_position, shop.global_position)


func _process(delta: float) -> void:
	queue_redraw()
	if way.is_empty():
		return
	global_position = global_position.move_toward(way[0], speed * delta)
	if global_position.is_equal_approx(way[0]):
		way.remove_at(0)


# 5. Close the bridge
func _on_bridge_broken() -> void:
	roads.set_point_disabled(4)
	find_way()


func _on_bridge_repaired() -> void:
	roads.set_point_disabled(4, false)
	find_way()


# 7. Walk from level to level
func get_next_levels(current: int) -> Array[int]:
	var next: Array[int] = []
	for id in roads.graph.get_point_connections(current):
		if not roads.is_point_disabled(id):
			next.append(id)
	return next


# 8. Build a graph by script
func build_road(positions: PackedVector2Array) -> void:
	var graph := WaypointGraph2D.new()
	var last := -1
	for point in positions:
		var id := graph.add_point(point)
		if last != -1:
			graph.connect_points(last, id)
		last = id
	roads.graph = graph


# The yellow way in front of the guard, and the guard himself
func _draw() -> void:
	if not way.is_empty():
		var line := PackedVector2Array([Vector2.ZERO])
		for place in way:
			line.append(to_local(place))
		draw_polyline(line, Color.BLACK, 7.0)
		draw_polyline(line, Color(1.0, 0.84, 0.29), 4.0)
	draw_rect(Rect2(-8, -18, 16, 22), Color(0.7, 0.2, 0.2))
	draw_circle(Vector2(0, -24), 7.0, Color(0.95, 0.8, 0.65))
