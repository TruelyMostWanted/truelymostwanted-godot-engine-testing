@tool
extends Node3D
## Builds the valley from simple shapes when it opens, also in the editor: land, lake, mountains, trees, houses.
## It is only the stage. It knows nothing of the looks, and both languages use it.

const LowPoly := preload("LowPoly.gd")

const WATER_HEIGHT := -1.6
const LAND_SIZE := 320.0
const CELL := 2.0
const LAMP_COLOR := Color(1.0, 0.62, 0.3)
## Where the forest stands: x from, z from, width, depth. The area of the scene lies over it.
const FOREST := Rect2(-31.0, -46.0, 92.0, 46.0)
## x, z, turn in degrees, width, depth, wall height, color of the walls, color of the roof.
const HOUSES: Array[Array] = [
	[-10.5, 41.0, 86.0, 7.5, 6.0, 3.0, Color(0.55, 0.47, 0.34), Color(0.30, 0.10, 0.06)],
	[10.5, 38.0, -94.0, 8.0, 6.5, 3.2, Color(0.60, 0.56, 0.47), Color(0.16, 0.11, 0.08)],
	[-12.5, 25.0, 97.0, 8.5, 6.5, 4.6, Color(0.50, 0.33, 0.22), Color(0.12, 0.13, 0.16)],
	[11.0, 23.0, -83.0, 7.0, 6.0, 3.0, Color(0.57, 0.50, 0.36), Color(0.32, 0.12, 0.06)],
	[-8.5, 10.0, 78.0, 6.5, 5.5, 2.9, Color(0.60, 0.55, 0.44), Color(0.28, 0.10, 0.06)],
	[14.0, 9.0, -100.0, 8.0, 6.5, 4.4, Color(0.46, 0.40, 0.31), Color(0.15, 0.10, 0.08)],
]

var _wide := FastNoiseLite.new()
var _fine := FastNoiseLite.new()
var _dice := RandomNumberGenerator.new()
var _road_points := PackedVector2Array()
var _lamps: Array[OmniLight3D] = []
var _glass := StandardMaterial3D.new()
var _paint := StandardMaterial3D.new()
var _ground := ShaderMaterial.new()
var _water := ShaderMaterial.new()
var _tree := ShaderMaterial.new()
var _grass := ShaderMaterial.new()

@onready var road: Path3D = $Road


func _ready() -> void:
	_dice.seed = 3011
	_wide.seed = 11
	_wide.frequency = 0.018
	_wide.fractal_octaves = 3
	_fine.seed = 12
	_fine.frequency = 0.09
	var length := road.curve.get_baked_length()
	var step := 0.0
	while step < length:
		var point := road.curve.sample_baked(step)
		_road_points.append(Vector2(point.x, point.z))
		step += 5.0
	_make_materials()
	_add_land()
	_add_mountains()
	_add_lake()
	_add_houses()
	_add_lanterns_and_fences()
	_add_trees()
	_add_rocks()
	_add_grass()
	set_weather(0.0, 0.0, 0.15)


## What the light and the weather of a look mean for the things here. Everything from 0 to 1.
func set_weather(lamps: float, rain: float, wind: float) -> void:
	for lamp: OmniLight3D in _lamps:
		lamp.visible = lamps > 0.01
		lamp.light_energy = lamps * float(lamp.get_meta("energy"))
	_glass.emission_energy_multiplier = lamps * 3.5
	_ground.set_shader_parameter("wet", rain)
	_paint.roughness = lerpf(0.9, 0.45, rain)
	for material: ShaderMaterial in [_water, _tree, _grass]:
		material.set_shader_parameter("wind", wind)


