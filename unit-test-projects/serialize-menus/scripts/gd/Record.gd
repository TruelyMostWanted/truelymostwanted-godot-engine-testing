class_name MenuRecord
extends Resource
## Record class of the serialize-menus checks.

@export var id: int = 0
@export var label: String = "torch"
@export var price: float = 1.5


func make_items() -> Array[MenuRecord]:
	var items: Array[MenuRecord] = []
	for index in 3:
		var record := MenuRecord.new()
		record.id = index + 1
		record.label = "item%d" % (index + 1)
		record.price = 1.5 * (index + 1)
		items.append(record)
	return items


func make_typed_array() -> Array[MenuRecord]:
	var items: Array[MenuRecord] = []
	return items
