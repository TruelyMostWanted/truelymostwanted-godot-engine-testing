# star_map.gd
class_name StarMap extends AStar2D
## Planets without positions. Only the fuel of the jumps counts.

var _planets: Array[String] = []
var _fuel: Dictionary[Vector2i, float] = {}


func add_jump(from: String, to: String, fuel: float) -> void:
	var a := _get_or_add(from)
	var b := _get_or_add(to)
	connect_points(a, b)
	_fuel[Vector2i(a, b)] = fuel
	_fuel[Vector2i(b, a)] = fuel


func remove_jump(from: String, to: String) -> void:
	disconnect_points(_planets.find(from), _planets.find(to))


## The planets on the cheapest way. Empty if there is none.
func get_route(from: String, to: String) -> Array[String]:
	var route: Array[String] = []
	if from in _planets and to in _planets:
		for point in get_id_path(_planets.find(from), _planets.find(to)):
			route.append(_planets[point])
	return route


func _get_or_add(planet: String) -> int:
	if planet not in _planets:
		_planets.append(planet)
		add_point(_planets.size() - 1, Vector2.ZERO)
	return _planets.find(planet)


func _compute_cost(from_id: int, to_id: int) -> float:
	return _fuel[Vector2i(from_id, to_id)]


func _estimate_cost(_from_id: int, _end_id: int) -> float:
	return 0.0
