extends Node
## Minimal example of the command server: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Commands

const PLAYER_ID: int = 17

var commands: Commands = preload("res://commands/resources/example_commands.tres")


func _ready() -> void:
	CallableServer.register_callable(&"commands_example/reload", reload)
	CallableServer.register_callable(&"commands_example/emote", emote)
	CallableServer.register_callable(&"commands_example/item_add", add_item)
	CallableServer.register_callable(&"commands_example/item_slot_set", set_slot)
	TextInsertionServer.register_provider(&"self", get_player_id)
	CommandServer.add_commands(commands)

	var result: CommandResult = CommandServer.run("/reload")
	print("/reload: ", result.value)
	result = CommandServer.run("/emote dance")
	print("/emote dance: ", result.value)
	result = CommandServer.run("/dance")
	print("/dance: ", result.value)
	result = CommandServer.run("/item add torch 20 {self}")
	print("/item add: ", result.value)
	result = CommandServer.run("/item slot set 1 torch 20 {self}")
	print("/item slot set: ", result.value)
	result = CommandServer.run("/item add torch 500")
	print("failed: ", error_string(result.error), ", ", result.message)
	print("usage: ", CommandServer.resolve("/item add").get_usage())
	print("completion of '/item ': ", CommandServer.complete("/item "))
	print("help:\n", CommandServer.run("/help item").value)

	var line: CommandLine = CommandLine.new()
	line.executed.connect(func(command_result: CommandResult) -> void: print("line ran: ", command_result.value))
	line.text_submitted_plain.connect(func(text: String) -> void: print("chat: ", text))
	add_child(line)
	line.submit("/item add torch 20 {self}")
	line.submit("hello everyone")

	var console: CommandConsole = CommandConsole.new()
	console.open_action = &"ui_text_completion_query"
	console.touch_open_enabled = true
	add_child(console)
	console.open()
	console.submit("/help item")
	print("console open: ", console.is_open())
	console.close()

	var cheats_enable: Command = Command.new()
	cheats_enable.domain = "cheats"
	cheats_enable.subcommand = "enable"
	cheats_enable.kind = Command.KIND_API
	cheats_enable.call_name = &"commands_example/cheats_enable"
	var cheat_commands: Commands = Commands.new()
	cheat_commands.entries = [cheats_enable]
	CallableServer.register_callable(&"commands_example/cheats_enable", enable_cheats)
	CommandServer.add_commands(cheat_commands)

	var code: CheatCode = CheatCode.new()
	code.name = "TRIBLADE2002"
	code.fill_keys_from_name()
	var hold: CheatStep = CheatStep.new()
	var ctrl: InputEventKey = InputEventKey.new()
	ctrl.keycode = KEY_CTRL
	hold.key = ctrl
	code.hold = hold
	code.command_line = "/cheats enable"
	CommandServer.cheat_code_matched.connect(_on_cheat_code_matched)
	CommandServer.add_cheat_code(code)
	type_while_holding_ctrl(code.name)
	print("cheats enabled: ", CommandServer.enabled_kinds & Command.KIND_CHEAT != 0)
	CommandServer.remove_cheat_code(code)
	CommandServer.remove_commands(cheat_commands)

	CommandServer.remove_commands(commands)
	TextInsertionServer.unregister_provider(&"self")
	CallableServer.unregister_all(self)
	get_tree().quit()


func get_player_id() -> int:
	return PLAYER_ID


func reload(_args: Dictionary) -> String:
	return "renderer reloaded"


func emote(args: Dictionary) -> String:
	return "you %s" % ["dance", "laugh", "wave"][args.Emote]


func add_item(args: Dictionary) -> String:
	return "%d x %s into inventory %d" % [args.ItemAmount, args.ItemName, args.TargetInventory]


func set_slot(args: Dictionary) -> String:
	return "slot %d: %d x %s of inventory %d" % [args.Slot, args.ItemAmount, args.ItemName, args.TargetInventory]


func enable_cheats(_args: Dictionary) -> String:
	CommandServer.enabled_kinds = CommandServer.enabled_kinds | Command.KIND_CHEAT
	return "cheats enabled"


func _on_cheat_code_matched(code: CheatCode, result: CommandResult) -> void:
	print("cheat code ", code.name, ": ", result.value)


# Plays the player: hold Ctrl and type the text, one new event per press.
func type_while_holding_ctrl(text: String) -> void:
	get_viewport().gui_release_focus()
	Input.parse_input_event(_key(KEY_CTRL, true))
	for character: String in text:
		Input.parse_input_event(_key(OS.find_keycode_from_string(character), true))
		Input.flush_buffered_events()
		Input.parse_input_event(_key(OS.find_keycode_from_string(character), false))
		Input.flush_buffered_events()
	Input.parse_input_event(_key(KEY_CTRL, false))
	Input.flush_buffered_events()


func _key(keycode: Key, pressed: bool) -> InputEventKey:
	var event: InputEventKey = InputEventKey.new()
	event.keycode = keycode
	event.pressed = pressed
	event.ctrl_pressed = pressed or keycode != KEY_CTRL
	return event
