extends Control
## Minimal example of Queues and heaps with Array: a small battle with steps 1 to 4 and 7 of the wiki guide. Same as scripts/cs/Example.cs.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Array-Queues-And-Heaps


class Unit:
	var name: String
	var delay: int
	var attacks := 0

	func _init(unit_name: String, unit_delay: int) -> void:
		name = unit_name
		delay = unit_delay

	func attack() -> void:
		attacks += 1


# Fill and border of the circle of each unit.
const COLORS: Dictionary[String, Array] = {
	"Goblin": [Color("5f8f4e"), Color("344f2b")],
	"Archer": [Color("3f8b8b"), Color("234c4c")],
	"Orc": [Color("8a6a3c"), Color("4c3a21")],
	"Knight": [Color("a14b4b"), Color("592929")],
	"Wizard": [Color("7b5aa6"), Color("44325b")],
	"Troll": [Color("5b6f99"), Color("323d54")],
}

var gate: Array[Unit] = []
var turns: Array[Array] = []
var counter := 0

@onready var turns_row: HBoxContainer = $NextTurns/VBoxContainer/Row
@onready var gate_row: HBoxContainer = $Gate/VBoxContainer/Row
@onready var score_list: VBoxContainer = $BestScores/VBoxContainer/Scores
@onready var message: Label = $Message


func _ready() -> void:
	# 1. Let enemies wait at the gate
	gate.enqueue(Unit.new("Troll", 18))
	gate.enqueue(Unit.new("Goblin", 12))
	gate.enqueue(Unit.new("Orc", 15))
	# 2. Who acts next?
	for unit: Unit in [Unit.new("Goblin", 12), Unit.new("Archer", 14), Unit.new("Orc", 15), Unit.new("Knight", 21), Unit.new("Wizard", 21)]:
		add_unit_in_order(unit, unit.delay)
	# 7. Keep the best scores in order
	var better := func(a: Array, b: Array): return a[1] > b[1]
	var scores: Array[Array] = [["Mia", 400], ["Ben", 250]]
	var place := scores.insert_sorted_custom(["You", 300], better)
	print("You are number %d" % (place + 1))
	show_scores(scores, place)
	# One turn per second, until nobody is left.
	while not turns.is_empty():
		show_turns()
		show_gate()
		next_turn()
		await get_tree().create_timer(1.0).timeout
	show_turns()
	show_gate()
	message.text = "Victory!"
	print(message.text)
	if DisplayServer.get_name() == "headless":
		get_tree().quit()


func let_one_in(time: int) -> void:
	if gate.is_empty():
		return # Nobody waits.
	var unit: Unit = gate.dequeue()
	add_unit_in_order(unit, time + unit.delay)


func next_turn() -> void:
	var turn: Array = turns.dequeue_by_priority() # the smallest time
	var unit: Unit = turn[2]
	unit.attack()
	print("%s at %d" % [unit.name, turn[0]])
	if unit.attacks < 2:
		var next_time: int = turn[0] + unit.delay
		message.text = "%s attacks. Its next turn is at %d." % [unit.name, next_time]
		add_unit_in_order(unit, next_time) # back with a later time
	else:
		message.text = "%s attacks." % unit.name
		let_one_in(turn[0]) # The unit leaves, there is room for the next one.


# 4. Two units at the same time: the counter keeps the order in which they came.
func add_unit_in_order(unit: Unit, time: int) -> void:
	counter += 1
	turns.enqueue_by_priority([time, counter, unit])


# 3. Show the whole turn order
func show_turns() -> void:
	clear(turns_row)
	turns.sort() # It stays a priority queue.
	for i in turns.size():
		var entry := add_unit_entry(turns_row, turns[i][2], 78, i == 0)
		add_label(entry, "at %d" % turns[i][0], 23, HORIZONTAL_ALIGNMENT_CENTER).modulate.a = 0.5
	if turns.is_empty():
		add_label(turns_row, "The battle is over", 104).modulate.a = 0.5


func show_gate() -> void:
	clear(gate_row)
	for unit in gate:
		add_unit_entry(gate_row, unit, 72, false)
	if gate.is_empty():
		add_label(gate_row, "Nobody waits at the gate", 79).modulate.a = 0.5


func show_scores(scores: Array[Array], place: int) -> void:
	for i in scores.size():
		var row := add_label(score_list, "%d. %s" % [i + 1, scores[i][0]], 27)
		var style := StyleBoxFlat.new()
		style.bg_color = Color(1, 1, 1, 0.2 if i == place else 0.0)
		style.set_corner_radius_all(3)
		style.content_margin_left = 8
		style.content_margin_bottom = 2
		row.add_theme_stylebox_override("normal", style)
		var points := add_label(row, str(scores[i][1]), 25, HORIZONTAL_ALIGNMENT_RIGHT)
		points.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		points.offset_right = -8
		points.offset_bottom = -2


func add_unit_entry(row: HBoxContainer, unit: Unit, width: int, is_next: bool) -> VBoxContainer:
	var entry := VBoxContainer.new()
	entry.custom_minimum_size.x = width
	entry.add_theme_constant_override("separation", 0)
	row.add_child(entry)
	var circle := add_label(entry, unit.name[0], 54, HORIZONTAL_ALIGNMENT_CENTER)
	circle.custom_minimum_size.x = 54
	circle.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	circle.add_theme_font_size_override("font_size", 22)
	var style := StyleBoxFlat.new()
	style.bg_color = COLORS[unit.name][0]
	style.border_color = Color.WHITE if is_next else COLORS[unit.name][1]
	style.set_border_width_all(3)
	style.set_corner_radius_all(27)
	style.corner_detail = 16
	circle.add_theme_stylebox_override("normal", style)
	add_label(entry, unit.name, 26, HORIZONTAL_ALIGNMENT_CENTER).vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
	return entry


func add_label(parent: Control, text: String, height: int, alignment := HORIZONTAL_ALIGNMENT_LEFT) -> Label:
	var label := Label.new()
	label.text = text
	label.custom_minimum_size.y = height
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.horizontal_alignment = alignment
	parent.add_child(label)
	return label


func clear(row: HBoxContainer) -> void:
	for child in row.get_children():
		child.free()