func get_height(x: float, z: float) -> float:
	var height := 0.4 + _wide.get_noise_2d(x, z) * 2.4
	height += _fine.get_noise_2d(x, z) * 0.45 * smoothstep(3.0, 12.0, _road_distance(x, z))
	var from_middle := Vector2(x, z + 12.0).length()
	var hills := 22.0 + _wide.get_noise_2d(x * 1.7 + 300.0, z * 1.7) * 26.0
	height += smoothstep(68.0, 155.0, from_middle) * hills * _low_in_the_west(x, z)
	var lake := Vector2((x + 53.0) / 22.0, (z + 12.0) / 66.0).length()
	return lerpf(height, -5.0, 1.0 - smoothstep(0.6, 1.25, lake))


## The gap in the mountains where the sun goes down.
func _low_in_the_west(x: float, z: float) -> float:
	var angle := angle_difference(atan2(-x, -(z - 30.0)), deg_to_rad(48.0))
	return 1.0 - 0.88 * exp(-pow(angle / 0.38, 2.0))


func _road_distance(x: float, z: float) -> float:
	if absf(x) > 40.0:
		return 40.0
	var place := Vector2(x, z)
	var nearest := 1600.0
	for i: int in _road_points.size() - 1:
		var on_road := Geometry2D.get_closest_point_to_segment(place, _road_points[i], _road_points[i + 1])
		nearest = minf(nearest, place.distance_squared_to(on_road))
	return sqrt(nearest)


func _make_materials() -> void:
	_paint.vertex_color_use_as_albedo = true
	_paint.roughness = 0.9
	_glass.albedo_color = Color(0.10, 0.13, 0.17)
	_glass.roughness = 0.15
	_glass.emission_enabled = true
	_glass.emission = LAMP_COLOR
	_ground.shader = preload("../../resources/assets/ground.gdshader")
	_ground.set_shader_parameter("grain", _noise_texture(false))
	_water.shader = preload("../../resources/assets/water.gdshader")
	_water.set_shader_parameter("waves", _noise_texture(true))
	_tree.shader = preload("../../resources/assets/plants.gdshader")
	_tree.set_shader_parameter("bend", 0.004)
	_grass.shader = _tree.shader
	_grass.set_shader_parameter("bend", 0.45)


func _noise_texture(as_waves: bool) -> NoiseTexture2D:
	var noise := FastNoiseLite.new()
	noise.frequency = 0.012
	noise.fractal_octaves = 4
	var texture := NoiseTexture2D.new()
	texture.noise = noise
	texture.width = 512
	texture.height = 512
	texture.seamless = true
	texture.generate_mipmaps = true
	texture.as_normal_map = as_waves
	texture.bump_strength = 6.0
	return texture


func _add_land() -> void:
	var side := int(LAND_SIZE / CELL) + 1
	var points := PackedVector3Array()
	var normals := PackedVector3Array()
	var marks := PackedVector2Array()
	var corners := PackedInt32Array()
	for row: int in side:
		for column: int in side:
			var x := column * CELL - LAND_SIZE * 0.5
			var z := row * CELL - LAND_SIZE * 0.5 - 12.0
			points.append(Vector3(x, get_height(x, z), z))
			var inside := minf(minf(x - FOREST.position.x, FOREST.end.x - x), minf(z - FOREST.position.y, FOREST.end.y - z))
			marks.append(Vector2(_road_distance(x, z), clampf(inside / 6.0 + 0.5, 0.0, 1.0)))
	for row: int in side:
		for column: int in side:
			var left := points[row * side + maxi(column - 1, 0)]
			var right := points[row * side + mini(column + 1, side - 1)]
			var back := points[maxi(row - 1, 0) * side + column]
			var front := points[mini(row + 1, side - 1) * side + column]
			normals.append((front - back).cross(right - left).normalized())
			if row < side - 1 and column < side - 1:
				var at := row * side + column
				corners.append_array([at, at + 1, at + side, at + 1, at + side + 1, at + side])
	var arrays: Array = []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = points
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_TEX_UV] = marks
	arrays[Mesh.ARRAY_INDEX] = corners
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	mesh.surface_set_material(0, _ground)
	_add_mesh("Land", mesh)

	var faces := PackedVector3Array()
	for corner: int in corners:
		faces.append(points[corner])
	var shape := ConcavePolygonShape3D.new()
	shape.set_faces(faces)
	_add_body("LandBody", 1).add_child(_collision(shape, Transform3D.IDENTITY))


