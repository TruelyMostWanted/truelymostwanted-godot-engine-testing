extends PanelContainer
## Minimal example of Range Sliders: the shop with a price filter, the snippets of the wiki guide in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Range-Sliders
## Step 1 is the scene, step 10 is DamageBar.gd. The shop, the number fields and the level of the guide share this script.

# 2. Filter when the player lets go
@onready var price: HRangeSlider = %PriceSlider
@onready var goods: GridContainer = %Goods
# 3. Add two number fields
@onready var from: SpinBox = %From
@onready var to: SpinBox = %To
# 7. Let the slider stand: hidden in the shop, the mockup has no level.
@onready var level: VRangeSlider = %LevelSlider


func _ready() -> void:
	# 2. Filter when the player lets go
	price.values_changed.connect(_on_price_values_changed)
	price.drag_ended.connect(_on_price_drag_ended)
	show_goods()

	# 3. Add two number fields
	from.value_changed.connect(_on_from_value_changed)
	to.value_changed.connect(_on_to_value_changed)
	price.values_changed.connect(_on_price_values_changed_for_fields)
	_on_price_values_changed_for_fields(price.lower_value, price.upper_value)

	# The number of goods of the mockup.
	for item: Control in goods.get_children():
		item.visibility_changed.connect(_count_goods)
	_count_goods()

	# 4. Set both handles by code
	%Reset.pressed.connect(_on_reset_pressed)
	var last_visit := ConfigFile.new()
	last_visit.set_value("price", "lower", 1000.0)
	last_visit.set_value("price", "upper", 25000.0)
	restore_filter(last_visit)

	# 5. Keep a distance between the handles
	level.min_distance = 4

	# 6. Choose how far a key moves
	price.custom_arrow_step = 100

	# 7. Let the slider stand
	level.min_value = 1
	level.max_value = 60
	level.set_values(10, 30)

	# 8. Make it fit for touch
	if DisplayServer.is_touchscreen_available():
		price.add_theme_constant_override("grab_area_size", 44)

	# With a window the shop stays open. Headless it shows each step and quits.
	if DisplayServer.get_name() != "headless":
		return
	print("Level: ", level.lower_value, " to ", level.upper_value)
	from.value = 30000  # Stops at the upper handle.
	print("From: ", from.value)
	_on_reset_pressed()
	print("Show all: ", price.lower_value, " to ", price.upper_value, ", goods: ", %Count.text)
	# 9. Change the range later
	set_highest_price(150000)
	print("Highest price: ", price.max_value, ", upper value: ", price.upper_value)
	get_tree().quit()


# 2. Filter when the player lets go
func _on_price_values_changed(_lower: float, _upper: float) -> void:
	if not price.is_dragging():
		show_goods()

func _on_price_drag_ended(value_changed: bool) -> void:
	if value_changed:
		show_goods()

func show_goods() -> void:
	for item: Control in goods.get_children():
		var cost: float = item.get_meta("price")
		item.visible = cost >= price.lower_value and cost <= price.upper_value


# 3. Add two number fields
func _on_from_value_changed(value: float) -> void:
	price.lower_value = value
	from.set_value_no_signal(price.lower_value)

func _on_to_value_changed(value: float) -> void:
	price.upper_value = value
	to.set_value_no_signal(price.upper_value)

func _on_price_values_changed_for_fields(lower: float, upper: float) -> void:
	from.set_value_no_signal(lower)
	to.set_value_no_signal(upper)


# 4. Set both handles by code
func _on_reset_pressed() -> void:
	price.set_values(price.min_value, price.max_value)

func restore_filter(filter: ConfigFile) -> void:
	var lower: float = filter.get_value("price", "lower", price.min_value)
	var upper: float = filter.get_value("price", "upper", price.max_value)
	price.set_values_no_signal(lower, upper)
	_on_price_values_changed_for_fields(price.lower_value, price.upper_value)
	show_goods()


# 9. Change the range later
func set_highest_price(highest: float) -> void:
	var no_limit := price.upper_value == price.max_value
	price.max_value = highest
	if no_limit:
		price.upper_value = highest


func _count_goods() -> void:
	var shown: int = goods.get_children().filter(func(item: Control) -> bool: return item.visible).size()
	%Count.text = "%d goods" % shown
