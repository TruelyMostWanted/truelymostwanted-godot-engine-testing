extends FeatureTest
## Full API test of the command server (Command, Commands, CommandServer, CommandResult, CheatCode, CheatStep). Same tests as scripts/cs/Test.cs.
## Prints no expected ERROR or WARNING: duplicate names and short value collisions are covered by the unit tests.

const RECORD: StringName = &"commands_test/record"
const HISTORY_PATH: String = "user://commands_test_history.txt"
const BENCH_COUNT: int = 2000

var _calls: Array[Dictionary] = []
var _outputs: Array = []
var _commands: Commands


func _run_tests() -> void:
	_test_defaults()
	_test_command_resource()
	_setup()
	_test_resolution()
	_test_examples()
	_test_quoting()
	_test_placeholders()
	_test_errors()
	_test_kinds()
	_test_help_and_completion()
	_test_history()
	_test_output_added()
	_test_index_follows_changes()
	_test_measure()
	_test_command_line()
	_test_command_console()
	_test_cheat_codes()
	_teardown()


func record(args: Dictionary) -> int:
	_calls.append(args)
	return args.size()


func _on_output_added(text: String, level: CommandServer.OutputLevel) -> void:
	_outputs.append([text, level])


func _column(column_name: StringName, type: Variant.Type, kind: DataLayoutColumn.ColumnKind = DataLayoutColumn.KIND_NONE, enum_names: PackedStringArray = PackedStringArray()) -> DataLayoutColumn:
	var column: DataLayoutColumn = DataLayoutColumn.new()
	column.name = column_name
	column.value_type = type
	column.kind = kind
	column.enum_names = enum_names
	return column


func _command(domain: String, command_name: String, subcommand: String, columns: Array[DataLayoutColumn] = [], kind: Command.CommandKind = Command.KIND_GAMEPLAY, flags: int = 0, defaults: Array = []) -> Command:
	var layout: DataLayout = DataLayout.new()
	layout.columns = columns
	var command: Command = Command.new()
	command.domain = domain
	command.name = command_name
	command.subcommand = subcommand
	command.kind = kind
	command.flags = flags
	command.call_name = RECORD
	command.parameters = layout
	command.default_values = defaults
	return command


func _last_call() -> Dictionary:
	return _calls.back() if not _calls.is_empty() else {}


func _test_defaults() -> void:
	var kinds: int = Command.KIND_CHAT | Command.KIND_GAMEPLAY | Command.KIND_DEBUG
	expect_equal(CommandServer.enabled_kinds, kinds, "enabled_kinds defaults to CHAT | GAMEPLAY | DEBUG in a debug build")
	expect_equal(CommandServer.history_size, 100, "history_size defaults to 100")
	expect_equal(CommandServer.history_path, "user://command_history.txt", "history_path default")
	expect_equal(ProjectSettings.get_setting("application/commands/console"), false, "the console setting defaults to false")
	expect(CommandServer.is_console_available(), "the console is available in a debug build")
	expect_equal(Command.KIND_CHAT, 1, "KIND_CHAT is 1")
	expect_equal(Command.KIND_CHEAT, 16, "KIND_CHEAT is 16")
	expect_equal(Command.FLAG_SHORT_VALUES, 2, "FLAG_SHORT_VALUES is 2")


func _test_command_resource() -> void:
	var amount: DataLayoutColumn = _column(&"ItemAmount", TYPE_INT)
	var name_column: DataLayoutColumn = _column(&"ItemName", TYPE_STRING)
	var command: Command = _command("item", "slot", "set", [name_column, amount], Command.KIND_GAMEPLAY, 0, [1])
	expect_equal(command.get_full_name(), "item slot set", "get_full_name joins domain, name and subcommand")
	expect_equal(command.get_usage(), "/item slot set <ItemName: String> [ItemAmount: int = 1]", "get_usage lists required and optional columns")
	expect_equal(command.kind, Command.KIND_GAMEPLAY, "kind")
	var group: Commands = Commands.new()
	group.entries = [command]
	expect_equal(group.entries.size(), 1, "Commands.entries holds the command")


