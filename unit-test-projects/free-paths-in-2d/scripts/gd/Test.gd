extends "res://scripts/gd/TestNative.gd"
## Test of Free Paths in 2D (PathGraph2D, WaypointGraph2D), one function for each requirement.
## Same tests as scripts/cs/Test.cs. The names for C++ are checked in scripts/gd/TestNative.gd.
## No threads, and files only in user://, so the project also runs in a web export (REQ-25).

const VILLAGE_PATH := "res://resources/village_roads.tres"
const GATE := Vector2(96, 320)
const CROSSROADS := Vector2(288, 320)
const CLIFF := Vector2(288, 160)
const BRIDGE := Vector2(480, 320)
const SHOP := Vector2(672, 320)
const FORD := Vector2(480, 480)
## Beside the road from the gate to the crossroads. The nearest place of the road is ROADSIDE.
const GUARD := Vector2(150, 350)
const ROADSIDE := Vector2(150, 320)


## Collects the messages of the errors and warnings, from any thread.
class ErrorCatcher:
	extends Logger
	var messages: PackedStringArray = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		messages.append(code if rationale.is_empty() else rationale) # A warning has its text in code.
		_mutex.unlock()


func _run_tests() -> void:
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	_run_native_tests()
	_test_one_way()
	_test_slow_point()
	_test_closed_point()
	_test_saved_graph()
	_test_numbers()
	_test_way_between_positions()
	_test_nearest_place()
	_test_no_way()
	_test_close_and_open()
	_test_shared_file()
	_test_moved_node()
	_test_build_by_script()
	OS.remove_logger(catcher)
	expect_equal(catcher.messages, PackedStringArray(), "no error and no warning in all checks")


## A copy of the village, so that no check changes the file of the next one.
func _village() -> WaypointGraph2D:
	return load(VILLAGE_PATH).duplicate()


## A node in the scene tree. The check frees it.
func _roads(graph: WaypointGraph2D) -> PathGraph2D:
	var roads := PathGraph2D.new()
	roads.name = "Roads"
	roads.graph = graph
	add_child(roads)
	return roads


func _expect_way(way: PackedVector2Array, expected: PackedVector2Array, message: String) -> void:
	var same: bool = way.size() == expected.size()
	for i: int in mini(way.size(), expected.size()):
		same = same and way[i].is_equal_approx(expected[i])
	expect(same, "%s (expected %s, got %s)" % [message, expected, way])


func _test_one_way() -> void:
	var village := _village()
	expect(village.are_points_connected(1, 2, false), "REQ-5: from the gate to the crossroads")
	expect(village.are_points_connected(2, 1, false), "REQ-5: and back")
	expect(village.are_points_connected(3, 5, false), "REQ-5: from the cliff down to the shop")
	expect(not village.are_points_connected(5, 3, false), "REQ-5: not up again")
	expect(village.are_points_connected(5, 3), "REQ-5: connected in any direction")
	var roads := _roads(village)
	_expect_way(roads.get_global_path(CLIFF, SHOP), [CLIFF, SHOP], "REQ-5: the way jumps down")
	_expect_way(roads.get_global_path(SHOP, CLIFF), [SHOP, BRIDGE, CROSSROADS, CLIFF], "REQ-5: the way back goes around")
	roads.free()


func _test_slow_point() -> void:
	var village := _village()
	var roads := _roads(village)
	expect_equal(village.get_point_weight_scale(6), 3.0, "REQ-6: the ford is slow")
	village.set_point_disabled(4)
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, CROSSROADS, CLIFF, SHOP], "REQ-6: the way avoids the slow ford")
	village.set_point_weight_scale(6, 1.0)
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, CROSSROADS, FORD, SHOP], "REQ-6: with the normal weight the ford is the shortest way")
	roads.free()


func _test_closed_point() -> void:
	var village := _village()
	var roads := _roads(village)
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, CROSSROADS, BRIDGE, SHOP], "REQ-7: the open bridge is the shortest way")
	village.set_point_disabled(4)
	expect(village.is_point_disabled(4), "REQ-7: the bridge is closed in the graph")
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, CROSSROADS, CLIFF, SHOP], "REQ-7: closed bridge, the way takes the cliff")
	_expect_way(roads.get_global_path(SHOP, GATE), [SHOP, FORD, CROSSROADS, GATE], "REQ-7: the way back takes the ford")
	_expect_way(roads.get_global_path(BRIDGE, GATE), [BRIDGE, CROSSROADS, GATE], "REQ-7: a unit walks off the closed bridge")
	roads.free()


