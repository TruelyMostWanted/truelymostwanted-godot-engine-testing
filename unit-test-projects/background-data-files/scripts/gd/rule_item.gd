class_name RuleItem
extends Resource
## One variable of every kind that the value rules of the data formats (REQ-40) name. Also used by scripts/cs/Test.cs.

enum Rarity { COMMON, RARE }

@export var id: int
@export var label: String
@export var weight: float
@export var active: bool
@export var rarity: Rarity
@export var tint: Color
@export var grid_size: Vector2i
@export var tags: PackedStringArray
@export var reward: Item
@export var parts: Array[Item]


static func make_empty_list() -> Array[RuleItem]:
	return []


## Two full records: an object and a list of objects inside each.
static func make_list() -> Array[RuleItem]:
	var list: Array[RuleItem] = []
	for index: int in 2:
		var item := RuleItem.new()
		item.id = index + 1
		item.label = "say \"hi\", %d" % index
		item.weight = 2.5
		item.active = true
		item.rarity = Rarity.RARE
		item.tint = Color8(255, 128, 0)
		item.grid_size = Vector2i(2, 3)
		item.tags = ["melee", "a,b"]
		item.reward = _make_part(50)
		item.parts = [_make_part(7), _make_part(8 + index)]
		list.append(item)
	return list


static func _make_part(part_id: int) -> Item:
	var part := Item.new()
	part.id = part_id
	part.name = "part %d" % part_id
	part.price = part_id * 2
	return part


## Every value as text: two records are equal when their texts are.
func as_text() -> String:
	var texts: Array[String] = []
	for part: Item in [reward] + parts:
		texts.append("null" if part == null else "%d %s %d" % [part.id, part.name, part.price])
	return str([id, label, weight, active, rarity, tint.to_html(), grid_size, tags, texts])