func _setup() -> void:
	CallableServer.register_callable(RECORD, record)
	TextInsertionServer.set_value(&"self", 17)
	CommandServer.history_path = ""
	CommandServer.clear_history()
	CommandServer.output_added.connect(_on_output_added)
	var item_name: DataLayoutColumn = _column(&"ItemName", TYPE_STRING)
	var item_amount: DataLayoutColumn = _column(&"ItemAmount", TYPE_INT)
	var target: DataLayoutColumn = _column(&"TargetInventory", TYPE_INT)
	var slot: DataLayoutColumn = _column(&"Slot", TYPE_INT)
	var emote: DataLayoutColumn = _column(&"Emote", TYPE_INT, DataLayoutColumn.KIND_ENUM, PackedStringArray(["Dance", "Laugh", "Wave"]))
	var list: Array[Command] = []
	list.append(_command("reload", "", ""))
	list.append(_command("emote", "", "", [emote, _column(&"Target", TYPE_INT)], Command.KIND_CHAT, Command.FLAG_SHORT_VALUES, [null]))
	list.append(_command("item", "", "", [_column(&"Query", TYPE_STRING)], Command.KIND_GAMEPLAY, 0, ["all"]))
	list.append(_command("item", "add", "", [item_name, item_amount, target], Command.KIND_GAMEPLAY, 0, [1, null]))
	list.append(_command("item", "add all", "", [target], Command.KIND_GAMEPLAY, 0, [null]))
	list.append(_command("item", "slot", "set", [slot, item_name, item_amount, target], Command.KIND_GAMEPLAY, 0, [1, null]))
	list.append(_command("item", "slot", "clear", [slot]))
	list.append(_command("god", "", "", [], Command.KIND_CHEAT))
	list.append(_command("cheats", "", "enable", [], Command.KIND_API))
	list.append(_command("secret", "", "", [], Command.KIND_GAMEPLAY, Command.FLAG_HIDDEN))
	var broken: Command = _command("broken", "", "")
	broken.call_name = &"commands_test/not_registered"
	list.append(broken)
	_commands = Commands.new()
	_commands.entries = list
	CommandServer.add_commands(_commands)


func _teardown() -> void:
	CommandServer.remove_commands(_commands)
	CommandServer.output_added.disconnect(_on_output_added)
	CommandServer.enabled_kinds = Command.KIND_CHAT | Command.KIND_GAMEPLAY | Command.KIND_DEBUG
	CommandServer.history_path = "user://command_history.txt"
	TextInsertionServer.remove_value(&"self")
	CallableServer.unregister_all(self)


func _test_resolution() -> void:
	expect_equal(CommandServer.resolve("/reload").get_full_name(), "reload", "domain only")
	expect_equal(CommandServer.resolve("/item add torch").get_full_name(), "item add", "name")
	expect_equal(CommandServer.resolve("/item add all 3").get_full_name(), "item add all", "the longest name wins")
	expect_equal(CommandServer.resolve("/item slot set 1 torch").get_full_name(), "item slot set", "subcommand")
	expect_equal(CommandServer.resolve("/item sword").get_full_name(), "item", "default variant")
	expect_equal(CommandServer.resolve("/dance").get_full_name(), "emote", "short value")
	expect(CommandServer.resolve("/item slot") == null, "no default variant resolves to null")
	expect(CommandServer.resolve("/unknown") == null, "unknown domain resolves to null")


