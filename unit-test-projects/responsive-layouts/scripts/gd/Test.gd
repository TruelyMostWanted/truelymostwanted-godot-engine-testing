extends FeatureTest
## Checks of Responsive Layouts, one per requirement of #962. Same tests as scripts/cs/Test.cs.
## REQ-23 is this file in both languages, REQ-24 the same checks in every export.

var _wide: ResponsiveRule = preload("res://resources/wide.tres")
var _window: Window # A window inside the game, so its shape can change without a screen.


func _run_tests() -> void:
	get_window().gui_embed_subwindows = true
	_window = Window.new()
	_window.size = Vector2i(1152, 648)
	add_child(_window)
	await _frame()
	await _test_row_and_column()
	await _test_width_of_the_container()
	await _test_aspect_ratio()
	await _test_highest_limit()
	await _test_no_room()
	await _test_values_of_a_rule()
	await _test_signal_and_question()
	await _test_shared_file()
	_test_wrong_numbers()
	await _test_safe_area()
	await _test_nested()


func _frame() -> void:
	await get_tree().process_frame


func _rule(min_width: int, min_aspect_ratio := 0.0) -> ResponsiveRule:
	var rule := ResponsiveRule.new()
	rule.min_width = min_width
	rule.min_aspect_ratio = min_aspect_ratio
	return rule


## A column with four children of 100 x 40, so the row needs 400.
func _menu(width: float, rules: Array[ResponsiveRule]) -> ResponsiveContainer:
	var menu := ResponsiveContainer.new()
	menu.direction = FlexContainer.DIRECTION_COLUMN
	menu.gap = 0
	menu.line_gap = 0
	menu.rules = rules
	for i in 4:
		var child := Control.new()
		child.custom_minimum_size = Vector2(100, 40)
		menu.add_child(child)
	_window.add_child(menu)
	menu.size = Vector2(width, 300)
	return menu


func _place(menu: ResponsiveContainer, index: int) -> Vector2:
	return menu.get_child(index).position


func _test_row_and_column() -> void:
	var menu := _menu(500, [_rule(400)])
	await _frame()
	expect_equal(_place(menu, 1), Vector2(100, 0), "REQ-1 a row when there is room")
	menu.size.x = 300
	await _frame()
	expect_equal(_place(menu, 1), Vector2(0, 40), "REQ-1 a column when not")
	menu.queue_free()


func _test_width_of_the_container() -> void:
	var rule := _rule(400)
	var sidebar := _menu(160, [rule])
	var page := _menu(900, [rule])
	await _frame()
	expect_equal(sidebar.get_active_rule(), null, "REQ-2 a column in the sidebar of a wide window")
	expect_equal(page.get_active_rule(), rule, "REQ-2 a row in the page of the same window")
	sidebar.queue_free()
	page.queue_free()


func _test_aspect_ratio() -> void:
	var rule := _rule(0, 1.0)
	var menu := _menu(500, [rule])
	await _frame()
	expect_equal(menu.get_active_rule(), rule, "REQ-3 window wider than high")
	_window.size = Vector2i(411, 914)
	await _frame()
	expect_equal(menu.get_active_rule(), null, "REQ-3 window higher than wide")
	_window.size = Vector2i(1152, 648)
	menu.queue_free()


func _test_highest_limit() -> void:
	var small := _rule(400)
	var middle := _rule(600)
	var large := _rule(800)
	var menu := _menu(700, [large, small, middle])
	await _frame()
	expect_equal(menu.get_active_rule(), middle, "REQ-4 the highest limit that is reached")
	menu.rules = [middle, large, small]
	await _frame()
	expect_equal(menu.get_active_rule(), middle, "REQ-4 the same in another order")
	menu.queue_free()


func _test_no_room() -> void:
	var row := _rule(200)
	var lines := _rule(100)
	lines.wrap = FlexContainer.WRAP_WRAP
	var menu := _menu(300, [row, lines])
	await _frame()
	expect_equal(menu.get_active_rule(), lines, "REQ-5 no room for the row, the next smaller rule")
	menu.size.x = 400
	await _frame()
	expect_equal(menu.get_active_rule(), row, "REQ-5 the row as soon as it fits")
	menu.queue_free()


func _test_values_of_a_rule() -> void:
	var rule := _rule(0)
	rule.direction = FlexContainer.DIRECTION_ROW
	rule.wrap = FlexContainer.WRAP_WRAP
	rule.justify = FlexContainer.JUSTIFY_END
	rule.align_items = FlexContainer.ALIGN_START
	rule.gap = 20
	rule.line_gap = 10
	var menu := _menu(250, [rule])
	await _frame()
	expect_equal(_place(menu, 0), Vector2(30, 0), "REQ-7 justify and gap")
	expect_equal(_place(menu, 2), Vector2(30, 50), "REQ-7 wrap and line_gap")
	expect_equal(menu.get_child(0).size, Vector2(100, 40), "REQ-7 align_items")
	rule.direction = FlexContainer.DIRECTION_COLUMN
	rule.wrap = FlexContainer.WRAP_NONE
	rule.justify = FlexContainer.JUSTIFY_START
	rule.gap = -1
	menu.gap = 6
	await _frame()
	expect_equal(_place(menu, 1), Vector2(0, 46), "REQ-7 direction, and -1 takes the gap of the container")
	menu.queue_free()


