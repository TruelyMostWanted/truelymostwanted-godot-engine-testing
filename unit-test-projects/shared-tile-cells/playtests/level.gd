@tool
extends RefCounted
# The level of the MOCKUP: brick walls, their shadow a few pixels beside them, a green floor.

const TILE := 32
const MAP: Array[String] = [
	"################",
	"#......#.......#",
	"#......#.......#",
	"#......#.......#",
	"#..............#",
	"#......#.......#",
	"####.###.......#",
	"#......####.####",
	"#..............#",
	"#......#.......#",
	"################",
]

static func brick() -> Image:
	var image := Image.create(TILE, TILE, false, Image.FORMAT_RGBA8)
	image.fill(Color8(166, 124, 91))
	image.fill_rect(Rect2i(0, 0, TILE, 5), Color8(205, 160, 120))
	for joint: Rect2i in [Rect2i(0, 17, TILE, 2), Rect2i(0, 30, TILE, 2), Rect2i(9, 5, 2, 12), Rect2i(23, 19, 2, 11)]:
		image.fill_rect(joint, Color8(107, 74, 54))
	return image

static func floor_tiles() -> Image:
	var image := Image.create(TILE * 2, TILE, false, Image.FORMAT_RGBA8)
	image.fill(Color8(82, 104, 94))
	image.fill_rect(Rect2i(TILE, 0, TILE, TILE), Color8(74, 95, 86))
	return image

static func save_tile_set(image: Image, path: String) -> TileSet:
	var source := TileSetAtlasSource.new()
	source.texture = ImageTexture.create_from_image(image)
	source.texture_region_size = Vector2i(TILE, TILE)
	for x in image.get_width() / TILE:
		source.create_tile(Vector2i(x, 0))
	var tile_set := TileSet.new()
	tile_set.tile_size = Vector2i(TILE, TILE)
	tile_set.add_source(source, 0)
	ResourceSaver.save(tile_set, path)
	return load(path)

static func add_layer(level: Node, layer_name: String, tile_set: TileSet) -> TileMapLayer:
	var layer := TileMapLayer.new()
	layer.name = layer_name
	layer.tile_set = tile_set
	level.add_child(layer)
	layer.owner = level
	return layer

# Writes level.tscn, dungeon.tres and floor.tres. Floor has its own cells, all other layers share theirs.
static func save(dir: String, minimap := false) -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(dir))
	var dungeon := save_tile_set(brick(), dir + "dungeon.tres")
	var level := Node2D.new()
	level.name = "Level"
	var ground := add_layer(level, "Floor", save_tile_set(floor_tiles(), dir + "floor.tres"))
	var cells := TileMapCells.new()
	for y in MAP.size():
		for x in MAP[y].length():
			ground.set_cell(Vector2i(x, y), 0, Vector2i((x + y) % 2, 0))
			if MAP[y][x] == "#":
				cells.set_cell(Vector2i(x, y), 0, Vector2i.ZERO)
	var shadow := add_layer(level, "WallShadow", dungeon)
	shadow.modulate = Color(0, 0, 0, 0.5)
	shadow.position = Vector2(9, 9)
	shadow.collision_enabled = false
	shadow.shared_cells = cells
	add_layer(level, "Walls", dungeon).shared_cells = cells
	if minimap:
		var back := ColorRect.new()
		back.name = "MinimapFloor"
		back.color = Color8(31, 36, 43)
		back.position = Vector2(360, 16)
		back.size = Vector2(MAP[0].length(), MAP.size()) * TILE / 4.0
		level.add_child(back)
		back.owner = level
		var map := add_layer(level, "Minimap", dungeon)
		map.modulate = Color(3.0, 2.4, 0.6)
		map.position = back.position
		map.scale = Vector2(0.25, 0.25)
		map.collision_enabled = false
		map.shared_cells = cells
	var scene := PackedScene.new()
	scene.pack(level)
	ResourceSaver.save(scene, dir + "level.tscn")
	level.free()
