extends FeatureTest
## What a GDExtension binds to: names, arguments and types of shared cells, read from ClassDB. No native build is needed.
## Base of scripts/gd/Test.gd, which calls _run_native_tests().

## Method: [return type, [[argument name, type], ...], number of default arguments].
const NATIVE_CELLS_METHODS: Dictionary = {
	"set_cell": [TYPE_NIL, [["coords", TYPE_VECTOR2I], ["source_id", TYPE_INT], ["atlas_coords", TYPE_VECTOR2I], ["alternative_tile", TYPE_INT]], 3],
	"erase_cell": [TYPE_NIL, [["coords", TYPE_VECTOR2I]], 0],
	"clear": [TYPE_NIL, [], 0],
	"get_cell_source_id": [TYPE_INT, [["coords", TYPE_VECTOR2I]], 0],
	"get_cell_atlas_coords": [TYPE_VECTOR2I, [["coords", TYPE_VECTOR2I]], 0],
	"get_cell_alternative_tile": [TYPE_INT, [["coords", TYPE_VECTOR2I]], 0],
	"get_used_cells": [TYPE_ARRAY, [], 0],
	"get_used_rect": [TYPE_RECT2I, [], 0],
	"set_tile_map_data_from_array": [TYPE_NIL, [["tile_map_layer_data", TYPE_PACKED_BYTE_ARRAY]], 0],
	"get_tile_map_data_as_array": [TYPE_PACKED_BYTE_ARRAY, [], 0],
	"set_path_graph_neighbors": [TYPE_NIL, [["value", TYPE_DICTIONARY]], 0],
	"get_path_graph_neighbors": [TYPE_DICTIONARY, [], 0],
}
const NATIVE_LAYER_METHODS: Dictionary = {
	"set_shared_cells": [TYPE_NIL, [["value", TYPE_OBJECT]], 0],
	"get_shared_cells": [TYPE_OBJECT, [], 0],
	"copy_cells": [TYPE_OBJECT, [], 0],
}


func _run_native_tests() -> void:
	expect(ClassDB.can_instantiate(&"TileMapCells"), "native: TileMapCells can be created")
	expect_equal(ClassDB.get_parent_class(&"TileMapCells"), &"Resource", "native: base class")
	_native_test_methods(&"TileMapCells", NATIVE_CELLS_METHODS)
	_native_test_methods(&"TileMapLayer", NATIVE_LAYER_METHODS)
	_native_test_property(&"TileMapCells", "tile_map_data", TYPE_PACKED_BYTE_ARRAY)
	_native_test_property(&"TileMapCells", "path_graph_neighbors", TYPE_DICTIONARY)
	_native_test_property(&"TileMapLayer", "shared_cells", TYPE_OBJECT)


func _native_test_methods(type: StringName, expected: Dictionary) -> void:
	var found: Dictionary = {}
	for method: Dictionary in ClassDB.class_get_method_list(type, true):
		var arguments: Array = []
		for argument: Dictionary in method.args:
			arguments.append([argument.name, argument.type])
		found[method.name] = [method["return"].type, arguments, method.default_args.size()]
	for method_name: String in expected:
		expect_equal(found.get(method_name), expected[method_name], "native: %s.%s()" % [type, method_name])


func _native_test_property(type: StringName, property_name: String, expected: Variant.Type) -> void:
	var types: Array[int] = []
	for property: Dictionary in ClassDB.class_get_property_list(type, true):
		if property.name == property_name:
			types.append(property.type)
	expect(types.size() == 1 and types[0] == expected, "native: %s.%s" % [type, property_name])
