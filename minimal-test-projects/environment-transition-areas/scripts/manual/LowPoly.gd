extends RefCounted
## Puts simple shapes together into one mesh with flat faces and a color per face.

var _points := PackedVector3Array()
var _normals := PackedVector3Array()
var _colors := PackedColorArray()


## Adds a shape. `rough` moves each corner by up to that many metres, corners that touch stay together.
func add(shape: Mesh, at: Transform3D, color: Color, rough := 0.0) -> void:
	var faces := shape.get_faces()
	for i: int in range(0, faces.size(), 3):
		var a := at * _moved(faces[i], rough)
		var b := at * _moved(faces[i + 1], rough)
		var c := at * _moved(faces[i + 2], rough)
		var normal := (c - a).cross(b - a)
		if normal.length_squared() < 0.0000001:
			continue
		_points.append_array([a, b, c])
		normal = normal.normalized()
		_normals.append_array([normal, normal, normal])
		_colors.append_array([color, color, color])


func add_box(size: Vector3, at: Transform3D, color: Color) -> void:
	var box := BoxMesh.new()
	box.size = size
	add(box, at, color)


func build(material: Material) -> ArrayMesh:
	var arrays: Array = []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = _points
	arrays[Mesh.ARRAY_NORMAL] = _normals
	arrays[Mesh.ARRAY_COLOR] = _colors
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	mesh.surface_set_material(0, material)
	return mesh


func _moved(corner: Vector3, rough: float) -> Vector3:
	if rough == 0.0:
		return corner
	var key := Vector3i((corner * 100.0).round())
	return corner + Vector3(_random(key.x, key.y, key.z), _random(key.y, key.z, key.x), _random(key.z, key.x, key.y)) * rough


func _random(a: int, b: int, c: int) -> float:
	return float(hash(Vector3i(a, b, c)) % 2001) / 1000.0 - 1.0