func _add_mountains() -> void:
	const AROUND := 120
	const RINGS := 9
	var points: Array[PackedVector3Array] = []
	for ring: int in RINGS + 1:
		var line := PackedVector3Array()
		for step: int in AROUND:
			var angle := TAU * step / AROUND
			var far := 150.0 + ring * 38.0
			var x := sin(angle) * far
			var z := cos(angle) * far - 12.0
			var ridge := 1.0 - absf(_wide.get_noise_2d(x * 0.55 + 900.0, z * 0.55)) * 2.2
			var height := sin(PI * minf(ring / 7.0, 1.0) * 0.5) * (45.0 + 85.0 * ridge)
			line.append(Vector3(x, -6.0 + height * _low_in_the_west(x, z), z))
		points.append(line)
	var mountains := SurfaceTool.new()
	mountains.begin(Mesh.PRIMITIVE_TRIANGLES)
	for ring: int in RINGS:
		for step: int in AROUND:
			var next := (step + 1) % AROUND
			var a := points[ring + 1][step]
			var b := points[ring + 1][next]
			var c := points[ring][step]
			var d := points[ring][next]
			# Seen from the valley: far left, far right, near left.
			_add_mountain_face(mountains, a, c, b)
			_add_mountain_face(mountains, b, c, d)
	var mesh := mountains.commit()
	mesh.surface_set_material(0, _paint)
	_add_mesh("Mountains", mesh).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


func _add_mountain_face(to: SurfaceTool, a: Vector3, b: Vector3, c: Vector3) -> void:
	var normal := (c - a).cross(b - a).normalized()
	if normal.y < 0.0:
		var swap := b
		b = c
		c = swap
		normal = -normal
	var height := (a.y + b.y + c.y) / 3.0 + normal.y * 18.0
	var color := Color(0.06, 0.09, 0.045).lerp(Color(0.17, 0.165, 0.16), smoothstep(34.0, 58.0, height))
	color = color.lerp(Color(0.80, 0.83, 0.88), smoothstep(84.0, 98.0, height))
	for corner: Vector3 in [a, b, c]:
		to.set_color(color)
		to.set_normal(normal)
		to.add_vertex(corner)


func _add_lake() -> void:
	var plane := PlaneMesh.new()
	plane.size = Vector2(100.0, 210.0)
	plane.material = _water
	_add_mesh("Lake", plane).position = Vector3(-70.0, WATER_HEIGHT, -12.0)

	var pier := LowPoly.new()
	for i: int in 16:
		var plank := Transform3D(Basis.IDENTITY.rotated(Vector3.UP, _dice.randf_range(-0.03, 0.03)), Vector3(-33.0 - i * 0.62, -0.75, 33.0))
		pier.add_box(Vector3(0.55, 0.09, 2.2), plank, _wood())
		if i % 5 == 0:
			for side: float in [-1.0, 1.0]:
				pier.add_box(Vector3(0.2, 3.6, 0.2), Transform3D(Basis.IDENTITY, plank.origin + Vector3(0.0, -1.1, side)), _wood())
	_add_mesh("Pier", pier.build(_paint))


func _add_houses() -> void:
	var body := _add_body("HouseBodies", 1)
	var walls := LowPoly.new()
	var panes := LowPoly.new()
	for house: Array in HOUSES:
		var size := Vector3(house[3], house[5], house[4])
		var ground := get_height(house[0], house[1])
		var at := Transform3D(Basis(Vector3.UP, deg_to_rad(house[2])), Vector3(house[0], ground + 0.25, house[1]))
		_add_house(walls, panes, at, size, house[6], house[7])
		var shape := BoxShape3D.new()
		shape.size = Vector3(size.x, size.y + 4.0, size.z)
		body.add_child(_collision(shape, at.translated_local(Vector3(0.0, size.y * 0.5, 0.0))))
		_add_lamp(at * Vector3(0.0, 1.9, size.z * 0.5 + 1.3), 7.0, 1.1)
	_add_mesh("Houses", walls.build(_paint))
	_add_mesh("Windows", panes.build(_glass))


