extends VBoxContainer
## Minimal example of Background Data Files: the snippets of the wiki guide, in order, on a loading screen and in a shop.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Background-Data-Files
## Headless it runs every step once and quits, with a window it stays open.

const ITEMS_PATH := "user://items.json"
const COUNT := 100000


# 1. Load with a progress bar

var items: Array[Item] = []
var request: LoadRequest

func load_items() -> void:
	request = JSONDeserializer.request_deserialize_from_file_into("user://items.json", items)
	request.changed.connect(func(): $Bar.value = request.get_ratio())
	request.finished.connect(_on_loaded)
	request.failed.connect(_on_failed)


# 2. Show an error

func _on_failed(_error: Error) -> void:
	var result := request.get_result()
	$Message.text = "Line %d: %s" % [result.get_error_line(), result.get_error_message()]


# 3. Cancel

func _on_cancel_pressed() -> void:
	request.cancel()
	$Bar.hide()


# 4. Finish sooner behind a loading screen

func _hurry_load() -> void:
	request.frame_budget_msec = 30


# 5. Save while the game goes on

func save_items() -> void:
	var save := JSONSerializer.request_serialize_to_file("user://items.json", items)
	$Saving.show()
	save.finished.connect($Saving.hide)
	save.failed.connect(func(_error): $Message.text = save.get_result().get_error_message())
	# Not in the guide: the percentage on the saving sign.
	save.changed.connect(func(): $Saving.text = "Saving... %d %%" % roundi(save.get_ratio() * 100))


# The screens around the snippets

func _ready() -> void:
	# The names and the sign look like buttons that cannot be pressed.
	for label: Label in [$Shop/Sword, $Shop/Shield, $Saving]:
		label.add_theme_stylebox_override("normal", $Cancel.get_theme_stylebox("normal"))
	$Bar.value_changed.connect(func(value: float): $Bar/Percent.text = "%d %%" % roundi(value * 100))
	$Cancel.pressed.connect(_on_cancel_pressed)
	$Cancel.pressed.connect(_show_screen.bind("", false, "No items loaded", $Load))
	$Cancel.pressed.connect($Load.grab_focus)
	$Retry.pressed.connect(_start_load)
	$Load.pressed.connect(_start_load)
	$Shop/Buy.pressed.connect(_buy)
	_write_items()
	_start_load()
	if DisplayServer.get_name() == "headless":
		_run_every_step()


## Shows the parts of one screen. [param message] is the grey text, [param button] the button below, if any.
func _show_screen(title: String, loading: bool, message: String, button: Button = null) -> void:
	$Title.text = title
	$Title.visible = not title.is_empty()
	$Bar.visible = loading
	$Cancel.visible = loading
	$Message.text = message
	$Message.visible = not loading
	$Retry.visible = button == $Retry
	$Load.visible = button == $Load
	$Shop.hide()


func _start_load() -> void:
	_show_screen("Filling the shop", true, "")
	$Bar.value = 0.0
	load_items()
	_hurry_load()
	# After _on_failed() of the guide, which fills the message.
	request.failed.connect(func(_error: Error): _show_screen("The shop could not be loaded.", false, $Message.text, $Retry))


func _on_loaded() -> void:
	_show_screen("", false, "")
	$Shop.show()
	_show_prices()


func _show_prices() -> void:
	$Shop/Sword.text = "%s  %d" % [items[0].name, items[0].price]
	$Shop/Shield.text = "%s  %d" % [items[1].name, items[1].price]


## A sale: the shield gets dearer, and the shop is saved.
func _buy() -> void:
	items[1].price += 10
	_show_prices()
	$Saving.text = "Saving... 0 %"
	save_items()


func _write_items() -> void:
	var records: Array = range(1, COUNT + 1).map(func(id: int) -> Dictionary: return {"id": id, "name": "Item %d" % id, "price": id % 100})
	records[0] = {"id": 1, "name": "Sword", "price": 12}
	records[1] = {"id": 2, "name": "Shield", "price": 9}
	JSONSerializer.serialize_to_file(ITEMS_PATH, records)


## Headless: an error, a cancel, a full load and a sale.
func _run_every_step() -> void:
	# The third line of this file is broken.
	request.cancel()
	var file := FileAccess.open(ITEMS_PATH, FileAccess.WRITE)
	file.store_string("[\n{ \"id\": 1 },\n{ \"id\": }\n]")
	file.close()
	_start_load()
	await request.failed
	print($Title.text, " ", $Message.text)
	_write_items()
	$Retry.pressed.emit()
	$Cancel.pressed.emit()
	print($Message.text, ": ", items.size(), " items")
	$Load.pressed.emit()
	await request.finished
	print("Loaded: ", items.size(), " items")
	$Shop/Buy.pressed.emit()
	await $Saving.hidden
	print("Saved: ", $Shop/Shield.text)
	get_tree().quit()
