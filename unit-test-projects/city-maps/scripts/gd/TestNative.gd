extends FeatureTest
## Calls the C++ class Game of the guide, from the GDExtension in native/ (build steps: native/README.md).
## Base of scripts/gd/Test.gd, which calls _run_native_tests(). Skipped while the library is not built.

const NATIVE_CLASS := &"Game"


func _run_native_tests() -> void:
	if not ClassDB.class_exists(NATIVE_CLASS):
		print("  SKIP  the C++ Game of the guide: build it with native/build.ps1")
		return
	var game: Node2D = ClassDB.instantiate(NATIVE_CLASS)
	var city := _native_city("City", 4.0, game)
	var van := Node2D.new()
	van.name = "Van"
	game.add_child(van)
	var layer := CanvasLayer.new()
	layer.name = "CanvasLayer"
	game.add_child(layer)
	var minimap := Control.new()
	minimap.name = "Minimap"
	minimap.size = Vector2(210, 160)
	layer.add_child(minimap)
	var small := _native_city("SmallCity", 0.4, minimap)
	add_child(game)

	var town_hall := city.map_to_global(city.map.get_position(47.0, 9.0))
	expect(van.global_position.is_equal_approx(town_hall), "native: the van starts at the town hall")
	game.print_place_of_van()
	game.mark_schools()
	expect_equal(game.find_children("*", "Label", false, false).size(), 2, "native: a label at each school")
	game.show_flood()
	expect(city.has_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER), "native: the flood colors the water")
	game.end_flood()
	expect(not city.has_color_override(OpenStreetMap2D.COLOR_CATEGORY_WATER), "native: and takes it back")
	game.follow_dark_mode()
	game.make_houses_solid(Vector2.ZERO, 200.0)
	expect(city.get_child(-1).get_child_count() > 0, "native: the houses nearby are solid")
	await get_tree().process_frame
	await get_tree().process_frame
	expect(small.position.is_equal_approx(minimap.size / 2.0 - city.global_to_map(van.global_position) * 0.4), "native: the minimap keeps the van in the middle")
	var old_map := city.map
	game.open_map("res://resources/town.osm.pbf")
	for frame in 600:
		if city.map != old_map:
			break
		await get_tree().process_frame
	expect(city.map != old_map and city.map.get_feature_count() > 0, "native: a map of the player is read and shown")
	game.queue_free()


func _native_city(node_name: String, pixels: float, parent: Node) -> OpenStreetMap2D:
	var city := OpenStreetMap2D.new()
	city.name = node_name
	city.map = load("res://resources/town.osm")
	city.pixels_per_meter = pixels
	parent.add_child(city)
	return city
