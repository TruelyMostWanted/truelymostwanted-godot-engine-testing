extends FeatureTest
## Test of Broadcast Events (EventServer and the project setting of the event names). Same tests as scripts/cs/Test.cs, then Enemy of the GDExtension in native/.
## Some checks print an ERROR or a WARNING by design. The last check fails if there was one that no check expects.

const TEST_COUNT: int = 12
const NAMES_SETTING: String = "application/events/declared_names"


## Keeps the text of every error and warning.
class ErrorLog extends Logger:
	var _lines: Array[String] = []
	var _mutex: Mutex = Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		var kind: String = "WARNING: " if error_type == ERROR_TYPE_WARNING else "ERROR: "
		_mutex.lock()
		_lines.append(kind + (code if rationale.is_empty() else rationale))
		_mutex.unlock()

	## Removes the lines that match the pattern and returns them.
	func take(pattern: String) -> Array[String]:
		_mutex.lock()
		var taken: Array[String] = _lines.filter(func(line: String) -> bool: return line.match(pattern))
		_lines = _lines.filter(func(line: String) -> bool: return not line.match(pattern))
		_mutex.unlock()
		return taken


## Writes down what it hears, then runs the action of the test. Also used as a sender.
class Listener extends Node:
	var heard: Array[String]
	var action: Callable

	func hear(sender: Object, event: StringName, payload: Variant) -> void:
		var sender_name: String = "null" if sender == null else String(sender.name)
		var payload_text: String = "null" if payload == null else str(payload)
		heard.append("%s: %s %s %s" % [name, sender_name, event, payload_text])
		if action.is_valid():
			action.call()

	func hear_int(_sender: Object, _event: StringName, payload: int) -> void:
		heard.append("%s: int %d" % [name, payload])

	func hear_two(_sender: Object, _event: StringName) -> void:
		heard.append("%s: two" % name)

	func listen_with_lambda(event: StringName) -> void:
		EventServer.add_listener(event, func(sender: Object, sent: StringName, payload: Variant) -> void: hear(sender, sent, payload))


var _log: ErrorLog = ErrorLog.new()
var _heard: Array[String] = []
var _finished: int = 0


func _run_tests() -> void:
	OS.add_logger(_log)
	_test_emit()
	_test_filters()
	_test_order()
	_test_add_and_remove()
	_test_freed_objects()
	_test_changes_during_an_event()
	_test_endless_loop()
	_test_wrong_parameters()
	_test_invalid_input()
	await _test_thread()
	_test_enemy()
	_test_declared_names()
	expect_equal(_finished, TEST_COUNT, "every test ran to its end")
	expect_equal("\n".join(_log.take("*")), "", "no other error or warning")
	OS.remove_logger(_log)


func _add_node(node_name: String) -> Listener:
	var node: Listener = Listener.new()
	node.name = node_name
	node.heard = _heard
	add_child(node)
	return node


func _take_heard() -> String:
	var text: String = ", ".join(_heard)
	_heard.clear()
	return text


## Last line of every test: a script error before it leaves the count too low.
func _end_test() -> void:
	for node: Node in get_children():
		EventServer.remove_all_listeners(node)
		node.free()
	_heard.clear()
	_finished += 1


# REQ-1, REQ-2
func _test_emit() -> void:
	var enemy: Listener = _add_node("enemy")
	var a: Listener = _add_node("a")
	EventServer.emit(enemy, &"emit/nobody", 1)
	expect_equal("\n".join(_log.take("*")), "", "nobody listens: no error and no warning")
	EventServer.add_listener(&"emit/one", a.hear)
	EventServer.emit(enemy, &"emit/one", 10)
	expect_equal(_take_heard(), "a: enemy emit/one 10", "a listener gets sender, name and payload")
	EventServer.emit(enemy, &"emit/one")
	expect_equal(_take_heard(), "a: enemy emit/one null", "without a payload it gets null")
	EventServer.emit(null, &"emit/one", 10)
	expect_equal(_take_heard(), "a: null emit/one 10", "an event may have no sender")
	_end_test()