## The front of a house looks along its own +Z.
func _add_house(walls: LowPoly, panes: LowPoly, at: Transform3D, size: Vector3, color: Color, roof: Color) -> void:
	var beam := Color(0.09, 0.055, 0.035)
	var stone := Color(0.20, 0.19, 0.18)
	var half := size * 0.5
	var rise := size.z * 0.48
	walls.add_box(Vector3(size.x + 0.3, 1.6, size.z + 0.3), at.translated_local(Vector3(0.0, -0.7, 0.0)), stone)
	walls.add_box(size, at.translated_local(Vector3(0.0, half.y, 0.0)), color)
	var gable := PrismMesh.new()
	gable.size = Vector3(size.z, rise, size.x)
	walls.add(gable, at.translated_local(Vector3(0.0, size.y + rise * 0.5, 0.0)).rotated_local(Vector3.UP, PI * 0.5), color)

	for side: float in [-1.0, 1.0]:
		var ridge := Vector3(0.0, size.y + rise, 0.0)
		var eave := Vector3(0.0, size.y - 0.6 * rise / half.z, side * (half.z + 0.6))
		var down := (eave - ridge).normalized()
		var slope := Basis(Vector3.RIGHT, down.cross(Vector3.RIGHT), down)
		var slab := Transform3D(slope, (ridge + eave) * 0.5 + Vector3.UP * 0.12)
		walls.add_box(Vector3(size.x + 1.0, 0.2, ridge.distance_to(eave) + 0.1), at * slab, roof)
		for end: float in [-1.0, 1.0]:
			walls.add_box(Vector3(0.24, size.y, 0.24), at.translated_local(Vector3(side * half.x, half.y, end * half.z)), beam)
		walls.add_box(Vector3(size.x, 0.2, 0.2), at.translated_local(Vector3(0.0, size.y - 0.1, side * half.z)), beam)
		walls.add_box(Vector3(0.2, 0.2, size.z), at.translated_local(Vector3(side * half.x, size.y - 0.1, 0.0)), beam)
	walls.add_box(Vector3(0.8, 2.2, 0.8), at.translated_local(Vector3(half.x * 0.5, size.y + rise, -0.7)), stone)

	walls.add_box(Vector3(1.15, 2.2, 0.16), at.translated_local(Vector3(0.0, 1.1, half.z + 0.03)), beam)
	walls.add_box(Vector3(0.95, 2.05, 0.2), at.translated_local(Vector3(0.0, 1.03, half.z + 0.04)), Color(0.16, 0.08, 0.04))
	walls.add_box(Vector3(1.6, 0.25, 0.9), at.translated_local(Vector3(0.0, -0.05, half.z + 0.45)), stone)

	var turned := at.rotated_local(Vector3.UP, PI * 0.5)
	for x: float in [-half.x * 0.6, half.x * 0.6]:
		_add_window(walls, panes, at.translated_local(Vector3(x, 1.65, half.z)), beam)
		_add_window(walls, panes, at.translated_local(Vector3(x, 1.65, -half.z)), beam)
		if size.y > 4.0:
			_add_window(walls, panes, at.translated_local(Vector3(x, 3.55, half.z)), beam)
	for side: float in [-1.0, 1.0]:
		for z: float in [-half.z * 0.45, half.z * 0.45]:
			_add_window(walls, panes, turned.translated_local(Vector3(z, 1.65, side * half.x)), beam)
		_add_window(walls, panes, turned.translated_local(Vector3(0.0, size.y + rise * 0.3, side * half.x)), beam)


func _add_window(walls: LowPoly, panes: LowPoly, at: Transform3D, frame: Color) -> void:
	walls.add_box(Vector3(1.05, 1.15, 0.14), at, frame)
	panes.add_box(Vector3(0.85, 0.95, 0.2), at, Color.WHITE)
	walls.add_box(Vector3(0.07, 0.95, 0.25), at, frame)
	walls.add_box(Vector3(0.85, 0.07, 0.25), at, frame)


