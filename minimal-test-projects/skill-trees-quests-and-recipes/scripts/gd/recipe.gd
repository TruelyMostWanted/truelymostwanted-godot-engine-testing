# recipe.gd
class_name Recipe extends Resource

@export var id: String
@export var materials: Dictionary[String, int]


## How much of everything `id` takes. `recipes`: the id of an item -> its materials.
static func get_amounts(recipes: Dictionary, id: String, count: int = 1) -> Dictionary[String, int]:
	var amounts: Dictionary[String, int] = { id: count }
	var order := Needs.get_missing(recipes, id)
	order.reverse()
	for item in order:
		for material: String in recipes[item]:
			amounts[material] = amounts.get(material, 0) + amounts[item] * recipes[item][material]
	return amounts