# REQ-3, REQ-4, REQ-5
func _test_filters() -> void:
	var enemy: Listener = _add_node("enemy")
	var boss: Listener = _add_node("boss")
	var by_name: Listener = _add_node("by_name")
	var by_sender: Listener = _add_node("by_sender")
	var by_both: Listener = _add_node("by_both")
	EventServer.add_listener(&"filter/hit", by_name.hear)
	EventServer.add_sender_listener(enemy, by_sender.hear)
	EventServer.add_listener(&"filter/hit", by_both.hear, enemy)
	EventServer.emit(enemy, &"filter/hit", 1)
	expect_equal(_take_heard(), "by_name: enemy filter/hit 1, by_sender: enemy filter/hit 1, by_both: enemy filter/hit 1", "name and sender fit: all three hear it")
	EventServer.emit(boss, &"filter/hit", 2)
	expect_equal(_take_heard(), "by_name: boss filter/hit 2", "another sender: only the listener by name hears it")
	EventServer.emit(enemy, &"filter/heal", 3)
	expect_equal(_take_heard(), "by_sender: enemy filter/heal 3", "another name: only the listener by sender hears it")
	EventServer.emit(boss, &"filter/heal", 4)
	expect_equal(_take_heard(), "", "another name and sender: nobody hears it")
	EventServer.add_listener(&"filter/twice", by_sender.hear)
	EventServer.emit(enemy, &"filter/twice", 5)
	expect_equal(_take_heard(), "by_sender: enemy filter/twice 5, by_sender: enemy filter/twice 5", "the same function by name and by sender is called twice")
	_end_test()


# REQ-6, REQ-7
func _test_order() -> void:
	var enemy: Listener = _add_node("enemy")
	var boss: Listener = _add_node("boss")
	var every: Listener = _add_node("signal")
	var first: Listener = _add_node("first")
	var second: Listener = _add_node("second")
	var third: Listener = _add_node("third")
	var fourth: Listener = _add_node("fourth")
	EventServer.event_emitted.connect(every.hear)
	EventServer.add_sender_listener(enemy, first.hear)
	EventServer.add_listener(&"order/hit", second.hear)
	EventServer.add_sender_listener(enemy, third.hear)
	EventServer.add_listener(&"order/hit", fourth.hear, enemy)
	EventServer.emit(enemy, &"order/hit", 1)
	expect_equal(_take_heard(), "first: enemy order/hit 1, second: enemy order/hit 1, third: enemy order/hit 1, fourth: enemy order/hit 1, signal: enemy order/hit 1", "listeners run in the order they were added, the signal comes last")
	EventServer.emit(boss, &"order/other", 2)
	expect_equal(_take_heard(), "signal: boss order/other 2", "the signal reports every event once")
	EventServer.event_emitted.disconnect(every.hear)
	_end_test()


# REQ-8, REQ-9
func _test_add_and_remove() -> void:
	var enemy: Listener = _add_node("enemy")
	var a: Listener = _add_node("a")
	var b: Listener = _add_node("b")
	expect_equal(EventServer.add_listener(&"add/hit", a.hear), OK, "add_listener returns OK")
	expect_equal(EventServer.add_sender_listener(enemy, b.hear), OK, "add_sender_listener returns OK")
	Engine.print_error_messages = false
	var again: Error = EventServer.add_listener(&"add/hit", a.hear)
	var sender_again: Error = EventServer.add_sender_listener(enemy, b.hear)
	Engine.print_error_messages = true
	expect_equal(again, ERR_ALREADY_EXISTS, "the same listener by name twice is an error")
	expect_equal(sender_again, ERR_ALREADY_EXISTS, "the same listener by sender twice is an error")
	EventServer.emit(enemy, &"add/hit", 1)
	expect_equal(_take_heard(), "a: enemy add/hit 1, b: enemy add/hit 1", "both are still called once")

	expect(EventServer.has_listener(&"add/hit", a.hear), "has_listener is true for an added listener")
	expect(not EventServer.has_listener(&"add/hit", a.hear, enemy), "has_listener is false for another sender")
	expect(EventServer.has_sender_listener(enemy, b.hear), "has_sender_listener is true for an added listener")
	expect(not EventServer.has_sender_listener(a, b.hear), "has_sender_listener is false for another sender")
	expect(EventServer.remove_listener(&"add/hit", a.hear), "remove_listener is true for an added listener")
	expect(not EventServer.remove_listener(&"add/hit", a.hear), "remove_listener is false the second time")
	expect(not EventServer.has_listener(&"add/hit", a.hear), "has_listener is false after the removal")
	expect(EventServer.remove_sender_listener(enemy, b.hear), "remove_sender_listener is true for an added listener")
	expect(not EventServer.remove_sender_listener(enemy, b.hear), "remove_sender_listener is false the second time")
	expect(not EventServer.has_sender_listener(enemy, b.hear), "has_sender_listener is false after the removal")
	EventServer.emit(enemy, &"add/hit", 2)
	expect_equal(_take_heard(), "", "removed listeners hear nothing")

	EventServer.add_listener(&"add/hit", a.hear)
	EventServer.add_listener(&"add/hit", a.hear, enemy)
	EventServer.add_sender_listener(enemy, a.hear)
	EventServer.add_sender_listener(a, b.hear)
	expect_equal(EventServer.remove_all_listeners(a), 3, "remove_all_listeners returns how many it removed")
	expect_equal(EventServer.remove_all_listeners(a), 0, "remove_all_listeners finds none the second time")
	EventServer.emit(a, &"add/hit", 3)
	expect_equal(_take_heard(), "b: a add/hit 3", "a listener that waits for the object as sender stays")

	EventServer.add_listener(&"add/sender", a.hear)
	EventServer.add_listener(&"add/sender", a.hear, enemy)
	expect(EventServer.has_listener(&"add/sender", a.hear, enemy), "has_listener is true for the sender it was added with")
	expect(EventServer.remove_listener(&"add/sender", a.hear, enemy), "remove_listener with a sender is true for an added listener")
	expect(not EventServer.remove_listener(&"add/sender", a.hear, enemy), "remove_listener with a sender is false the second time")
	expect(EventServer.has_listener(&"add/sender", a.hear), "the listener for every sender is still there")
	_end_test()