func _test_saved_graph() -> void:
	var expected: Dictionary = {
		"connections": PackedInt32Array([1, 2, 2, 3, 2, 4, 4, 5, 2, 6, 6, 5]),
		"disabled": PackedInt32Array(),
		"ids": PackedInt32Array([1, 2, 3, 4, 5, 6]),
		"next_id": 7,
		"one_way_connections": PackedInt32Array([3, 5]),
		"positions": PackedVector2Array([GATE, CROSSROADS, CLIFF, BRIDGE, SHOP, FORD]),
		"weight_scales": PackedFloat32Array([1, 1, 1, 1, 1, 3]),
	}
	expect_equal(load(VILLAGE_PATH).get("_data"), expected, "REQ-8: village_roads.tres has the points and connections of the guide")

	var village := _village()
	village.set_point_disabled(4)
	expected = village.get("_data")
	expect_equal(ResourceSaver.save(village, "user://roads.tres"), OK, "REQ-8: save the graph in a file of its own")
	var from_file: WaypointGraph2D = ResourceLoader.load("user://roads.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(from_file.get("_data"), expected, "REQ-8: the file comes back the same")

	var roads := _roads(village)
	var scene := PackedScene.new()
	expect_equal(scene.pack(roads), OK, "REQ-8: pack the scene")
	roads.free()
	expect_equal(ResourceSaver.save(scene, "user://roads.tscn"), OK, "REQ-8: save the graph in the scene")
	var from_scene: PackedScene = ResourceLoader.load("user://roads.tscn", "", ResourceLoader.CACHE_MODE_IGNORE)
	var loaded: PathGraph2D = from_scene.instantiate()
	expect_equal(loaded.graph.get("_data"), expected, "REQ-8: the scene comes back the same")
	loaded.free()
	DirAccess.remove_absolute("user://roads.tres")
	DirAccess.remove_absolute("user://roads.tscn")


func _test_numbers() -> void:
	var village := _village()
	village.remove_point(4)
	expect_equal(village.get_point_ids(), PackedInt64Array([1, 2, 3, 5, 6]), "REQ-9: the other points keep their numbers")
	expect_equal(village.get_point_position(5), SHOP, "REQ-9: number 5 is still the shop")
	expect_equal(village.add_point(BRIDGE), 7, "REQ-9: a new point gets a new number")
	village.remove_point(7)
	var copy: WaypointGraph2D = village.duplicate()
	expect_equal(copy.add_point(BRIDGE), 8, "REQ-9: a copy does not use the number of a deleted point")
	village.clear()
	expect_equal(village.get_point_count(), 0, "REQ-9: clear() removes all points")
	expect_equal(village.add_point(GATE), 8, "REQ-9: also after clear() the number is new")


func _test_way_between_positions() -> void:
	var roads := _roads(_village())
	_expect_way(roads.get_global_path(GUARD, SHOP), [ROADSIDE, CROSSROADS, BRIDGE, SHOP], "REQ-11: the way from the guard to the shop")
	roads.free()


func _test_nearest_place() -> void:
	var roads := _roads(_village())
	_expect_way(roads.get_global_path(GUARD, Vector2(250, 300)), [ROADSIDE, Vector2(250, 320)], "REQ-12: straight along one road")
	_expect_way(roads.get_global_path(Vector2(250, 300), GUARD), [Vector2(250, 320), ROADSIDE], "REQ-12: and back")
	_expect_way(roads.get_global_path(Vector2(400, 330), Vector2(600, 330)), [Vector2(400, 320), BRIDGE, Vector2(600, 320)], "REQ-12: over the bridge without walking back first")
	roads.free()


func _test_no_way() -> void:
	var roads := _roads(_village())
	roads.set_point_disabled(3)
	roads.set_point_disabled(4)
	roads.set_point_disabled(6)
	_expect_way(roads.get_global_path(GUARD, SHOP), [], "REQ-13: without a way the result is empty")
	_expect_way(roads.get_global_path(GUARD, SHOP, true), [ROADSIDE, CROSSROADS], "REQ-13: on request the way leads as far as possible")
	roads.free()


func _test_close_and_open() -> void:
	var roads := _roads(_village())
	roads.set_point_disabled(4)
	expect(roads.is_point_disabled(4), "REQ-14: the bridge is closed")
	expect(roads.get_astar().is_point_disabled(4), "REQ-14: also in the search")
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, CROSSROADS, CLIFF, SHOP], "REQ-14: the way takes the cliff")
	roads.set_point_disabled(4, false)
	expect(not roads.is_point_disabled(4), "REQ-14: the bridge is open again")
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, CROSSROADS, BRIDGE, SHOP], "REQ-14: the way takes the bridge")

	roads.set_point_disabled(4)
	var level := PackedScene.new()
	expect_equal(level.pack(roads), OK, "REQ-14: pack the level with the closed bridge")
	roads.free()
	var restarted: PathGraph2D = level.instantiate()
	add_child(restarted)
	expect(not restarted.is_point_disabled(4), "REQ-14: after a restart the bridge is open as drawn")
	restarted.free()


