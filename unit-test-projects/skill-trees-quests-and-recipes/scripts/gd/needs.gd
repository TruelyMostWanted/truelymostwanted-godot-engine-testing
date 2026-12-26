# needs.gd
class_name Needs
## Every function takes a Dictionary: the id of an entry -> the ids it needs.

const MAX_STEPS := 300 # Much deeper tables would crash, as the functions call themselves.


## Everything that is missing for `goal`, the goal included, in an order that works.
static func get_missing(needs: Dictionary, goal: String, done: Array = []) -> Array[String]:
	var order: Array[String] = []
	_collect(needs, goal, done, {}, order)
	return order


## Everything that is not done yet, but has all it needs.
static func get_open(needs: Dictionary, done: Array) -> Array[String]:
	var open: Array[String] = []
	for id: String in needs:
		if id not in done and _has_all(needs[id], done):
			open.append(id)
	return open


## The first mistake in the table as a text: an id that does not exist, or a circle. Empty if all is well.
static func find_mistake(needs: Dictionary) -> String:
	var checked := {}
	for id: String in needs:
		var mistake := _check(needs, id, [], checked)
		if mistake:
			return mistake
	return ""


static func _has_all(ids: Variant, done: Array) -> bool:
	for id: String in ids:
		if id not in done:
			return false
	return true


static func _collect(needs: Dictionary, id: String, done: Array, seen: Dictionary, order: Array[String]) -> void:
	if id in done or id in seen or id not in needs:
		return
	seen[id] = true
	for need: String in needs[id]:
		_collect(needs, need, done, seen, order)
	order.append(id)


static func _check(needs: Dictionary, id: String, way: Array, checked: Dictionary) -> String:
	if id in way:
		return "Circle: " + " -> ".join(way.slice(way.find(id)) + [id])
	if id in checked:
		return ""
	if id not in needs:
		return "%s needs %s, which does not exist." % [way.back(), id]
	if way.size() == MAX_STEPS:
		return "%s is more than %d steps deep." % [way[0], MAX_STEPS]
	var steps := 1
	for need: String in needs[id]:
		var mistake := _check(needs, need, way + [id], checked)
		if mistake:
			return mistake
		steps = maxi(steps, checked[need] + 1)
	if steps > MAX_STEPS:
		return "%s is more than %d steps deep." % [id, MAX_STEPS]
	checked[id] = steps
	return ""