# REQ-10
func _test_freed_objects() -> void:
	var enemy: Listener = _add_node("enemy")
	var a: Listener = _add_node("a")
	var b: Listener = _add_node("b")
	var c: Listener = _add_node("c")
	var d: Listener = _add_node("d")
	EventServer.add_listener(&"freed/hit", a.hear)
	EventServer.add_listener(&"freed/hit", b.hear)
	EventServer.add_listener(&"freed/hit", c.hear)
	EventServer.add_listener(&"freed/hit", d.hear)
	a.free()
	EventServer.emit(enemy, &"freed/hit", 1)
	expect_equal(_take_heard(), "b: enemy freed/hit 1, c: enemy freed/hit 1, d: enemy freed/hit 1", "a freed listener is not called")
	b.action = func() -> void: c.free()
	EventServer.emit(enemy, &"freed/hit", 2)
	expect_equal(_take_heard(), "b: enemy freed/hit 2, d: enemy freed/hit 2", "a listener freed by the one before it is not called")
	b.action = func() -> void: enemy.free()
	EventServer.emit(enemy, &"freed/hit", 3)
	expect_equal(_take_heard(), "b: enemy freed/hit 3, d: null freed/hit 3", "after a listener freed the sender the next one gets null")
	# Only here: a C# lambda is a function of its object only if it uses nothing else.
	var owner_of_lambda: Listener = _add_node("lambda")
	owner_of_lambda.listen_with_lambda(&"freed/lambda")
	EventServer.emit(null, &"freed/lambda", 4)
	expect_equal(_take_heard(), "lambda: null freed/lambda 4", "a lambda with self hears the event")
	owner_of_lambda.free()
	EventServer.emit(null, &"freed/lambda", 5)
	expect_equal(_take_heard(), "", "a lambda with self ends with its object")
	_end_test()


# REQ-12
func _test_changes_during_an_event() -> void:
	var a: Listener = _add_node("a")
	var b: Listener = _add_node("b")
	var c: Listener = _add_node("c")
	EventServer.add_listener(&"during/outer", a.hear)
	EventServer.add_listener(&"during/outer", b.hear)
	EventServer.add_listener(&"during/inner", b.hear)
	a.action = func() -> void: EventServer.emit(null, &"during/inner", 2)
	EventServer.emit(null, &"during/outer", 1)
	expect_equal(_take_heard(), "a: null during/outer 1, b: null during/inner 2, b: null during/outer 1", "an event sent by a listener runs before the next listener")
	a.action = func() -> void: EventServer.add_listener(&"during/outer", c.hear)
	EventServer.emit(null, &"during/outer", 3)
	expect_equal(_take_heard(), "a: null during/outer 3, b: null during/outer 3", "an added listener does not hear the current event")
	a.action = func() -> void: EventServer.remove_listener(&"during/outer", b.hear)
	EventServer.emit(null, &"during/outer", 4)
	expect_equal(_take_heard(), "a: null during/outer 4, b: null during/outer 4, c: null during/outer 4", "the added one hears the next event, a removed one still hears the current event")
	EventServer.emit(null, &"during/outer", 5)
	expect_equal(_take_heard(), "a: null during/outer 5, c: null during/outer 5", "the removed one does not hear the next event")
	_end_test()