func _test_examples() -> void:
	_calls.clear()
	expect(CommandServer.run("/reload").ok, "/reload runs")
	var result: CommandResult = CommandServer.run("/item add torch 20 {self}")
	expect(result.ok, "/item add torch 20 {self} runs")
	expect_equal(result.value, 3, "the return value is the result value")
	expect_equal(_last_call(), {"ItemName": "torch", "ItemAmount": 20, "TargetInventory": 17}, "/item add passes typed values")
	expect(CommandServer.run("/item slot set 1 torch 20 {self}").ok, "/item slot set runs")
	expect_equal(_last_call(), {"Slot": 1, "ItemName": "torch", "ItemAmount": 20, "TargetInventory": 17}, "/item slot set passes typed values")
	expect(CommandServer.run("/item add torch").ok, "defaults fill missing words")
	expect_equal(_last_call(), {"ItemName": "torch", "ItemAmount": 1, "TargetInventory": 0}, "column default, else the empty value")
	expect(CommandServer.run("/emote dance").ok, "/emote dance runs")
	var long_form: Dictionary = _last_call()
	expect(CommandServer.run("/dance").ok, "/dance runs")
	expect_equal(_last_call(), long_form, "/dance equals /emote dance")
	expect_equal(long_form, {"Emote": 0, "Target": 0}, "enum names match case-insensitively and give the index")


func _test_quoting() -> void:
	expect(CommandServer.run("/item \"add\"").ok, "quoted name runs the default variant")
	expect_equal(_last_call(), {"Query": "add"}, "a quoted word is a value")
	expect(CommandServer.run("/item add \"torch with spaces\" 2").ok, "quoted value with spaces")
	expect_equal(_last_call().ItemName, "torch with spaces", "quotes keep spaces")


func _test_placeholders() -> void:
	expect(CommandServer.run("/item add torch 2 {self}").ok, "placeholder value")
	expect_equal(typeof(_last_call().TargetInventory), TYPE_INT, "{self} stays an int")
	expect(CommandServer.run("/item add torch 2 \"{self}0\"").ok, "text with a placeholder inside")
	expect_equal(_last_call().TargetInventory, 170, "mixed text converts to the column type")
	expect_equal(CommandServer.run("/item add torch 2 {nobody}").error, ERR_CANT_RESOLVE, "unknown placeholder")


func _test_errors() -> void:
	expect_equal(CommandServer.run("/unknown").error, ERR_DOES_NOT_EXIST, "unknown command")
	expect_equal(CommandServer.run("/item slot 1").error, ERR_DOES_NOT_EXIST, "missing subcommand")
	expect_equal(CommandServer.run("/item add \"torch").error, ERR_PARSE_ERROR, "missing closing quote")
	expect_equal(CommandServer.run("/item add").error, ERR_INVALID_PARAMETER, "missing required word")
	expect_equal(CommandServer.run("/item add torch 1 2 3").error, ERR_INVALID_PARAMETER, "too many words")
	var result: CommandResult = CommandServer.run("/item add torch many")
	expect_equal(result.error, ERR_INVALID_DATA, "conversion error")
	expect_equal(result.message, "ItemAmount expects int, got \"many\".", "the message names the column")
	expect_equal(CommandServer.run("/emote fly").error, ERR_INVALID_DATA, "an unknown enum name does not convert")
	expect_equal(CommandServer.run("/god").error, ERR_UNAUTHORIZED, "CHEAT is not enabled")
	expect_equal(CommandServer.run("/broken").error, ERR_UNCONFIGURED, "no callable under call_name")
	expect(not CommandServer.run("/god").ok, "ok is false on error")


func _test_kinds() -> void:
	expect(CommandServer.run("/cheats enable").ok, "API runs from code")
	expect_equal(CommandServer.run("/cheats enable", true).error, ERR_UNAUTHORIZED, "API typed needs its bit")
	CommandServer.enabled_kinds = CommandServer.enabled_kinds | Command.KIND_API | Command.KIND_CHEAT
	expect(CommandServer.run("/cheats enable", true).ok, "API typed with its bit")
	expect(CommandServer.run("/god").ok, "CHEAT with its bit")
	CommandServer.enabled_kinds = Command.KIND_DEBUG
	expect_equal(CommandServer.run("/reload").error, ERR_UNAUTHORIZED, "GAMEPLAY disabled")
	expect_equal(CommandServer.run("/dance").error, ERR_UNAUTHORIZED, "CHAT disabled")
	CommandServer.enabled_kinds = Command.KIND_CHAT | Command.KIND_GAMEPLAY | Command.KIND_DEBUG


