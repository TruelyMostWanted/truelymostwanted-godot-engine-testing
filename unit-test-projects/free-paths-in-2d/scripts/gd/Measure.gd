extends Node
## Measures PathGraph2D.get_global_path() with 1,000 points and 1,935 connections, next to AStar2D.get_point_path() (REQ-23).
## Prints Expected | Measured and never fails a run. Expected values: the CONCEPT of issue #933.

const COLUMNS: int = 40
const ROWS: int = 25
const DISTANCE: float = 64.0
const CALLS: int = 1000


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build(), ", ", OS.get_name(), ", ", OS.get_processor_name())
	var graph := _grid()
	var roads := PathGraph2D.new()
	roads.graph = graph
	add_child(roads)

	# The same places for every run. Most of them are between two points.
	var random := RandomNumberGenerator.new()
	random.seed = 933
	var places: PackedVector2Array = []
	for _i: int in CALLS + 1:
		places.append(Vector2(random.randf_range(0, (COLUMNS - 1) * DISTANCE), random.randf_range(0, (ROWS - 1) * DISTANCE)))
	var astar: AStar2D = roads.get_astar() # Builds the search, so that no measured call does.
	var connections: int = 0
	for id: int in graph.get_point_ids():
		connections += graph.get_point_connections(id).size()
	@warning_ignore("integer_division")
	print("graph: ", graph.get_point_count(), " points, ", connections / 2, " connections")

	var points: PackedInt64Array = []
	for place: Vector2 in places:
		points.append(astar.get_closest_point(place))
	var start: int = Time.get_ticks_usec()
	for i: int in CALLS:
		astar.get_point_path(points[i], points[i + 1])
	print("AStar2D.get_point_path(): ", _mean_msec(start), " ms, the baseline")

	start = Time.get_ticks_usec()
	for i: int in CALLS:
		roads.get_global_path(places[i], places[i + 1])
	print("get_global_path(), any two places: at most 0.2 ms | ", _mean_msec(start), " ms")

	# The longest way, from the middle of the first connection to the middle of the last one.
	var from := Vector2(DISTANCE / 2, 0)
	var to := Vector2((COLUMNS - 1.5) * DISTANCE, (ROWS - 1) * DISTANCE)
	start = Time.get_ticks_usec()
	for _i: int in CALLS:
		roads.get_global_path(from, to)
	print("get_global_path(), from corner to corner: at most 0.2 ms | ", _mean_msec(start), " ms")

	# What the editor does on every mouse move while a point is dragged.
	start = Time.get_ticks_usec()
	for i: int in CALLS:
		graph.set_point_position(500, Vector2(i, 0))
		roads.get_astar()
	print("moving one point, then the next search is built: baseline first | ", _mean_msec(start), " ms")

	# A point that only the search has is gone after a rebuild.
	astar.add_point(100000, Vector2.ZERO)
	start = Time.get_ticks_usec()
	for i: int in CALLS:
		roads.set_point_disabled(500, i % 2 == 0)
	var closing: float = _mean_msec(start)
	var rebuilt: bool = not roads.get_astar().has_point(100000)
	print("closing one point: no rebuild | ", "rebuild" if rebuilt else "no rebuild", ", ", closing, " ms")
	get_tree().quit()


func _mean_msec(start: int) -> float:
	return snappedf((Time.get_ticks_usec() - start) / 1000.0 / CALLS, 0.0001)


func _grid() -> WaypointGraph2D:
	var graph := WaypointGraph2D.new()
	for row: int in ROWS:
		for column: int in COLUMNS:
			var id: int = graph.add_point(Vector2(column, row) * DISTANCE)
			if column > 0:
				graph.connect_points(id - 1, id)
			if row > 0:
				graph.connect_points(id - COLUMNS, id)
	return graph