# REQ-13
func _test_endless_loop() -> void:
	var a: Listener = _add_node("a")
	EventServer.add_listener(&"loop/again", a.hear)
	a.action = func() -> void: EventServer.emit(null, &"loop/again")
	EventServer.emit(null, &"loop/again")
	expect_equal(EventServer.MAX_EMIT_DEPTH, 64, "MAX_EMIT_DEPTH is 64")
	expect_equal(_heard.size(), 64, "an endless loop stops after 64 events")
	expect_equal(_log.take("ERROR: *\"loop/again\"*").size(), 1, "an endless loop gives one error with the event name")
	_heard.clear()
	a.action = Callable()
	EventServer.emit(null, &"loop/again", 1)
	expect_equal(_take_heard(), "a: null loop/again 1", "the next event arrives as usual")
	_end_test()


# REQ-14
func _test_wrong_parameters() -> void:
	var a: Listener = _add_node("a")
	var b: Listener = _add_node("b")
	EventServer.add_listener(&"wrong/type", a.hear_int)
	EventServer.add_listener(&"wrong/type", b.hear)
	EventServer.emit(null, &"wrong/type", 5)
	expect_equal(_take_heard(), "a: int 5, b: null wrong/type 5", "a listener with a typed payload hears a value that fits")
	EventServer.emit(null, &"wrong/type", "text")
	expect_equal(_take_heard(), "b: null wrong/type text", "wrong type: the others still hear the event")
	# Only here: C# converts the value silently, see scripts/cs/Test.cs.
	expect_equal(_log.take("ERROR: *\"wrong/type\"*").size(), 1, "wrong type: one error with the event name")
	EventServer.add_listener(&"wrong/count", a.hear_two)
	EventServer.add_listener(&"wrong/count", b.hear)
	EventServer.emit(null, &"wrong/count", 6)
	expect_equal(_take_heard(), "b: null wrong/count 6", "wrong number of parameters: the others still hear the event")
	expect_equal(_log.take("ERROR: *\"wrong/count\"*").size(), 1, "wrong number of parameters: one error with the event name")
	_end_test()


# REQ-15
func _test_invalid_input() -> void:
	var enemy: Listener = _add_node("enemy")
	var a: Listener = _add_node("a")
	var every: Listener = _add_node("signal")
	EventServer.event_emitted.connect(every.hear)
	Engine.print_error_messages = false
	var empty_name: Error = EventServer.add_listener(&"", a.hear)
	var invalid_listener: Error = EventServer.add_listener(&"invalid/hit", Callable())
	var null_sender: Error = EventServer.add_sender_listener(null, a.hear)
	var invalid_sender_listener: Error = EventServer.add_sender_listener(enemy, Callable())
	var removed: int = EventServer.remove_all_listeners(null)
	EventServer.emit(enemy, &"", 1)
	Engine.print_error_messages = true
	expect_equal(empty_name, ERR_INVALID_PARAMETER, "add_listener refuses an empty name")
	expect_equal(invalid_listener, ERR_INVALID_PARAMETER, "add_listener refuses an invalid listener")
	expect_equal(null_sender, ERR_INVALID_PARAMETER, "add_sender_listener refuses null as sender")
	expect_equal(invalid_sender_listener, ERR_INVALID_PARAMETER, "add_sender_listener refuses an invalid listener")
	expect_equal(removed, 0, "remove_all_listeners returns 0 for null")
	expect_equal(_take_heard(), "", "an event with an empty name is not sent")
	EventServer.emit(enemy, &"invalid/hit", 2)
	expect_equal(_take_heard(), "signal: enemy invalid/hit 2", "nothing was added")
	EventServer.event_emitted.disconnect(every.hear)
	expect(not EventServer.has_listener(&"", a.hear), "has_listener is false for an empty name")
	expect(not EventServer.has_sender_listener(null, a.hear), "has_sender_listener is false for null as sender")
	expect(not EventServer.remove_listener(&"invalid/hit", Callable()), "remove_listener is false for an invalid listener")
	expect(not EventServer.remove_sender_listener(null, a.hear), "remove_sender_listener is false for null as sender")
	_end_test()