func _test_help_and_completion() -> void:
	var help: String = CommandServer.run("/help").value
	expect(help.contains("/item add <ItemName: String> [ItemAmount: int = 1] [TargetInventory: int]"), "/help lists the usage")
	expect(not help.contains("/secret"), "/help skips hidden commands")
	expect(not help.contains("/god"), "/help skips disabled kinds")
	expect(String(CommandServer.run("/help item").value).begins_with("/item"), "/help item lists one domain")
	expect_equal(CommandServer.complete("/it"), PackedStringArray(["item"]), "completes the domain")
	expect_equal(CommandServer.complete("/item "), PackedStringArray(["add", "slot"]), "completes names")
	expect_equal(CommandServer.complete("/item slot "), PackedStringArray(["clear", "set"]), "completes subcommands")
	expect_equal(CommandServer.complete("/emote L"), PackedStringArray(["Laugh"]), "completes enum values")
	expect(CommandServer.complete("/da").has("dance"), "completes short values")
	expect(CommandServer.complete("/item add torch 2 {se").has("{self}"), "completes placeholders")


func _test_history() -> void:
	CommandServer.clear_history()
	CommandServer.run("/reload", true)
	CommandServer.run("/reload")
	CommandServer.run("/item", true)
	CommandServer.run("/item", true)
	expect_equal(CommandServer.history, PackedStringArray(["/reload", "/item"]), "typed lines only, no repeats")
	CommandServer.history_size = 1
	expect_equal(CommandServer.history, PackedStringArray(["/item"]), "history_size drops old lines")
	CommandServer.history_size = 100
	CommandServer.history_path = HISTORY_PATH
	CommandServer.clear_history()
	CommandServer.run("/reload", true)
	CommandServer.history_path = ""
	CommandServer.history_path = HISTORY_PATH
	expect_equal(CommandServer.history, PackedStringArray(["/reload"]), "the history is loaded from history_path")
	CommandServer.history_path = ""
	DirAccess.remove_absolute(HISTORY_PATH)


func _lines_of_last_run() -> Array:
	var start: int = _outputs.find_custom(func(entry: Array) -> bool: return entry[1] == CommandServer.OUTPUT_COMMAND)
	return _outputs.slice(start)


func _test_output_added() -> void:
	_outputs.clear()
	CommandServer.run("/item add torch 2")
	var lines: Array = _lines_of_last_run()
	expect_equal(lines.size(), 2, "the line and the result are reported")
	expect_equal(lines[0], ["/item add torch 2", CommandServer.OUTPUT_COMMAND], "the line comes first")
	expect_equal(lines[1], ["3", CommandServer.OUTPUT_INFO], "then the result")
	_outputs.clear()
	CommandServer.run("/unknown")
	lines = _lines_of_last_run()
	expect_equal(lines[1], ["Unknown command \"/unknown\".", CommandServer.OUTPUT_ERROR], "errors are reported")


func _test_index_follows_changes() -> void:
	var reload: Command = CommandServer.resolve("/reload")
	reload.domain = "refresh"
	expect(CommandServer.resolve("/reload") == null, "the old domain is gone after a change")
	expect(CommandServer.resolve("/refresh") == reload, "the new domain resolves")
	reload.domain = "reload"


func _test_measure() -> void:
	CommandServer.output_added.disconnect(_on_output_added)
	var start: int = Time.get_ticks_usec()
	for _i: int in BENCH_COUNT:
		CommandServer.run("/item add torch 20 {self}")
	var run_us: float = float(Time.get_ticks_usec() - start) / BENCH_COUNT
	print("run /item add torch 20 {self}: expected < 20 us, measured ", snappedf(run_us, 0.01), " us")
	expect(run_us < 20.0, "run() below 20 us")
	CommandServer.output_added.connect(_on_output_added)


var _plain: Array[String] = []
var _executed: Array[CommandResult] = []


