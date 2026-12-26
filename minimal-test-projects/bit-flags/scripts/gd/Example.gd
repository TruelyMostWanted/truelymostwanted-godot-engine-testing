extends PanelContainer
## Minimal example of Bit Flags: the menu that chooses what a tower attacks, the snippets of the wiki guide in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Bit-Flags
## Step 1 is in project.godot, step 2 is the node Targets in the scene, step 10 is targets_property.gd.

@onready var targets: BitmaskEdit = %Targets

var tower: Tower  # Null while several towers are selected.
var towers: Array[Tower]


func _ready() -> void:
	targets.value_changed.connect(_on_targets_value_changed)
	targets.bit_toggled.connect(_on_targets_bit_toggled)
	%All.pressed.connect(_on_all_pressed)
	%None.pressed.connect(_on_none_pressed)
	%Close.pressed.connect(hide)

	var all_towers: Array[Tower]
	all_towers.assign(%Towers.get_children())
	%One.pressed.connect(open.bind(all_towers[0]))
	%Three.pressed.connect(open_all.bind(all_towers))

	# 8. Make it fit for touch
	if DisplayServer.is_touchscreen_available():
		targets.add_theme_constant_override("cell_height", 44)
		targets.columns = 1

	# 3. Show a tower and keep the choice
	open(all_towers[0])

	# With a window the menu stays open. Headless it shows each step and quits.
	if DisplayServer.get_name() != "headless":
		return
	print("Walkers: ", tower.can_attack(1), ", Flyers: ", tower.can_attack(2))
	if targets.get_bit_value(3):
		print("On: ", targets.get_bit_name(3))
	targets.set_bit_value(4, true)
	print("Bosses on: ", targets.value)
	_on_all_pressed()
	print("All: ", tower.targets)
	_on_none_pressed()
	print("None: ", tower.targets)
	tower.targets = 5
	open_all(all_towers)
	print("Walkers mixed: ", targets.is_bit_mixed(1), ", Swimmers on: ", targets.get_bit_value(3))
	_show_layers()
	_show_unlocks()
	_save_number()
	get_tree().quit()


# 3. Show a tower and keep the choice
func open(selected: Tower) -> void:
	tower = selected
	towers = [selected]
	targets.value = tower.targets
	%Title.text = tower.name
	%Selected.text = "1 tower selected"
	show()
	targets.grab_focus()  # For players with a keyboard or gamepad.

func _on_targets_value_changed(value: int) -> void:
	if tower:
		tower.targets = value


# 4. Add buttons for all and none
func _on_all_pressed() -> void:
	targets.value = 15  # 1 + 2 + 4 + 8
	for selected in towers:
		selected.targets = targets.value

func _on_none_pressed() -> void:
	targets.value = 0
	for selected in towers:
		selected.targets = targets.value


# 5. Change several towers at once
func open_all(selected: Array[Tower]) -> void:
	tower = null
	towers = selected
	var values := PackedInt64Array()
	for one in towers:
		values.append(one.targets)
	targets.show_values(values)
	%Title.text = "Towers"
	%Selected.text = "%d towers selected" % towers.size()
	show()

func _on_targets_bit_toggled(bit_number: int, toggled_on: bool) -> void:
	var bit := 1 << (bit_number - 1)
	for one in towers:
		if toggled_on:
			one.targets |= bit
		else:
			one.targets &= ~bit


# 6. Show the layer names of the project
func _show_layers() -> void:
	var body := StaticBody2D.new()
	body.collision_mask = 6
	var layers := BitmaskEdit.new()
	layers.names_setting = "layer_names/2d_physics"
	layers.value = body.collision_mask
	layers.value_changed.connect(func(value: int) -> void: body.collision_mask = value)
	print("Layers 2 and 3: ", layers.get_bit_value(2) and layers.get_bit_value(3))
	layers.free()
	body.free()


# 7. Use more than 64 bits
func _show_unlocks() -> void:
	var unlocks := BitmaskEdit.new()
	unlocks.bit_count = 96
	unlocks.columns = 16
	unlocks.value = 1
	unlocks.high_value = 32
	print("Bit 70: ", unlocks.get_bit_value(70))
	unlocks.free()


# 9. Save the number
func _save_number() -> void:
	var config := ConfigFile.new()
	config.set_value("tower", "targets", towers[0].targets)
	towers[0].targets = config.get_value("tower", "targets", 5)
	print("ConfigFile: ", towers[0].targets)

	var number := (1 << 60) + 1  # Too large for the float of JSON.
	var json := JSON.stringify({"unlocks": str(number)})
	var data: Dictionary = JSON.parse_string(json)
	print("JSON: ", int(data["unlocks"]) == number)
