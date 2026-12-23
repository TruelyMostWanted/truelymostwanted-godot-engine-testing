extends FeatureTest
## Checks of Free Sprites: SpriteLayer, PlacedSprites, SpriteSet and SpriteSetEntry, by requirement of
## https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/issues/1500. Same tests as scripts/cs/Test.cs.

const NATURE := "res://resources/nature.tres"
const FOREST := "res://resources/forest.tres"
const OAK := 0
const PINE := 1
const STONE := 2
const SOLDIER := 3

var _nature: SpriteSet = load(NATURE)


func _run_tests() -> void:
	_test_entry_values()
	_test_entry_kinds()
	_test_flip_and_color()
	_test_lists_as_files()
	_test_level_starts_again()
	await _test_changes_while_running()
	if DisplayServer.get_name() == "headless":
		print("  SKIP  the pictures of REQ-1, REQ-2, REQ-6, REQ-7 and REQ-11: skipped, no window")
		return
	await _test_same_picture_as_nodes()
	await _test_order_between_pixels()
	await _test_pictures_of_entries()


func _test_entry_values() -> void:
	var entry := SpriteSetEntry.new()
	entry.texture = load("res://resources/oak.png")
	entry.size = Vector2(64, 96)
	entry.origin_ratio = Vector2(0.5, 0.5)
	var carpet := SpriteSetEntry.new()
	carpet.texture = load("res://resources/stone.png")
	carpet.y_sort_origin = -40
	var sprite_set := SpriteSet.new()
	var large := sprite_set.add_entry(entry)
	var flat := sprite_set.add_entry(carpet)
	var layer := _add_layer(self, sprite_set)
	var tree := layer.placed_sprites.add_sprite(Vector2(100, 100), large)
	expect_equal(layer.get_sprite_rect(tree), Rect2(68, 52, 64, 96), "REQ-6: an entry has its own size and standing point")
	var below := layer.placed_sprites.add_sprite(Vector2(100, 120), flat)
	expect_equal(layer.get_sprites_in_rect(Rect2(0, 0, 200, 200)), PackedInt32Array([below, tree]), "REQ-6: the sort point puts the carpet behind the tree")
	carpet.y_sort_origin = 0
	expect_equal(layer.get_sprites_in_rect(Rect2(0, 0, 200, 200)), PackedInt32Array([tree, below]), "REQ-6: without it the carpet is in front")
	layer.free()


func _test_entry_kinds() -> void:
	var part := AtlasTexture.new()
	part.atlas = load("res://resources/soldier.png")
	part.region = Rect2(0, 40, 24, 40)
	var entry := SpriteSetEntry.new()
	entry.texture = part
	var sprite_set := SpriteSet.new()
	sprite_set.add_entry(entry)
	var layer := _add_layer(self, _nature)
	var stone := layer.placed_sprites.add_sprite(Vector2(100, 100), STONE)
	expect_equal(layer.get_sprite_rect(stone), Rect2(84, 82, 32, 20), "REQ-7: an entry shows an image")
	var soldier := layer.placed_sprites.add_sprite(Vector2(100, 100), SOLDIER)
	expect_equal(layer.get_sprite_rect(soldier), Rect2(88, 64, 24, 40), "REQ-7: an entry shows animations")
	layer.sprite_set = sprite_set
	var cut := layer.placed_sprites.add_sprite(Vector2(100, 100), 0)
	expect_equal(layer.get_sprite_rect(cut), Rect2(88, 60, 24, 40), "REQ-7: an entry shows a part of an image")
	layer.free()


func _test_flip_and_color() -> void:
	var layer := _add_layer(self, _nature)
	var sprites := layer.placed_sprites
	var oak := sprites.add_sprite(Vector2(100, 100), OAK)
	expect_equal(layer.get_sprite_rect(oak), Rect2(84, 57, 32, 48), "REQ-11: the picture before the flip")
	sprites.set_sprite_flip_h(oak, true)
	sprites.set_sprite_flip_v(oak, true)
	sprites.set_sprite_modulate(oak, Color8(255, 128, 0))
	expect(sprites.is_sprite_flipped_h(oak) and sprites.is_sprite_flipped_v(oak), "REQ-11: a sprite is flipped on both axes")
	expect_equal(layer.get_sprite_rect(oak), Rect2(84, 95, 32, 48), "REQ-11: the flip mirrors around the feet")
	expect(sprites.get_sprite_modulate(oak).is_equal_approx(Color8(255, 128, 0)), "REQ-11: a sprite has its own color")
	layer.free()