func _press(line: Control, keycode: Key) -> void:
	var event: InputEventKey = InputEventKey.new()
	event.keycode = keycode
	event.pressed = true
	line.grab_focus()
	get_viewport().push_input(event)


func _test_command_line() -> void:
	var line: CommandLine = CommandLine.new()
	add_child(line)
	line.executed.connect(func(result: CommandResult) -> void: _executed.append(result))
	line.text_submitted_plain.connect(func(text: String) -> void: _plain.append(text))
	expect_equal(line.command_prefix, "/", "command_prefix defaults to /")

	line.submit("/item add torch 2")
	expect_equal(_executed.size(), 1, "a prefixed line runs and emits executed")
	expect(_executed[0].ok, "the result is ok")
	line.submit("hello there")
	expect_equal(_executed.size(), 1, "a chat line does not run")
	expect_equal(_plain, ["hello there"] as Array[String], "a chat line emits text_submitted_plain")
	expect(line.submit("") == null, "an empty line does nothing")
	expect_equal(line.text, "", "submit clears the field")

	CommandServer.clear_history()
	line.submit("/reload")
	line.submit("/item sword")
	line.text = "draft"
	_press(line, KEY_UP)
	expect_equal(line.text, "/item sword", "Up shows the newest history line")
	_press(line, KEY_UP)
	expect_equal(line.text, "/reload", "Up again shows the older line")
	_press(line, KEY_DOWN)
	_press(line, KEY_DOWN)
	expect_equal(line.text, "draft", "Down past the newest line restores the draft")

	line.text = "/it"
	_press(line, KEY_TAB)
	expect_equal(line.text, "/item ", "Tab completes a domain")
	line.text = "/emote L"
	_press(line, KEY_TAB)
	expect_equal(line.text, "/emote Laugh ", "Tab completes an enum value")
	line.text = "/item add torch 2 {se"
	_press(line, KEY_TAB)
	expect_equal(line.text, "/item add torch 2 {self} ", "Tab completes a placeholder")
	line.text = "hello it"
	_press(line, KEY_TAB)
	expect_equal(line.text, "hello it", "Tab leaves chat text alone")

	line.command_prefix = "!"
	line.submit("!reload")
	expect_equal(_executed.size(), 4, "a custom prefix runs commands")
	line.free()
	_plain.clear()
	_executed.clear()


func _test_command_console() -> void:
	var console: CommandConsole = CommandConsole.new()
	console.size = Vector2(400, 300)
	add_child(console)
	expect(not console.is_open(), "a console starts closed")
	console.open()
	expect(console.is_open(), "open() opens it")
	expect(console.visible, "an open console is visible")
	console.toggle()
	expect(not console.is_open(), "toggle() closes it")
	expect_equal(console.max_lines, 500, "max_lines default")
	expect(console.touch_open_enabled, "touch_open_enabled default")
	expect(console.submit("/item add torch 2").ok, "submit() runs a command line")
	console.free()


var _matched: Array = []


func _on_cheat_code_matched(code: CheatCode, result: CommandResult) -> void:
	_matched.append([code.name, result.error])


func _key_event(keycode: Key, pressed: bool, ctrl: bool) -> InputEventKey:
	var event: InputEventKey = InputEventKey.new()
	event.keycode = keycode
	event.pressed = pressed
	event.ctrl_pressed = ctrl
	return event


# Synthetic input: a new event per call, delivered to the window right away.
func _send(event: InputEvent) -> void:
	Input.parse_input_event(event)
	Input.flush_buffered_events()


func _type(text: String, ctrl: bool = false) -> void:
	for character: String in text:
		var keycode: Key = OS.find_keycode_from_string(character)
		_send(_key_event(keycode, true, ctrl))
		_send(_key_event(keycode, false, ctrl))


func _cheat_code(code_name: String, command_line: String) -> CheatCode:
	var code: CheatCode = CheatCode.new()
	code.name = code_name
	code.fill_keys_from_name()
	code.command_line = command_line
	return code