func _test_shared_file() -> void:
	var village := _village()
	var drawn: Dictionary = village.get("_data")
	var first := _roads(village)
	var second := _roads(village)
	first.set_point_disabled(4)
	expect(first.is_point_disabled(4), "REQ-15: closed for the first node")
	expect(not second.is_point_disabled(4), "REQ-15: open for the second node")
	_expect_way(second.get_global_path(GATE, SHOP), [GATE, CROSSROADS, BRIDGE, SHOP], "REQ-15: the second node still uses the bridge")
	expect(not village.is_point_disabled(4), "REQ-15: open in the graph")
	expect_equal(village.get("_data"), drawn, "REQ-15: the graph is unchanged")
	first.free()
	second.free()


func _test_moved_node() -> void:
	var level := Node2D.new()
	level.position = Vector2(500, -200)
	add_child(level)
	var roads := PathGraph2D.new()
	roads.graph = _village()
	roads.position = Vector2(40, 30)
	roads.rotation_degrees = 30
	roads.scale = Vector2(2, 2)
	level.add_child(roads)
	var expected: PackedVector2Array = []
	for place: Vector2 in [ROADSIDE, CROSSROADS, BRIDGE, SHOP]:
		expected.append(roads.to_global(place))
	_expect_way(roads.get_global_path(roads.to_global(GUARD), roads.to_global(SHOP)), expected, "REQ-16: the way fits the moved, rotated and scaled node")
	level.free()


func _test_build_by_script() -> void:
	var graph := WaypointGraph2D.new()
	var changes: Array[int] = [0]
	graph.changed.connect(func() -> void: changes[0] += 1)
	expect_equal(graph.add_point(GATE), 1, "REQ-17: the first point is number 1")
	expect_equal(graph.add_point(BRIDGE), 2, "REQ-17: the second point is number 2")
	expect_equal(graph.add_point(FORD, 3.0), 3, "REQ-17: a slow point")
	expect_equal(graph.get_point_weight_scale(1), 1.0, "REQ-17: the weight is 1 by default")
	expect_equal(graph.get_point_weight_scale(3), 3.0, "REQ-17: the weight of the slow point")
	graph.connect_points(1, 2)
	graph.connect_points(1, 3, false)
	expect_equal(changes[0], 5, "REQ-17: every change emits changed")
	expect_equal(graph.get_point_connections(1), PackedInt64Array([2, 3]), "REQ-17: the neighbors of the first point")
	expect_equal(graph.get_point_connections(3), PackedInt64Array(), "REQ-17: no neighbor against the one-way direction")

	graph.disconnect_points(1, 2, false)
	expect_equal(graph.get_point_connections(1), PackedInt64Array([3]), "REQ-17: one direction is removed")
	expect_equal(graph.get_point_connections(2), PackedInt64Array([1]), "REQ-17: the other direction stays")
	graph.disconnect_points(1, 2)
	expect(not graph.are_points_connected(1, 2), "REQ-17: the connection is removed")
	graph.set_point_position(3, SHOP)
	expect_equal(graph.get_point_position(3), SHOP, "REQ-17: a point is moved")
	graph.remove_point(2)
	expect(not graph.has_point(2), "REQ-17: a point is removed")
	expect_equal(graph.get_point_count(), 2, "REQ-17: two points are left")

	var roads := _roads(graph)
	_expect_way(roads.get_global_path(GATE, SHOP), [GATE, SHOP], "REQ-17: a way on the graph of the script")
	graph.connect_points(3, graph.add_point(FORD))
	_expect_way(roads.get_global_path(GATE, FORD), [GATE, SHOP, FORD], "REQ-17: the node sees a later change")
	roads.graph = _village()
	expect_equal(roads.get_astar().get_id_path(1, 5), PackedInt64Array([1, 2, 4, 5]), "REQ-17: the search has the numbers of the new graph")
	expect_equal(roads.graph.get_point_connections(2), PackedInt64Array([1, 3, 4, 6]), "REQ-17: the neighbors of the crossroads")
	roads.free()