func _test_signal_and_question() -> void:
	var rule := _rule(400)
	var menu := _menu(300, [rule])
	await _frame()
	var heard: Array = []
	menu.rule_changed.connect(func(active: ResponsiveRule) -> void: heard.append(active))
	menu.size.x = 500
	await _frame()
	menu.size.x = 300
	await _frame()
	expect_equal(heard, [rule, null], "REQ-12 rule_changed says which rule applies")
	expect_equal(menu.find_rule(500, 1.0), rule, "REQ-12 find_rule for a wide size")
	expect_equal(menu.find_rule(300, 1.0), null, "REQ-12 find_rule for a narrow size")
	menu.queue_free()


func _test_shared_file() -> void:
	var first := _menu(600, [_wide])
	var second := _menu(800, [_wide])
	await _frame()
	expect(first.get_active_rule() == _wide and second.get_active_rule() == _wide, "REQ-13 two menus use wide.tres")
	_wide.min_aspect_ratio = 2.0
	await _frame()
	expect(first.get_active_rule() == null and second.get_active_rule() == null, "REQ-13 a change of the file reaches both")
	_wide.min_aspect_ratio = 1.0
	first.queue_free()
	second.queue_free()


# Both lines print an error, that is what they check. The warnings are only in the editor: unit tests of the engine.
func _test_wrong_numbers() -> void:
	var rule := _rule(400, 1.0)
	rule.min_width = -600
	expect_equal(rule.min_width, 400, "REQ-21 a negative width changes nothing")
	rule.min_aspect_ratio = NAN
	expect_equal(rule.min_aspect_ratio, 1.0, "REQ-21 a ratio that is not a number changes nothing")


func _test_safe_area() -> void:
	var safe := SafeAreaContainer.new()
	var child := Control.new()
	safe.add_child(child)
	_window.add_child(safe)
	safe.size = Vector2(300, 200)
	await _frame()
	expect_equal(child.get_rect(), Rect2(0, 0, 300, 200), "REQ-23 SafeAreaContainer without a notch")
	expect_equal(safe.get_safe_margin(SIDE_LEFT), 0.0, "REQ-23 get_safe_margin without a notch")
	safe.safe_sides &= ~SafeAreaContainer.SAFE_SIDE_BOTTOM
	expect_equal(safe.safe_sides, SafeAreaContainer.SAFE_SIDE_LEFT | SafeAreaContainer.SAFE_SIDE_TOP | SafeAreaContainer.SAFE_SIDE_RIGHT, "REQ-23 safe_sides without the bottom")
	safe.queue_free()


# The inventory of the guide with the three windows of its table.
func _test_nested() -> void:
	var beside := _rule(420)
	beside.gap = 8
	var details := ResponsiveContainer.new()
	details.direction = FlexContainer.DIRECTION_COLUMN
	details.gap = 8
	details.rules = [beside]
	details.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var picture := Control.new()
	picture.custom_minimum_size = Vector2(128, 128)
	details.add_child(picture)
	var cards := FlexContainer.new()
	cards.wrap = FlexContainer.WRAP_WRAP
	cards.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for i in 12:
		var card := Control.new()
		card.custom_minimum_size = Vector2(96, 96)
		cards.add_child(card)
	var layout := ResponsiveContainer.new()
	layout.direction = FlexContainer.DIRECTION_COLUMN
	layout.gap = 16
	layout.rules = [_wide]
	layout.add_child(cards)
	layout.add_child(details)
	_window.add_child(layout)

	var changes: Array = []
	details.rule_changed.connect(func(active: ResponsiveRule) -> void: changes.append(active))
	# Size of the window, width of the details, rule of the layout, rule of the details.
	var table: Array[Array] = [
		[Vector2i(1152, 648), 568.0, _wide, beside],
		[Vector2i(800, 600), 392.0, _wide, null],
		[Vector2i(411, 914), 379.0, null, null],
	]
	for row in table:
		_window.size = row[0]
		layout.size = Vector2(row[0]) - Vector2(32, 32)
		await _frame()
		expect_equal(details.size.x, row[1], "REQ-26 width of the details at %s" % row[0])
		expect_equal(layout.get_active_rule(), row[2], "REQ-26 outer rule at %s" % row[0])
		expect_equal(details.get_active_rule(), row[3], "REQ-26 inner rule at %s" % row[0])
	for i in 3:
		await _frame()
	expect_equal(changes, [beside, null], "REQ-26 one change per new size, then rest")
	layout.queue_free()