func _key_step(keycode: Key) -> CheatStep:
	var step: CheatStep = CheatStep.new()
	var key: InputEventKey = InputEventKey.new()
	key.keycode = keycode
	step.key = key
	return step


func _test_cheat_codes() -> void:
	get_viewport().gui_release_focus()
	CommandServer.cheat_code_matched.connect(_on_cheat_code_matched)

	var defaults: CheatCode = CheatCode.new()
	expect_equal(defaults.step_time, 1.0, "step_time defaults to 1 s")
	expect(not defaults.once, "once defaults to false")
	expect(defaults.hold == null, "hold defaults to null")
	expect_equal(defaults.steps.size(), 0, "steps default to empty")
	defaults.name = "Ab1"
	defaults.fill_keys_from_name()
	expect_equal(defaults.steps.size(), 3, "fill_keys_from_name makes one step per character")
	expect_equal(defaults.steps[0].key.keycode, KEY_A, "a lowercase letter becomes its key")
	expect_equal(defaults.steps[2].key.keycode, KEY_1, "a digit becomes its key")
	expect(defaults.steps[0].matches_event(_key_event(KEY_A, true, false)), "CheatStep.matches_event compares the key")
	expect(not defaults.steps[0].matches_event(_key_event(KEY_A, true, true)), "CheatStep.matches_event compares the modifiers")

	# The guide example: hold Ctrl and type the name; the API command runs even while CHEAT is off.
	var triblade: CheatCode = _cheat_code("TRIBLADE", "/cheats enable")
	triblade.hold = _key_step(KEY_CTRL)
	CommandServer.add_cheat_code(triblade)
	expect(CommandServer.get_cheat_codes().has(triblade), "get_cheat_codes lists an added code")
	_calls.clear()
	_type("TRIBLADE")
	expect_equal(_matched.size(), 0, "without the hold key nothing matches")
	_send(_key_event(KEY_CTRL, true, true))
	_type("TRIBLADE", true)
	_send(_key_event(KEY_CTRL, false, false))
	expect_equal(_matched, [["TRIBLADE", OK]], "holding Ctrl and typing the name matches")
	expect_equal(_calls.size(), 1, "the command line ran once")
	_matched.clear()
	_send(_key_event(KEY_CTRL, true, true))
	_type("TRI", true)
	_send(_key_event(KEY_CTRL, false, false))
	_send(_key_event(KEY_CTRL, true, true))
	_type("BLADE", true)
	_send(_key_event(KEY_CTRL, false, false))
	expect_equal(_matched.size(), 0, "releasing the hold key starts over")
	CommandServer.remove_cheat_code(triblade)
	expect(not CommandServer.get_cheat_codes().has(triblade), "remove_cheat_code removes it")

	# Kinds: a CHEAT command line needs its bit.
	var god: CheatCode = _cheat_code("IDDQD", "/god")
	CommandServer.add_cheat_code(god)
	_type("IDDQD")
	expect_equal(_matched, [["IDDQD", ERR_UNAUTHORIZED]], "a CHEAT command is refused while CHEAT is off")
	CommandServer.enabled_kinds = CommandServer.enabled_kinds | Command.KIND_CHEAT
	_matched.clear()
	_type("IDDQD")
	expect_equal(_matched, [["IDDQD", OK]], "a CHEAT command runs with its bit")
	_matched.clear()
	_type("IDXDQD")
	expect_equal(_matched.size(), 0, "a wrong key starts over")
	_type("IIDDQD")
	expect_equal(_matched.size(), 1, "a wrong key that is the first step starts again")
	_matched.clear()

	# step_time: a longer pause starts over.
	god.step_time = 0.05
	_type("IDD")
	# Real time: the game clock of a headless run is not the wall clock the matcher uses.
	OS.delay_msec(120)
	_type("QD")
	expect_equal(_matched.size(), 0, "a pause longer than step_time starts over")
	_matched.clear()
	god.step_time = 1.0

	# Focus: a focused LineEdit keeps its keys.
	var field: LineEdit = LineEdit.new()
	add_child(field)
	field.grab_focus()
	_type("IDDQD")
	expect_equal(_matched.size(), 0, "a focused LineEdit skips cheat codes")
	field.release_focus()
	_type("IDDQD")
	expect_equal(_matched.size(), 1, "without focus the code matches again")
	field.free()
	_matched.clear()

	# An open console skips cheat codes too.
	var console: CommandConsole = CommandConsole.new()
	add_child(console)
	console.open()
	get_viewport().gui_release_focus()
	_type("IDDQD")
	expect_equal(_matched.size(), 0, "an open CommandConsole skips cheat codes")
	console.free()
	CommandServer.remove_cheat_code(god)

	# once, and the kinds of one step as alternatives.
	var pad: CheatCode = CheatCode.new()
	pad.name = "pad"
	pad.once = true
	pad.command_line = "/reload"
	var up: CheatStep = _key_step(KEY_UP)
	var pad_up: InputEventJoypadButton = InputEventJoypadButton.new()
	pad_up.button_index = JOY_BUTTON_DPAD_UP
	up.joypad_button = pad_up
	var fire: CheatStep = CheatStep.new()
	var click: InputEventMouseButton = InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	fire.mouse_button = click
	pad.steps = [up, up, fire]
	CommandServer.add_cheat_code(pad)
	_send(_key_event(KEY_UP, true, false))
	_send(_key_event(KEY_UP, false, false))
	var button: InputEventJoypadButton = InputEventJoypadButton.new()
	button.button_index = JOY_BUTTON_DPAD_UP
	button.pressed = true
	_send(button)
	_send(_mouse_press())
	expect_equal(_matched, [["pad", OK]], "keyboard, gamepad and mouse mix in one run")
	_send(_key_event(KEY_UP, true, false))
	_send(_key_event(KEY_UP, true, false))
	_send(_mouse_press())
	expect_equal(_matched.size(), 1, "a once code matches only once")
	CommandServer.remove_cheat_code(pad)
	_matched.clear()

	_measure_cheat_input()
	CommandServer.cheat_code_matched.disconnect(_on_cheat_code_matched)
	CommandServer.enabled_kinds = Command.KIND_CHAT | Command.KIND_GAMEPLAY | Command.KIND_DEBUG


