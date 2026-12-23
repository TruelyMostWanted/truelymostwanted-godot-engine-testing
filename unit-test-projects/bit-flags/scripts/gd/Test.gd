extends FeatureTest
## Checks of BitmaskEdit, one group per requirement of #1068 with the proof "project". Same tests as scripts/cs/Test.cs.
## Each "ERROR" in the console belongs to a line "expected error": the last check counts them.

const SCENE_PATH: String = "user://bit_flags.tscn"

var _errors := ErrorCounter.new()
var _expected_errors: int = 0


class ErrorCounter extends Logger:
	var count: int = 0
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, _code: String, _rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		if error_type != ERROR_TYPE_WARNING:
			_mutex.lock()
			count += 1
			_mutex.unlock()


func _run_tests() -> void:
	OS.add_logger(_errors)
	_test_bits()
	_test_names()
	_test_units()
	await _test_player()
	_test_hidden_bits()
	_test_wrong_input()
	_test_save()
	_test_api()
	expect_equal(_errors.count, _expected_errors, "no other error in the console")
	OS.remove_logger(_errors)


func _expect_error(action: Callable, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _errors.count
	action.call()
	expect_equal(_errors.count, before + 1, "%s: one error in the console" % message)
	_expected_errors += 1


func _send_key(key: Key) -> void:
	for pressed: bool in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()


func _test_bits() -> void:
	var edit := BitmaskEdit.new()
	for count: int in [8, 32, 64, 128]:
		edit.bit_count = count
		expect_equal(edit.bit_count, count, "REQ-1: %d bits" % count)

	var right: int = 0
	for number: int in range(1, 129):
		edit.set_bit_value(number, true)
		var bit: int = 1 << ((number - 1) % 64)
		var low: int = bit if number <= 64 else 0
		var high: int = bit if number > 64 else 0
		if edit.get_bit_value(number) and edit.value == low and edit.high_value == high:
			right += 1
		edit.set_bit_value(number, false)
	expect_equal(right, 128, "REQ-1, REQ-13: each bit on its own, by the number of its cell")
	expect_equal([edit.value, edit.high_value], [0, 0], "REQ-13: each bit is off again")

	edit.value = 5
	expect(edit.get_bit_value(1) and not edit.get_bit_value(2) and edit.get_bit_value(3), "REQ-13: 5 is Walkers and Swimmers")
	edit.set_bit_value(4, true)
	expect_equal(edit.value, 13, "REQ-13: Bosses on")
	edit.set_bit_value(64, true)
	expect(edit.value < 0 and edit.get_bit_value(1), "REQ-13: bit 64 makes the number negative, the bits are right")
	edit.free()


func _test_names() -> void:
	var edit := BitmaskEdit.new()
	expect_equal(edit.get_bit_name(1), "", "REQ-2: no names from the start")
	edit.names_setting = "game/targets"
	expect_equal([edit.get_bit_name(1), edit.get_bit_name(4), edit.get_bit_name(5)], ["Walkers", "Bosses", ""], "REQ-2: names from an own list")
	edit.names_setting = "layer_names/2d_physics"
	expect_equal([edit.get_bit_name(1), edit.get_bit_name(2), edit.get_bit_name(3)], ["Walls", "", "Water"], "REQ-2: names of the layers")
	edit.bit_count = 64
	edit.names_setting = "layer_names/node_tags"
	expect_equal([edit.get_bit_name(1), edit.get_bit_name(2), edit.get_bit_name(64)], ["Boss", "", "Burning"], "REQ-2: names of the node tags")
	var suggested: PackedStringArray = []
	for property: Dictionary in edit.get_property_list():
		if property["name"] == "names_setting":
			suggested = String(property["hint_string"]).split(",")
	expect_equal(suggested.size(), 8, "REQ-2: the inspector suggests eight groups")
	expect(suggested.has("layer_names/node_tags"), "REQ-2: the node tags are one of them")
	edit.names_setting = "game/target"
	expect_equal(edit.get_bit_name(1), "", "REQ-2: a wrong path gives no names and no error")

	edit.names_setting = "game/targets"
	edit.bit_names = ["Ground", "", "Water"]
	expect_equal([edit.get_bit_name(1), edit.get_bit_name(2), edit.get_bit_name(3), edit.get_bit_name(4)], ["Ground", "Flyers", "Water", "Bosses"], "REQ-3: the names of the script win, bit by bit")
	edit.bit_names = []
	expect_equal(edit.get_bit_name(1), "Walkers", "REQ-3: without them, the project settings are back")
	edit.free()


func _test_units() -> void:
	var edit := BitmaskEdit.new()
	edit.high_value = 1
	edit.show_values([5, 4, 4])
	expect(edit.is_bit_mixed(1) and not edit.get_bit_value(1), "REQ-11: Walkers is mixed and counts as off")
	expect(edit.get_bit_value(3) and not edit.is_bit_mixed(3), "REQ-11: Swimmers is on in all")
	expect(not edit.get_bit_value(2) and not edit.is_bit_mixed(2), "REQ-11: Flyers is off in all")
	expect_equal([edit.value, edit.high_value], [4, 1], "REQ-11: the number has only the bits that are on in all")
	edit.set_bit_mixed(2, true)
	edit.set_bit_value(1, true)
	expect(edit.get_bit_value(1) and not edit.is_bit_mixed(1) and edit.is_bit_mixed(2), "REQ-11: one bit on, the other stays mixed")
	edit.set_bit_mixed(2, false)
	expect(not edit.is_bit_mixed(2) and not edit.get_bit_value(2), "REQ-11: without the mixed state, the bit is off")
	edit.set_bit_mixed(3, true)
	edit.value = 8
	expect(not edit.is_bit_mixed(3), "REQ-11: a new number ends the mixed state")
	edit.show_values([])
	expect_equal(edit.value, 0, "REQ-11: no units, all bits off")
	edit.free()


func _test_player() -> void:
	var edit := BitmaskEdit.new()
	edit.bit_count = 4
	edit.columns = 4
	add_child(edit)
	var heard: Array[String] = []
	edit.bit_toggled.connect(func(bit_number: int, toggled_on: bool) -> void:
		heard.append("bit %d %s, value %d" % [bit_number, "on" if toggled_on else "off", edit.value]))
	edit.value_changed.connect(func(value: int) -> void: heard.append("value %d" % value))

	edit.value = 1
	edit.high_value = 1
	edit.set_bit_value(2, true)
	edit.set_bit_mixed(3, true)
	edit.show_values([4])
	expect_equal(heard, [], "REQ-12: a change by a script is silent")

	edit.grab_focus()
	await get_tree().process_frame
	_send_key(KEY_ENTER)
	expect_equal(heard, ["bit 1 on, value 5", "value 5"], "REQ-12: the game hears the bit, then the number")
	heard.clear()
	_send_key(KEY_RIGHT)
	_send_key(KEY_RIGHT)
	_send_key(KEY_SPACE)
	expect_equal(heard, ["bit 3 off, value 1", "value 1"], "REQ-12: the third cell is bit 3")
	heard.clear()

	edit.show_values([5, 1, 11])
	_send_key(KEY_ENTER)
	expect_equal(heard, ["bit 3 on, value 5", "value 5"], "REQ-11: a mixed bit turns on")
	expect(edit.is_bit_mixed(2) and edit.is_bit_mixed(4), "REQ-11: the others stay mixed")
	heard.clear()

	edit.editable = false
	_send_key(KEY_ENTER)
	expect_equal(heard, [], "REQ-12: a read-only control sends nothing")
	edit.free()


func _test_hidden_bits() -> void:
	var edit := BitmaskEdit.new()
	edit.value = -1
	edit.high_value = -1
	edit.names_setting = "game/targets"
	edit.unnamed_bits_visible = false
	edit.bit_count = 4
	expect_equal([edit.value, edit.high_value], [-1, -1], "REQ-14: hidden bits keep their state")
	edit.set_bit_value(1, false)
	expect_equal([edit.value, edit.high_value], [-2, -1], "REQ-14: only the shown bit changed")
	edit.bit_count = 128
	expect(edit.get_bit_value(5) and edit.get_bit_value(128), "REQ-14: they are on when they are shown again")
	edit.free()


func _test_wrong_input() -> void:
	var edit := BitmaskEdit.new()
	edit.value = 5
	_expect_error(func() -> void: expect(not edit.get_bit_value(0), "REQ-15: bit 0 is off"), "REQ-15: read bit 0")
	_expect_error(func() -> void: edit.set_bit_value(33, true), "REQ-15: set bit 33 of 32")
	_expect_error(func() -> void: expect_equal(edit.get_bit_name(33), "", "REQ-15: bit 33 has no name"), "REQ-15: name of bit 33 of 32")
	_expect_error(func() -> void: edit.set_bit_mixed(0, true), "REQ-15: mix bit 0")
	_expect_error(func() -> void: expect(not edit.is_bit_mixed(33), "REQ-15: bit 33 is not mixed"), "REQ-15: is bit 33 of 32 mixed")
	_expect_error(func() -> void: edit.bit_count = 0, "REQ-15: 0 bits")
	_expect_error(func() -> void: edit.bit_count = 129, "REQ-15: 129 bits")
	_expect_error(func() -> void: edit.columns = 0, "REQ-15: 0 columns")
	expect_equal([edit.value, edit.high_value, edit.bit_count, edit.columns], [5, 0, 32, 8], "REQ-15: nothing changed")
	edit.free()


func _test_save() -> void:
	var edit := BitmaskEdit.new()
	edit.bit_count = 128
	edit.names_setting = "game/targets"
	edit.value = (1 << 63) + (1 << 53) + 1
	edit.high_value = (1 << 63) + (1 << 62) + 5
	edit.set_bit_mixed(2, true)
	var scene := PackedScene.new()
	scene.pack(edit)
	expect_equal(ResourceSaver.save(scene, SCENE_PATH), OK, "REQ-21: save the scene")
	var loaded: BitmaskEdit = (ResourceLoader.load(SCENE_PATH, "", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene).instantiate()
	expect_equal([loaded.value, loaded.high_value], [edit.value, edit.high_value], "REQ-21: all 128 bits are the same after loading")
	expect_equal([loaded.bit_count, loaded.names_setting], [128, "game/targets"], "REQ-21: the settings too")
	expect(not loaded.is_bit_mixed(2), "REQ-21: the mixed state is not saved")
	expect(not FileAccess.get_file_as_string(SCENE_PATH).contains("Walkers"), "REQ-21: the file has the path of the names, not the names")
	loaded.free()
	edit.free()
	DirAccess.remove_absolute(SCENE_PATH)


# REQ-23: every public name, the same in C#. REQ-24: the same checks on every export.
func _test_api() -> void:
	var edit := BitmaskEdit.new()
	expect_equal([edit.value, edit.high_value, edit.bit_count, edit.columns], [0, 0, 32, 8], "REQ-23: the numbers from the start")
	expect_equal([edit.names_setting, edit.bit_names.size()], ["", 0], "REQ-23: the names from the start")
	expect_equal([edit.names_visible, edit.unnamed_bits_visible, edit.editable], [false, true, true], "REQ-23: the switches from the start")
	add_child(edit)
	var numbers_width: float = edit.get_combined_minimum_size().x
	edit.names_setting = "game/targets"
	edit.names_visible = true
	edit.unnamed_bits_visible = false
	edit.columns = 2
	expect(edit.get_combined_minimum_size().x != numbers_width, "REQ-23: names have another width than numbers")
	var height: float = edit.get_combined_minimum_size().y
	edit.add_theme_constant_override("cell_height", 44)
	expect(edit.get_combined_minimum_size().y > height, "REQ-23: the theme constant cell_height makes the cells higher")
	edit.free()
