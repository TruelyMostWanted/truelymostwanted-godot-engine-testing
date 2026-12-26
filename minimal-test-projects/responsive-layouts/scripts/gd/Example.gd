extends Control
## Example of Responsive Layouts: the title screen (example_gd.tscn) and the inventory (inventory_gd.tscn) of the wiki guide.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Responsive-Layouts


func _ready() -> void:
	$Shapes/Desktop.pressed.connect(_set_window_size.bind(Vector2i(1152, 648)))
	$Shapes/Tablet.pressed.connect(_set_window_size.bind(Vector2i(800, 600)))
	$Shapes/Phone.pressed.connect(_set_window_size.bind(Vector2i(411, 914)))

	if has_node("Layout"):
		_make_inventory()
	else:
		_make_title_screen()

	if DisplayServer.get_name() == "headless":
		await get_tree().process_frame
		await get_tree().process_frame
		var container: ResponsiveContainer = $Layout if has_node("Layout") else $Safe/Column/Menu
		print("Layout in use: ", container.get_active_rule())
		get_tree().quit()


func _set_window_size(shape: Vector2i) -> void:
	get_window().size = shape


# 7. Do more when the layout changes
func _make_title_screen() -> void:
	$Safe/Column/Menu.rule_changed.connect(_on_rule_changed)
	$Safe/Column/Menu/Continue.grab_focus()


func _on_rule_changed(rule: ResponsiveRule) -> void:
	$Safe/Column/Logo.visible = rule != null


# 9. Put one inside another
func _make_inventory() -> void:
	$Layout.rules = [preload("res://responsive-layouts/resources/wide.tres")] as Array[ResponsiveRule]
	$Layout/Cards.wrap = FlexContainer.WRAP_WRAP
	$Layout/Cards.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var beside := ResponsiveRule.new()
	beside.resource_name = "Beside"
	beside.min_width = 420
	beside.align_items = FlexContainer.ALIGN_START
	beside.gap = 8
	$Layout/Details.rules = [beside] as Array[ResponsiveRule]
	$Layout/Details.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	$Layout/Cards/Card1.grab_focus()