func _test_lists_as_files() -> void:
	# Copies of their own, because the changes must not reach the other checks.
	var sprite_set: SpriteSet = ResourceLoader.load(NATURE, "", ResourceLoader.CACHE_MODE_IGNORE)
	var forest: PlacedSprites = ResourceLoader.load(FOREST, "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(sprite_set.get_entry_ids(), PackedInt32Array([OAK, PINE, STONE, SOLDIER]), "REQ-12: nature.tres holds four entries")
	expect_equal(sprite_set.find_entry("soldier"), SOLDIER, "REQ-12: an entry keeps its name in the file")
	expect_equal(forest.get_sprite_count(), 8, "REQ-12: forest.tres holds eight sprites")

	var first := _add_layer(self, sprite_set)
	var second := _add_layer(self, sprite_set)
	first.placed_sprites = forest
	second.placed_sprites = forest
	var oak: int = forest.get_sprite_ids()[0]
	forest.set_sprite_position(oak, Vector2(300, 300))
	expect_equal(first.get_sprite_rect(oak), Rect2(284, 257, 32, 48), "REQ-12: a moved sprite moves in the first layer")
	expect_equal(second.get_sprite_rect(oak), Rect2(284, 257, 32, 48), "REQ-12: and in the second layer")
	sprite_set.get_entry(OAK).size = Vector2(64, 100)
	expect_equal(first.get_sprite_rect(oak), Rect2(268, 210, 64, 100), "REQ-12: a changed entry changes the first layer")
	expect_equal(second.get_sprite_rect(oak), Rect2(268, 210, 64, 100), "REQ-12: and the second layer")
	first.free()
	second.free()

	expect_equal(ResourceSaver.save(sprite_set, "user://nature.tres"), OK, "REQ-12: a SpriteSet is saved as a file")
	expect_equal(ResourceSaver.save(forest, "user://forest.tres"), OK, "REQ-12: a PlacedSprites is saved as a file")
	var loaded_set: SpriteSet = ResourceLoader.load("user://nature.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	var loaded_forest: PlacedSprites = ResourceLoader.load("user://forest.tres", "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(loaded_set.get_entry(OAK).size, Vector2(64, 100), "REQ-12: the saved entry has its new size")
	expect_equal(loaded_forest.sprite_data, forest.sprite_data, "REQ-12: the saved sprites are the same")
	DirAccess.remove_absolute("user://nature.tres")
	DirAccess.remove_absolute("user://forest.tres")


func _test_level_starts_again() -> void:
	var level: PackedScene = load("res://scenes/level.tscn")
	var world := level.instantiate()
	add_child(world)
	var trees: PlacedSprites = world.get_node("Trees").placed_sprites
	var forest: PlacedSprites = world.get_node("Forest").placed_sprites
	trees.remove_sprite(1)
	forest.remove_sprite(2)
	expect_equal(trees.get_sprite_ids(), PackedInt32Array([0, 2]), "REQ-14: a tree of the scene is felled")
	expect(not forest.has_sprite(2), "REQ-14: a tree of the file is felled")
	world.free()

	world = level.instantiate()
	add_child(world)
	trees = world.get_node("Trees").placed_sprites
	forest = world.get_node("Forest").placed_sprites
	expect_equal(trees.get_sprite_ids(), PackedInt32Array([0, 1, 2]), "REQ-14: after a new start the tree of the scene stands again")
	expect(forest.has_sprite(2), "REQ-14: after a new start the tree of the file stands again")
	expect_equal(trees.get_sprite_position(1), Vector2(100, 90), "REQ-14: it stands at its old place")
	world.free()


func _test_changes_while_running() -> void:
	var layer := _add_layer(self, _nature)
	var sprites := layer.placed_sprites
	var positions := PackedVector2Array()
	for i in 100:
		positions.append(Vector2(i * 40, 100))
	var ids := sprites.add_sprites(positions, OAK)
	await get_tree().process_frame
	expect_equal(layer.get_sprites_in_rect(Rect2(-100, 0, 5000, 200)).size(), 100, "REQ-19: one call adds 100 sprites")

	for i in 100:
		positions[i].y = 500
	sprites.set_sprite_positions(ids, positions)
	await get_tree().process_frame
	expect_equal(layer.get_sprites_in_rect(Rect2(-100, 0, 5000, 200)).size(), 0, "REQ-19: one call moves them all away")
	expect_equal(layer.get_sprites_in_rect(Rect2(-100, 400, 5000, 200)), ids, "REQ-19: they stand at the new place")

	sprites.set_sprite_entry(ids[5], STONE)
	await get_tree().process_frame
	expect_equal(layer.get_sprite_rect(ids[5]).size, Vector2(32, 20), "REQ-19: a tree turns into a stone")

	sprites.remove_sprite(ids[5])
	await get_tree().process_frame
	expect_equal(sprites.get_sprite_count(), 99, "REQ-19: one sprite is removed")
	expect(not layer.get_sprites_in_rect(Rect2(-100, 400, 5000, 200)).has(ids[5]), "REQ-19: the removed sprite is not found")
	layer.free()


func _test_same_picture_as_nodes() -> void:
	var layer_view := _add_viewport(Vector2i(320, 240))
	var node_view := _add_viewport(Vector2i(320, 240))
	var layer := _add_layer(_add_world(layer_view), _nature)
	layer.process_mode = PROCESS_MODE_DISABLED # The clock stands still, so the soldiers keep their first frame.
	var nodes := Node2D.new()
	nodes.y_sort_enabled = true
	_add_world(node_view).add_child(nodes)
	for i in 80:
		var place := Vector2(20 + i * 37 % 280, 55 + i * 53 % 160)
		layer.placed_sprites.add_sprite(place, i % 4)
		nodes.add_child(_make_node(i % 4, place))
	for world: Node2D in [layer.get_parent(), nodes.get_parent()]:
		var player := _make_node(PINE, Vector2(160, 130))
		player.self_modulate = Color.YELLOW
		world.add_child(player)

	var of_layer: Image = await _render(layer_view)
	var of_nodes: Image = await _render(node_view)
	expect(of_layer.get_used_rect().get_area() > 40000, "REQ-1: the crowd is drawn")
	expect(of_layer.get_data() == of_nodes.get_data(), "REQ-1, REQ-2: the layer looks like the nodes, between tiles and a player")
	nodes.get_parent().y_sort_enabled = false
	var unsorted: Image = await _render(node_view)
	expect(of_layer.get_data() != unsorted.get_data(), "REQ-1: without sorting the picture is another one")
	layer_view.free()
	node_view.free()


func _test_order_between_pixels() -> void:
	var distances: Array[float] = [-1.5, -1.0, -0.75, -0.5, -0.25, 0.25, 0.5, 0.75, 1.0, 1.5]
	var view := _add_viewport(Vector2i(400, 64))
	var world := Node2D.new()
	world.y_sort_enabled = true
	view.add_child(world)
	var layer := _add_layer(world, _nature)
	for i in distances.size():
		var place := Vector2(20 + i * 40, 40.4)
		var stone := layer.placed_sprites.add_sprite(place, STONE)
		layer.placed_sprites.set_sprite_modulate(stone, Color.RED)
		var node := _make_node(STONE, place + Vector2(0, distances[i]))
		node.self_modulate = Color.BLUE
		world.add_child(node)

	var image: Image = await _render(view)
	for i in distances.size():
		var color := image.get_pixel(20 + i * 40, 32)
		var node_in_front := color.b > color.r
		expect(node_in_front == (distances[i] > 0) or absf(distances[i]) < 1.0, "REQ-2: the order is right at a distance of %s px, or it is less than 1 px" % distances[i])
	view.free()


func _test_pictures_of_entries() -> void:
	var part := AtlasTexture.new()
	part.atlas = load("res://resources/soldier.png")
	part.region = Rect2(0, 40, 24, 40)
	var cut := SpriteSetEntry.new()
	cut.texture = part
	var shader := Shader.new()
	shader.code = "shader_type canvas_item; void fragment() { COLOR = vec4(1.0, 0.0, 1.0, 1.0); }"
	var material := ShaderMaterial.new()
	material.shader = shader
	var pink := SpriteSetEntry.new()
	pink.texture = load("res://resources/oak.png")
	pink.material = material
	var sprite_set := SpriteSet.new()
	sprite_set.add_entry(_nature.get_entry(OAK))
	sprite_set.add_entry(_nature.get_entry(SOLDIER))
	var cut_id := sprite_set.add_entry(cut)
	var pink_id := sprite_set.add_entry(pink)

	var view := _add_viewport(Vector2i(320, 120))
	var layer := _add_layer(view, sprite_set)
	layer.process_mode = PROCESS_MODE_DISABLED
	var sprites := layer.placed_sprites
	var plain := sprites.add_sprite(Vector2(20, 60), 0)
	var animated := sprites.add_sprite(Vector2(60, 60), 1)
	var of_sheet := sprites.add_sprite(Vector2(100, 60), cut_id)
	var with_material := sprites.add_sprite(Vector2(140, 60), pink_id)
	var flipped_h := sprites.add_sprite(Vector2(180, 60), 1)
	sprites.set_sprite_flip_h(flipped_h, true)
	var flipped_v := sprites.add_sprite(Vector2(220, 60), 0)
	sprites.set_sprite_flip_v(flipped_v, true)
	var colored := sprites.add_sprite(Vector2(260, 60), 0)
	sprites.set_sprite_modulate(colored, Color8(255, 128, 0))

	var image: Image = await _render(view)
	var oak: Image = load("res://resources/oak.png").get_image()
	var soldier: Image = load("res://resources/soldier.png").get_image()
	var standing := soldier.get_region(Rect2i(0, 0, 24, 40))
	expect(_shows(image, layer.get_sprite_rect(plain), oak), "REQ-7: the image is drawn")
	expect(_shows(image, layer.get_sprite_rect(animated), standing), "REQ-7: the first frame of the animation is drawn")
	expect(_shows(image, layer.get_sprite_rect(of_sheet), soldier.get_region(Rect2i(0, 40, 24, 40))), "REQ-7: the part of the image is drawn")
	expect(image.get_pixelv(Vector2i(layer.get_sprite_rect(with_material).get_center())).is_equal_approx(Color.MAGENTA), "REQ-6: the material of the entry is used")
	expect(not _shows(image, layer.get_sprite_rect(flipped_h), standing), "REQ-11: the flipped soldier looks different")
	standing.flip_x()
	expect(_shows(image, layer.get_sprite_rect(flipped_h), standing), "REQ-11: he is flipped from left to right")
	expect(_shows(image, layer.get_sprite_rect(colored), oak, Color8(255, 128, 0)), "REQ-11: the color is multiplied with the image")
	oak.flip_y()
	expect(_shows(image, layer.get_sprite_rect(flipped_v), oak), "REQ-11: the oak is flipped from top to bottom")
	view.free()


func _add_layer(parent: Node, sprite_set: SpriteSet) -> SpriteLayer:
	var layer := SpriteLayer.new()
	layer.sprite_set = sprite_set
	parent.add_child(layer)
	return layer


func _add_viewport(size: Vector2i) -> SubViewport:
	var view := SubViewport.new()
	view.size = size
	view.transparent_bg = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(view)
	return view


# A sorted world with two rows of stone tiles, at y = 90 and y = 170.
func _add_world(view: SubViewport) -> Node2D:
	var source := TileSetAtlasSource.new()
	source.texture = load("res://resources/stone.png")
	source.texture_region_size = Vector2i(32, 20)
	source.create_tile(Vector2i.ZERO)
	var ground := TileMapLayer.new()
	ground.tile_set = TileSet.new()
	ground.tile_set.tile_size = Vector2i(32, 20)
	ground.tile_set.add_source(source, 0)
	ground.y_sort_enabled = true
	for x in 10:
		ground.set_cell(Vector2i(x, 4), 0, Vector2i.ZERO)
		ground.set_cell(Vector2i(x, 8), 0, Vector2i.ZERO)
	var world := Node2D.new()
	world.y_sort_enabled = true
	world.add_child(ground)
	view.add_child(world)
	return world


# The Sprite2D that shows the same as a sprite of nature.tres.
func _make_node(entry_id: int, place: Vector2) -> Sprite2D:
	var entry := _nature.get_entry(entry_id)
	var node := Sprite2D.new()
	node.texture = entry.sprite_frames.get_frame_texture(entry.animation, 0) if entry.sprite_frames else entry.texture
	node.centered = false
	node.offset = -(node.texture.get_size() * entry.origin_ratio).round()
	node.position = place
	return node


func _render(view: SubViewport) -> Image:
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	return view.get_texture().get_image()


# Only opaque pixels: the others are mixed with the empty background.
func _shows(image: Image, rect: Rect2, picture: Image, modulate := Color.WHITE) -> bool:
	var place := Vector2i(rect.position)
	for y in picture.get_height():
		for x in picture.get_width():
			var wanted := picture.get_pixel(x, y)
			if wanted.a < 1.0:
				continue
			var difference := image.get_pixel(place.x + x, place.y + y) - wanted * modulate
			if maxf(maxf(absf(difference.r), absf(difference.g)), absf(difference.b)) > 0.01:
				return false
	return true