func _mouse_press() -> InputEventMouseButton:
	var mouse: InputEventMouseButton = InputEventMouseButton.new()
	mouse.button_index = MOUSE_BUTTON_LEFT
	mouse.pressed = true
	return mouse


# The cost of the matcher: the same events with 0 and 50 codes, the difference is the cheat code part.
func _measure_cheat_input() -> void:
	var codes: Array[CheatCode] = []
	var unused_us: Array[float] = []
	var advancing_us: Array[float] = []
	for count: int in [0, 50]:
		for i: int in count:
			var code: CheatCode = _cheat_code("ABCD", "")
			code.name = "bench%d" % i
			codes.append(code)
			CommandServer.add_cheat_code(code)
		unused_us.append(_time_key(KEY_F12))
		advancing_us.append(_time_key(KEY_A))
	for code: CheatCode in codes:
		CommandServer.remove_cheat_code(code)
	print("cheat input, event no code uses: 0 codes ", snappedf(unused_us[0], 0.01), " us, 50 codes ", snappedf(unused_us[1], 0.01), " us (expected < +0.1 us)")
	print("cheat input, event that advances 50 codes: ", snappedf(advancing_us[1], 0.01), " us, without codes ", snappedf(advancing_us[0], 0.01), " us (expected < +1 us)")
	expect(unused_us[1] - unused_us[0] < 1.0, "an unused event costs less than 1 us more with 50 codes")


func _time_key(keycode: Key) -> float:
	var events: Array[InputEventKey] = []
	for i: int in BENCH_COUNT:
		events.append(_key_event(keycode, true, false))
	var start: int = Time.get_ticks_usec()
	for event: InputEventKey in events:
		Input.parse_input_event(event)
		Input.flush_buffered_events()
	return float(Time.get_ticks_usec() - start) / BENCH_COUNT