func _add_lanterns_and_fences() -> void:
	var wood := LowPoly.new()
	var panes := LowPoly.new()
	var side := 1.0
	for along: float in [11.0, 23.0, 34.0, 45.0, 56.0]:
		var foot := _beside_road(along, side * 2.9)
		var to_road := _beside_road(along, 0.0) - foot
		to_road.y = 0.0
		var at := Transform3D(Basis.looking_at(to_road.normalized()), foot)
		wood.add_box(Vector3(0.16, 3.6, 0.16), at.translated_local(Vector3(0.0, 1.5, 0.0)), _wood())
		wood.add_box(Vector3(0.11, 0.11, 0.95), at.translated_local(Vector3(0.0, 3.15, -0.42)), _wood())
		wood.add_box(Vector3(0.40, 0.08, 0.40), at.translated_local(Vector3(0.0, 2.98, -0.8)), Color(0.05, 0.05, 0.05))
		panes.add_box(Vector3(0.26, 0.36, 0.26), at.translated_local(Vector3(0.0, 2.76, -0.8)), Color.WHITE)
		_add_lamp(at * Vector3(0.0, 2.55, -1.0), 11.0, 2.4)
		side = -side
	for fence: float in [-4.6, 4.6]:
		var last := Vector3.ZERO
		for i: int in 9:
			var post := _beside_road(1.0 + i * 2.0, fence)
			wood.add_box(Vector3(0.14, 1.3, 0.14), Transform3D(Basis.IDENTITY, post + Vector3.UP * 0.45), _wood())
			if i > 0:
				for height: float in [0.5, 0.9]:
					var middle := (last + post) * 0.5 + Vector3.UP * height
					wood.add_box(Vector3(0.06, 0.12, last.distance_to(post)), Transform3D(Basis.looking_at(post - last), middle), _wood())
			last = post
	_add_mesh("LanternsAndFences", wood.build(_paint))
	_add_mesh("LanternGlass", panes.build(_glass)).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


func _add_trees() -> void:
	var fir_a: Array[Transform3D] = []
	var fir_b: Array[Transform3D] = []
	var leaf_trees: Array[Transform3D] = []
	var trunks := _add_body("TreeBodies", 4)
	var trunk := CylinderShape3D.new()
	trunk.radius = 0.35
	trunk.height = 4.0
	var places: Array[Vector2] = []
	var z := FOREST.position.y
	while z < FOREST.end.y:
		var x := FOREST.position.x
		while x < FOREST.end.x:
			places.append(Vector2(x + _dice.randf_range(-1.6, 1.6), z + _dice.randf_range(-1.6, 1.6)))
			x += 4.4
		z += 4.4
	for place: Vector2 in places:
		var height := get_height(place.x, place.y)
		if _road_distance(place.x, place.y) < 4.6 or height < -0.7:
			continue
		var at := _plant(place, height, _dice.randf_range(0.85, 1.5))
		(fir_a if _dice.randf() < 0.55 else fir_b).append(at)
		trunks.add_child(_collision(trunk, Transform3D(Basis.IDENTITY, at.origin + Vector3.UP * 2.0)))
	for i: int in 900:
		var angle := _dice.randf_range(0.0, TAU)
		var far := _dice.randf_range(62.0, 150.0)
		var place := Vector2(sin(angle) * far, cos(angle) * far - 12.0)
		var height := get_height(place.x, place.y)
		if height > 0.3 and _road_distance(place.x, place.y) > 7.0 and _wide.get_noise_2d(place.x * 1.5, place.y * 1.5) > -0.12:
			(fir_a if i % 2 == 0 else fir_b).append(_plant(place, height, _dice.randf_range(0.8, 1.6)))
	for place: Vector2 in [Vector2(-7, 52), Vector2(10, 49), Vector2(-20, 33), Vector2(-19, 15), Vector2(20, 31), Vector2(21, 16),
			Vector2(-17, 46), Vector2(8, 15.5), Vector2(-9, -53), Vector2(17, -58), Vector2(-14, -66), Vector2(25, -70)]:
		leaf_trees.append(_plant(place, get_height(place.x, place.y), _dice.randf_range(0.85, 1.25)))
	_add_many("FirsA", _fir_mesh(4, 1.0), fir_a, 0.22)
	_add_many("FirsB", _fir_mesh(5, 0.8), fir_b, 0.22)
	_add_many("LeafTrees", _leaf_tree_mesh(), leaf_trees, 0.15)