# REQ-16, REQ-22: the web export without threads skips this test.
func _test_thread() -> void:
	if not OS.has_feature("threads"):
		print("  SKIP  events from a thread: this platform has no threads")
		_end_test()
		return
	var enemy: Listener = _add_node("enemy")
	var a: Listener = _add_node("a")
	a.action = func() -> void: _heard.append("main thread %s" % (OS.get_thread_caller_id() == OS.get_main_thread_id()))
	EventServer.add_listener(&"thread/hit", a.hear)
	var thread: Thread = Thread.new()
	thread.start(func() -> void:
		EventServer.emit(enemy, &"thread/hit", 1)
		EventServer.emit(enemy, &"thread/hit", 2))
	thread.wait_to_finish()
	expect_equal(_take_heard(), "", "an event from a thread waits for the main thread")
	await get_tree().create_timer(0.0).timeout
	expect_equal(_take_heard(), "a: enemy thread/hit 1, main thread true, a: enemy thread/hit 2, main thread true", "then it arrives on the main thread, in the order sent")
	thread = Thread.new()
	thread.start(func() -> void: EventServer.emit(enemy, &"thread/hit", 3))
	thread.wait_to_finish()
	enemy.free()
	await get_tree().create_timer(0.0).timeout
	expect_equal(_take_heard(), "a: null thread/hit 3, main thread true", "a sender freed in between arrives as null")
	_end_test()


## REQ-1, REQ-3 in C++. The class is named as text only: with the extension loaded, a script class of the same name would be a parse error.
## Skipped only if the extension is not built: a built one that does not load fails.
func _test_enemy() -> void:
	# build.ps1 writes this file last, only after the library was built.
	if not FileAccess.file_exists("res://native/broadcast_events.gdextension"):
		print("  SKIP  Enemy (GDExtension not built, see native/README.md)")
		_end_test()
		return
	if not expect(ClassDB.class_exists(&"Enemy"), "C++: the built GDExtension is loaded and registers the class"):
		return
	var a: Listener = _add_node("a")
	var boss: Listener = _add_node("boss")
	var enemies: Array[Node] = []
	for enemy_name: String in ["goblin", "orc"]:
		var enemy: Node = ClassDB.instantiate(&"Enemy")
		enemy.name = enemy_name
		add_child(enemy)
		enemies.append(enemy)
	var goblin: Node = enemies[0]
	var orc: Node = enemies[1]
	EventServer.add_listener(&"enemy/defeated", a.hear)
	goblin.call(&"die")
	expect_equal(_take_heard(), "a: goblin enemy/defeated 10", "C++: a script hears the event of C++")
	goblin.call(&"listen")
	EventServer.emit(boss, &"enemy/defeated", 5)
	expect_equal(goblin.call(&"take_heard"), "boss enemy/defeated 5", "C++: C++ hears the event of a script")
	orc.call(&"die")
	expect_equal(goblin.call(&"take_heard"), "orc enemy/defeated 10", "C++: C++ hears the event of C++, whoever sends it")
	EventServer.emit(boss, &"enemy/healed", 5)
	expect_equal(goblin.call(&"take_heard"), "", "C++: another name is not heard")
	_heard.clear()
	goblin.free()
	EventServer.emit(boss, &"enemy/defeated", 6)
	expect_equal(_take_heard(), "a: boss enemy/defeated 6", "C++: after a listening enemy was freed the others still hear the event")
	_end_test()


# REQ-17. Every name warns once per run, so no other test uses these names.
func _test_declared_names() -> void:
	var a: Listener = _add_node("a")
	expect_equal(ProjectSettings.get_setting(NAMES_SETTING), PackedStringArray(), "the list of names is empty by default")
	EventServer.add_listener(&"enemy/defeatd", a.hear)
	EventServer.emit(null, &"enemy/defeatd", 1)
	expect_equal(_take_heard(), "a: null enemy/defeatd 1", "empty list: the event arrives")
	expect_equal("\n".join(_log.take("*")), "", "empty list: no name is checked")
	ProjectSettings.set_setting(NAMES_SETTING, PackedStringArray(["enemy/defeated", "quest/advanced"]))
	EventServer.emit(null, &"enemy/defeatd", 2)
	EventServer.emit(null, &"enemy/defeatd", 3)
	expect_equal(_take_heard(), "a: null enemy/defeatd 2, a: null enemy/defeatd 3", "a name outside the list still arrives")
	expect_equal(_log.take("WARNING: *\"enemy/defeatd\"*\"enemy/defeated\"*").size(), 1, "it gives one warning with the closest name")
	expect_equal(EventServer.add_listener(&"quest/advancd", a.hear), OK, "a listener for a name outside the list is added")
	expect_equal(_log.take("WARNING: *\"quest/advancd\"*\"quest/advanced\"*").size(), 1, "it gives one warning too")
	EventServer.add_listener(&"enemy/defeated", a.hear)
	EventServer.emit(null, &"enemy/defeated", 4)
	expect_equal(_take_heard(), "a: null enemy/defeated 4", "a name of the list arrives")
	expect_equal("\n".join(_log.take("*")), "", "a name of the list gives no warning")
	ProjectSettings.set_setting(NAMES_SETTING, PackedStringArray())
	_end_test()
