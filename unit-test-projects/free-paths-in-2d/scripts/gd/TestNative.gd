extends FeatureTest
## What a GDExtension binds to: names, arguments and types of PathGraph2D and WaypointGraph2D, read from ClassDB. No native build is needed.
## Base of scripts/gd/Test.gd, which calls _run_native_tests().

## Method: [return type, [[argument name, type], ...], number of default arguments].
const NATIVE_NODE_METHODS: Dictionary = {
	"set_graph": [TYPE_NIL, [["graph", TYPE_OBJECT]], 0],
	"get_graph": [TYPE_OBJECT, [], 0],
	"get_astar": [TYPE_OBJECT, [], 0],
	"get_global_path": [TYPE_PACKED_VECTOR2_ARRAY, [["from", TYPE_VECTOR2], ["to", TYPE_VECTOR2], ["allow_partial_path", TYPE_BOOL]], 1],
	"set_point_disabled": [TYPE_NIL, [["id", TYPE_INT], ["disabled", TYPE_BOOL]], 1],
	"is_point_disabled": [TYPE_BOOL, [["id", TYPE_INT]], 0],
}
const NATIVE_GRAPH_METHODS: Dictionary = {
	"add_point": [TYPE_INT, [["position", TYPE_VECTOR2], ["weight_scale", TYPE_FLOAT]], 1],
	"remove_point": [TYPE_NIL, [["id", TYPE_INT]], 0],
	"clear": [TYPE_NIL, [], 0],
	"has_point": [TYPE_BOOL, [["id", TYPE_INT]], 0],
	"get_point_count": [TYPE_INT, [], 0],
	"get_point_ids": [TYPE_PACKED_INT64_ARRAY, [], 0],
	"set_point_position": [TYPE_NIL, [["id", TYPE_INT], ["position", TYPE_VECTOR2]], 0],
	"get_point_position": [TYPE_VECTOR2, [["id", TYPE_INT]], 0],
	"set_point_weight_scale": [TYPE_NIL, [["id", TYPE_INT], ["weight_scale", TYPE_FLOAT]], 0],
	"get_point_weight_scale": [TYPE_FLOAT, [["id", TYPE_INT]], 0],
	"set_point_disabled": [TYPE_NIL, [["id", TYPE_INT], ["disabled", TYPE_BOOL]], 1],
	"is_point_disabled": [TYPE_BOOL, [["id", TYPE_INT]], 0],
	"connect_points": [TYPE_NIL, [["id", TYPE_INT], ["to_id", TYPE_INT], ["bidirectional", TYPE_BOOL]], 1],
	"disconnect_points": [TYPE_NIL, [["id", TYPE_INT], ["to_id", TYPE_INT], ["bidirectional", TYPE_BOOL]], 1],
	"are_points_connected": [TYPE_BOOL, [["id", TYPE_INT], ["to_id", TYPE_INT], ["bidirectional", TYPE_BOOL]], 1],
	"get_point_connections": [TYPE_PACKED_INT64_ARRAY, [["id", TYPE_INT]], 0],
}


func _run_native_tests() -> void:
	expect(ClassDB.can_instantiate(&"PathGraph2D"), "native: PathGraph2D can be created")
	expect(ClassDB.can_instantiate(&"WaypointGraph2D"), "native: WaypointGraph2D can be created")
	expect_equal(ClassDB.get_parent_class(&"PathGraph2D"), &"Node2D", "native: base class of PathGraph2D")
	expect_equal(ClassDB.get_parent_class(&"WaypointGraph2D"), &"Resource", "native: base class of WaypointGraph2D")
	_native_test_methods(&"PathGraph2D", NATIVE_NODE_METHODS)
	_native_test_methods(&"WaypointGraph2D", NATIVE_GRAPH_METHODS)
	var types: Array[int] = []
	for property: Dictionary in ClassDB.class_get_property_list(&"PathGraph2D", true):
		if property.name == "graph":
			types.append(property.type)
	expect(types.size() == 1 and types[0] == TYPE_OBJECT, "native: PathGraph2D.graph")


func _native_test_methods(type: StringName, expected: Dictionary) -> void:
	var found: Dictionary = {}
	for method: Dictionary in ClassDB.class_get_method_list(type, true):
		var arguments: Array = []
		for argument: Dictionary in method.args:
			arguments.append([argument.name, argument.type])
		found[method.name] = [method["return"].type, arguments, method.default_args.size()]
	for method_name: String in expected:
		expect_equal(found.get(method_name), expected[method_name], "native: %s.%s()" % [type, method_name])