func _fir_mesh(layers: int, width: float) -> ArrayMesh:
	var fir := LowPoly.new()
	fir.add(_cone(0.10, 0.27, 3.0, 6), Transform3D(Basis.IDENTITY, Vector3.UP * 1.2), Color(0.085, 0.055, 0.035))
	for i: int in layers:
		var part := float(i) / layers
		var cone := _cone(0.0, lerpf(2.1, 0.75, part) * width, 2.7, 9)
		var at := Transform3D(Basis(Vector3.UP, i * 0.7), Vector3.UP * (2.6 + i * 1.35))
		fir.add(cone, at, Color(0.022, 0.062, 0.030).lerp(Color(0.045, 0.105, 0.045), part), 0.14)
	return fir.build(_tree)


func _leaf_tree_mesh() -> ArrayMesh:
	var tree := LowPoly.new()
	tree.add(_cone(0.16, 0.34, 3.4, 7), Transform3D(Basis.IDENTITY, Vector3.UP * 1.5), Color(0.11, 0.075, 0.05))
	var ball := SphereMesh.new()
	ball.radial_segments = 9
	ball.rings = 5
	ball.radius = 1.6
	ball.height = 2.9
	for crown: Vector4 in [Vector4(0, 4.4, 0, 1.15), Vector4(1.2, 3.7, 0.4, 0.8), Vector4(-1.1, 3.8, -0.5, 0.85), Vector4(0.1, 3.6, 1.2, 0.75)]:
		var at := Transform3D(Basis.from_scale(Vector3.ONE * crown.w).rotated(Vector3.UP, crown.x), Vector3(crown.x, crown.y, crown.z))
		tree.add(ball, at, Color(0.10, 0.17, 0.04).lerp(Color(0.17, 0.21, 0.05), crown.w - 0.5), 0.2)
	return tree.build(_tree)


func _add_rocks() -> void:
	var rock := LowPoly.new()
	var ball := SphereMesh.new()
	ball.radial_segments = 7
	ball.rings = 4
	rock.add(ball, Transform3D(Basis.from_scale(Vector3(1.3, 0.9, 1.0)), Vector3.ZERO), Color(0.21, 0.205, 0.195), 0.1)
	var places: Array[Transform3D] = []
	while places.size() < 90:
		var place := Vector2(_dice.randf_range(-36.0, 40.0), _dice.randf_range(-85.0, 62.0))
		var height := get_height(place.x, place.y)
		# Most of them on the shore, some in the meadow.
		if _road_distance(place.x, place.y) > 3.0 and height > -2.2 and (height < -0.6 or _dice.randf() < 0.12) and not _is_at_house(place):
			places.append(_plant(place, height, _dice.randf_range(0.4, 2.0)))
	_add_many("Rocks", rock.build(_paint), places, 0.15)


