extends FeatureTest
## Check of StarMap, the C++ class of the guide Draw Batches. Base of scripts/gd/Test.gd, which calls _test_star_map().
## StarMap comes from a GDExtension. Without it the check is skipped, so no script names the class directly.


## [param draw_node] draws a node into a viewport of its own and returns the picture and the number of draw calls.
func _test_star_map(draw_node: Callable) -> void:
	if not ClassDB.class_exists(&"StarMap"):
		print("  SKIP  StarMap (GDExtension not built)")
		return
	var star_map: Control = ClassDB.instantiate(&"StarMap")
	star_map.size = Vector2(200, 200)
	var drawing: RefCounted = await draw_node.call(star_map)
	expect(not drawing.image.is_invisible(), "StarMap in C++: the stars are drawn")
	expect_equal(drawing.draw_calls, 1, "StarMap in C++: 1500 shapes in one draw call")
