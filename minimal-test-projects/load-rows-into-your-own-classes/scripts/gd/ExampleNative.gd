extends Node
## Example of rows in a native C++ class: ShopItemNative from the GDExtension in unit-test-projects/load-rows-into-your-own-classes/native/
## (build steps: its README.md). Not run by the runner: the guides project does not load that extension.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/User-Class-Rows


func _ready() -> void:
	var file := FileAccess.open("user://native_items.csv", FileAccess.WRITE)
	if file == null:
		push_error("Cannot write user://native_items.csv")
		get_tree().quit(1)
		return
	file.store_string("id,item_name,item_type,rarity,weight\n1,Sword,WEAPON,common,2.5\n2,Plate,Armor,Rare,9.0\n")
	file.close()
	var items := Array([], TYPE_OBJECT, &"ShopItemNative", null)
	var error := CSVDeserializer.deserialize_from_file_into("user://native_items.csv", items)
	print("Loaded ", items.size(), " items, error ", error)
	for item in items:
		print(item.id, " ", item.item_name, " ", item.item_type)
	var reader := DataTableReader.new()
	var open_error := reader.open("user://native_items.csv", DataTable.create_from_array(items).layout)
	if open_error != OK:
		push_error("Cannot open the reader: %s" % error_string(open_error))
		get_tree().quit(1)
		return
	var flyweight: Object = ClassDB.instantiate(&"ShopItemNative")
	reader.read_each_into(flyweight, func(item: Object) -> bool:
		print("Row: ", item.item_name)
		return false)
	# The same load, written in C++ (native/src/shop_item_native.cpp, ShopItemNative::load_rows).
	# In your own project: ShopItemNative.load_rows(path).
	var from_cpp: Array = ClassDB.class_call_static(&"ShopItemNative", &"load_rows", "user://native_items.csv")
	print("From C++: ", from_cpp.size(), " items")
	DirAccess.remove_absolute("user://native_items.csv")
	get_tree().quit()