func _add_grass() -> void:
	var points := PackedVector3Array()
	var normals := PackedVector3Array()
	var colors := PackedColorArray()
	for i: int in 7:
		var foot := Vector3(sin(i * 2.4), 0.0, cos(i * 2.4)) * 0.13 * (0.4 + 0.1 * i)
		var side := Vector3(cos(i * 1.7), 0.0, sin(i * 1.7)) * 0.035
		var tip := foot * 2.2 + Vector3.UP * (0.30 + 0.035 * i)
		points.append_array([foot - side, tip, foot + side])
		normals.append_array([Vector3.UP, Vector3.UP, Vector3.UP])
		colors.append_array([Color(0.07, 0.12, 0.03), Color(0.21, 0.28, 0.08), Color(0.07, 0.12, 0.03)])
	var arrays: Array = []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = points
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_COLOR] = colors
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	mesh.surface_set_material(0, _grass)
	var places: Array[Transform3D] = []
	for i: int in 26000:
		var along := _dice.randf_range(0.0, road.curve.get_baked_length())
		var away := pow(_dice.randf(), 1.6) * 24.0 + 1.9
		var point := _beside_road(along, away if i % 2 == 0 else -away)
		var place := Vector2(point.x, point.z)
		if point.y < -0.8 or _road_distance(place.x, place.y) < 1.9 or _is_at_house(place):
			continue
		if FOREST.has_point(place) and i % 5 != 0:
			continue
		places.append(_plant(place, point.y, _dice.randf_range(0.7, 1.6)))
	_add_many("Grass", mesh, places, 0.3).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


func _is_at_house(place: Vector2) -> bool:
	for house: Array in HOUSES:
		if place.distance_to(Vector2(house[0], house[1])) < 4.6:
			return true
	return false


func _plant(place: Vector2, height: float, size: float) -> Transform3D:
	var turn := Basis(Vector3.UP, _dice.randf_range(0.0, TAU)).scaled(Vector3(size, size * _dice.randf_range(0.9, 1.15), size))
	return Transform3D(turn, Vector3(place.x, height, place.y))


func _beside_road(along: float, away: float) -> Vector3:
	var here := road.curve.sample_baked(along)
	var ahead := road.curve.sample_baked(along + 0.5)
	var back := road.curve.sample_baked(maxf(along - 0.5, 0.0))
	var point := here + (ahead - back).cross(Vector3.UP).normalized() * away
	return Vector3(point.x, get_height(point.x, point.z), point.z)


func _wood() -> Color:
	return Color(0.17, 0.115, 0.07) * _dice.randf_range(0.75, 1.2)


func _cone(top: float, bottom: float, height: float, sides: int) -> CylinderMesh:
	var cone := CylinderMesh.new()
	cone.top_radius = top
	cone.bottom_radius = bottom
	cone.height = height
	cone.radial_segments = sides
	cone.rings = 0
	return cone


func _add_lamp(at: Vector3, reach: float, energy: float) -> void:
	var lamp := OmniLight3D.new()
	lamp.position = at
	lamp.omni_range = reach
	lamp.light_color = LAMP_COLOR
	lamp.light_volumetric_fog_energy = 1.5
	lamp.set_meta("energy", energy)
	add_child(lamp)
	_lamps.append(lamp)


func _add_many(title: String, mesh: Mesh, places: Array[Transform3D], tint: float) -> MultiMeshInstance3D:
	var many := MultiMesh.new()
	many.transform_format = MultiMesh.TRANSFORM_3D
	many.use_colors = true
	many.mesh = mesh
	many.instance_count = places.size()
	for i: int in places.size():
		many.set_instance_transform(i, places[i])
		many.set_instance_color(i, Color.WHITE.darkened(_dice.randf_range(0.0, tint * 1.5)))
	var instance := MultiMeshInstance3D.new()
	instance.name = title
	instance.multimesh = many
	add_child(instance)
	return instance


func _add_mesh(title: String, mesh: Mesh) -> MeshInstance3D:
	var instance := MeshInstance3D.new()
	instance.name = title
	instance.mesh = mesh
	add_child(instance)
	return instance


func _add_body(title: String, layer: int) -> StaticBody3D:
	var body := StaticBody3D.new()
	body.name = title
	body.collision_layer = layer
	body.collision_mask = 0
	add_child(body)
	return body


func _collision(shape: Shape3D, at: Transform3D) -> CollisionShape3D:
	var collision := CollisionShape3D.new()
	collision.shape = shape
	collision.transform = at
	return collision
