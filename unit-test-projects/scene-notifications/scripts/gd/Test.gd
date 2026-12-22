class_name SceneNotificationsTest
extends FeatureTest
## Full API test of Scene Notifications (SceneNotificationServer). Same tests as scripts/cs/Test.cs, then Lamp of the GDExtension in native/.
## Every receiver writes "<name> <notification>" into one list, the signal "sent <notification> <count>": the text shows who was told and in which order.
## The error cases check that nothing is sent; the error texts are checked by the unit tests of the engine.

const TEST_COUNT: int = 15

static var _heard: Array[String] = []

var _finished: int = 0
var _inner_count: int = 0
var _village: Node


func _run_tests() -> void:
	SceneNotificationServer.notification_sent.connect(_on_notification_sent)
	# From here on every step is exactly one frame.
	await _next_frame()
	_test_names()
	_test_targets()
	_test_types()
	await _test_spread()
	await _test_order()
	await _test_nodes_that_leave()
	_test_receiver_changes_tree()
	_test_endless_answers()
	await _test_paused()
	await _test_thread()
	_test_wrong_names()
	_test_wrong_calls()
	_test_wrong_targets()
	_test_godot_calls()
	await _test_lamp()
	SceneNotificationServer.notification_sent.disconnect(_on_notification_sent)
	# A runtime error ends a function without a FAIL.
	expect_equal(_finished, TEST_COUNT, "all test functions ran to their end")


## REQ-1, REQ-2, REQ-4.
func _test_names() -> void:
	expect(not SceneNotificationServer.has_notification(&"weather/rain"), "names: a new name is not taken")
	var weather: int = SceneNotificationServer.register_notification(&"weather/rain")
	var village: int = SceneNotificationServer.register_notification(&"village/rain")
	expect(SceneNotificationServer.has_notification(&"weather/rain"), "names: a registered name is taken")
	expect_equal(SceneNotificationServer.FIRST_NOTIFICATION, 1000000000, "names: FIRST_NOTIFICATION")
	expect_equal(SceneNotificationServer.MAX_SEND_DEPTH, 64, "names: MAX_SEND_DEPTH")
	expect(weather >= SceneNotificationServer.FIRST_NOTIFICATION, "names: the first number is not one of Godot")
	expect(village >= SceneNotificationServer.FIRST_NOTIFICATION, "names: the second number is not one of Godot")
	expect(weather != village, "names: two addons get different numbers")
	var again: int = SceneNotificationServer.register_notification(&"weather/rain")
	expect(again == weather and again >= SceneNotificationServer.FIRST_NOTIFICATION, "names: the same name gives the same number")
	expect_equal(String(SceneNotificationServer.get_notification_name(weather)), "weather/rain", "names: number to first name")
	expect_equal(String(SceneNotificationServer.get_notification_name(village)), "village/rain", "names: number to second name")
	expect_equal(String(SceneNotificationServer.get_notification_name(2000000000)), "", "names: an unknown number has no name")
	expect_equal(String(SceneNotificationServer.get_notification_name(NOTIFICATION_READY)), "", "names: a number of Godot has no name")
	_finished += 1


## REQ-5, REQ-6, REQ-7, REQ-9, REQ-10, REQ-17.
func _test_targets() -> void:
	var night: int = SceneNotificationServer.register_notification(&"targets/night")
	_build_village(Receiver.new())
	_add_node(_village, "Tree", Node.new())
	_add_node(_village, "Silent", Silent.new())
	var market: Node = _add_node(_village, "Market", Receiver.new())
	var bird: Node = _add_node(_village, "Bird", Receiver.new())
	var lamp: Node = _add_node(market, "Lamp1", Receiver.new())
	var stone: Node = _add_node(market, "Stone", Node.new())
	# The bird joins first, but the lamp stands before it in the scene tree.
	bird.add_to_group(&"targets_shops")
	lamp.add_to_group(&"targets_shops")
	stone.add_to_group(&"targets_shops")

	expect_equal(SceneNotificationServer.send_to_all(night), 4, "all: only nodes with _notification count")
	expect_equal(_take_heard(), "Village night, Market night, Lamp1 night, Bird night, sent night 4", "all: each once, parents before children, then the signal")
	expect_equal(SceneNotificationServer.send_to_subtree(market, night), 2, "subtree: returns the number of nodes")
	expect_equal(_take_heard(), "Market night, Lamp1 night, sent night 2", "subtree: the node and everything below it")
	expect_equal(SceneNotificationServer.send_to_group(&"targets_shops", night), 2, "group: returns the number of nodes")
	expect_equal(_take_heard(), "Lamp1 night, Bird night, sent night 2", "group: in the order of the scene tree")
	expect_equal(SceneNotificationServer.send_to_group(&"targets_nobody", night), 0, "empty group: returns 0")
	expect_equal(_take_heard(), "sent night 0", "empty group: only the signal")
	_village.free()
	_finished += 1


## REQ-8. This test node is of the own class too, but it has no _notification and must not count.
func _test_types() -> void:
	var night: int = SceneNotificationServer.register_notification(&"types/night")
	_build_village(Node.new())
	_add_node(_village, "Cat", Animal.new())
	_add_node(_village, "Cow", Cow.new())
	_add_node(_village, "Bell", Receiver.new())
	_add_node(_village, "Sign", Receiver2D.new())

	expect_equal(SceneNotificationServer.send_to_type("Node", night), 4, "engine class Node: returns the number of nodes")
	expect_equal(_take_heard(), "Cat night, Cow night, Bell night, Sign night, sent night 4", "engine class Node: everything that extends it")
	expect_equal(SceneNotificationServer.send_to_type("CanvasItem", night), 1, "engine class CanvasItem: returns the number of nodes")
	expect_equal(_take_heard(), "Sign night, sent night 1", "engine class CanvasItem: nobody else")
	expect_equal(SceneNotificationServer.send_to_type("SceneNotificationsTest", night), 2, "own class: returns the number of nodes")
	expect_equal(_take_heard(), "Cat night, Cow night, sent night 2", "own class: everything that extends it")
	expect_equal(SceneNotificationServer.send_to_type("res://scripts/gd/Test.gd", night), 2, "path of a script: returns the number of nodes")
	expect_equal(_take_heard(), "Cat night, Cow night, sent night 2", "path of a script: everything that extends it")
	_village.free()
	_finished += 1


## REQ-11, REQ-17.
func _test_spread() -> void:
	var night: int = SceneNotificationServer.register_notification(&"spread/night")
	var steps: Array[String] = []
	var first_frame: int = Engine.get_process_frames()
	_build_village(Node.new())
	for node_name: String in ["A", "B", "C", "D", "E"]:
		var receiver: Receiver = _add_node(_village, node_name, Receiver.new())
		receiver.reaction = func(_notification_name: String) -> void: steps.append(str(Engine.get_process_frames() - first_frame))

	expect_equal(SceneNotificationServer.send_to_all(night, 2), 5, "spread: returns all chosen nodes")
	expect_equal(_take_heard(), "A night, B night", "spread: the first two at once")
	await _next_frame()
	expect_equal(_take_heard(), "C night, D night", "spread: two more in the next frame")
	await _next_frame()
	expect_equal(_take_heard(), "E night, sent night 5", "spread: the last one, then the signal")
	expect_equal(", ".join(steps), "0, 0, 1, 1, 2", "spread: one portion per frame")
	_village.free()
	_finished += 1


## REQ-12.
func _test_order() -> void:
	var night: int = SceneNotificationServer.register_notification(&"order/night")
	var day: int = SceneNotificationServer.register_notification(&"order/day")
	_build_village(Node.new())
	for node_name: String in ["A", "B", "C"]:
		_add_node(_village, node_name, Receiver.new())

	expect_equal(SceneNotificationServer.send_to_all(night, 1), 3, "order: night is spread")
	expect_equal(SceneNotificationServer.send_to_all(day), 3, "order: day comes at once")
	expect_equal(_take_heard(), "A night, A day, B night, B day, C night, sent night 3, C day, sent day 3", "order: every node hears night first, then day")
	await _next_frame()
	expect_equal(_take_heard(), "", "order: nothing is left for the next frame")
	_village.free()
	_finished += 1


## REQ-13.
func _test_nodes_that_leave() -> void:
	var night: int = SceneNotificationServer.register_notification(&"leave/night")
	_build_village(Node.new())
	for node_name: String in ["A", "B", "C", "D"]:
		_add_node(_village, node_name, Receiver.new())

	expect_equal(SceneNotificationServer.send_to_all(night, 1), 4, "leave: four nodes were chosen")
	_village.get_node(^"B").free()
	var moved: Node = _village.get_node(^"C")
	_village.remove_child(moved)
	_village.add_child(moved)
	_add_node(_village, "E", Receiver.new())
	for _step: int in 4:
		await _next_frame()
	expect_equal(_take_heard(), "A night, D night, sent night 2", "leave: freed, moved and new nodes are skipped")
	_village.free()
	_finished += 1


## REQ-14.
func _test_receiver_changes_tree() -> void:
	var night: int = SceneNotificationServer.register_notification(&"change/night")
	var bell: int = SceneNotificationServer.register_notification(&"change/bell")
	var root: Receiver = Receiver.new()
	_build_village(root)
	for node_name: String in ["Freed", "Removed", "Lamp"]:
		_add_node(root, node_name, Receiver.new())
	_inner_count = 0
	root.reaction = func(notification_name: String) -> void:
		if notification_name != "night":
			return
		root.get_node(^"Freed").free()
		var removed: Node = root.get_node(^"Removed")
		root.remove_child(removed)
		removed.queue_free()
		_add_node(root, "Later", Receiver.new())
		_inner_count = SceneNotificationServer.send_to_all(bell)

	expect_equal(SceneNotificationServer.send_to_all(night), 4, "change: night chose four nodes")
	expect_equal(_inner_count, 3, "change: bell inside of night chose three nodes")
	expect_equal(_take_heard(), "Village night, Village bell, Lamp night, sent night 2, Lamp bell, Later bell, sent bell 3", "change: nodes added, removed and freed, night before bell")
	_village.free()
	_finished += 1


## REQ-15.
func _test_endless_answers() -> void:
	var bell: int = SceneNotificationServer.register_notification(&"endless/bell")
	_build_village(Node.new())
	var first: Receiver = _add_node(_village, "First", Receiver.new())
	var second: Receiver = _add_node(_village, "Second", Receiver.new())
	first.reaction = func(_notification_name: String) -> void: SceneNotificationServer.send_to_subtree(second, bell)
	second.reaction = func(_notification_name: String) -> void: SceneNotificationServer.send_to_subtree(first, bell)

	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_subtree(first, bell)), 1, "endless: the first call returns its own node")
	expect_equal(_heard.count("First bell"), 32, "endless: the first node was told 32 times")
	expect_equal(_heard.count("Second bell"), 32, "endless: the second node was told 32 times")
	expect_equal(_heard.count("sent bell 1"), 64, "endless: stopped after 64 inside each other")
	_heard.clear()
	first.reaction = Callable()
	second.reaction = Callable()
	expect_equal(SceneNotificationServer.send_to_all(bell), 2, "endless: a normal one is sent afterwards")
	expect_equal(_take_heard(), "First bell, Second bell, sent bell 2", "endless: a normal one arrives afterwards")
	_village.free()
	_finished += 1


## REQ-16.
func _test_paused() -> void:
	var night: int = SceneNotificationServer.register_notification(&"paused/night")
	_build_village(Node.new())
	_add_node(_village, "A", Receiver.new())
	_add_node(_village, "B", Receiver.new())

	get_tree().paused = true
	expect_equal(SceneNotificationServer.send_to_all(night, 1), 2, "paused: returns all chosen nodes")
	expect_equal(_take_heard(), "A night", "paused: the first one at once")
	await _next_frame()
	expect_equal(_take_heard(), "B night, sent night 2", "paused: spreading goes on")
	get_tree().paused = false
	_village.free()
	_finished += 1


## REQ-18.
func _test_thread() -> void:
	if not OS.has_feature("threads"):
		print("  SKIP  thread (this build has no threads)")
		_finished += 1
		return
	var night: int = SceneNotificationServer.register_notification(&"thread/night")
	var on_main_thread: Array[bool] = []
	_build_village(Node.new())
	var lamp: Receiver = _add_node(_village, "Lamp", Receiver.new())
	var bird: Receiver = _add_node(_village, "Bird", Receiver.new())
	lamp.add_to_group(&"thread_shops")
	for receiver: Receiver in [lamp, bird]:
		receiver.reaction = func(_notification_name: String) -> void: on_main_thread.append(OS.get_thread_caller_id() == OS.get_main_thread_id())

	var told: Array[String] = []
	var thread: Thread = Thread.new()
	thread.start(func() -> void:
		told.append(str(SceneNotificationServer.send_to_all(night)))
		told.append(str(SceneNotificationServer.send_to_subtree(bird, night)))
		told.append(str(SceneNotificationServer.send_to_group(&"thread_shops", night)))
		told.append(str(SceneNotificationServer.send_to_type("Node", night))))
	thread.wait_to_finish()
	expect_equal(", ".join(told), "0, 0, 0, 0", "thread: every call returns 0")
	expect_equal(_take_heard(), "", "thread: nobody is told yet")
	await _next_frame()
	expect_equal(_take_heard(), "Lamp night, Bird night, sent night 2, Bird night, sent night 1, Lamp night, sent night 1, Lamp night, Bird night, sent night 2", "thread: all are told in the order of the calls")
	expect_equal(on_main_thread.count(true), 6, "thread: told on the main thread")
	expect_equal(on_main_thread.count(false), 0, "thread: never told on another thread")
	_village.free()
	_finished += 1


## REQ-19: an empty name.
func _test_wrong_names() -> void:
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.register_notification(&"")), -1, "wrong name: an empty name gives -1")
	expect(not SceneNotificationServer.has_notification(&""), "wrong name: an empty name is not taken")
	_finished += 1


## REQ-19: a wrong number of the notification or of the nodes per frame.
func _test_wrong_calls() -> void:
	var night: int = SceneNotificationServer.register_notification(&"wrong/night")
	_build_village(Receiver.new())
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_all(2000000000)), 0, "wrong call: a number that was never given out")
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_all(NOTIFICATION_READY)), 0, "wrong call: a number of Godot")
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_all(night, -1)), 0, "wrong call: -1 nodes per frame")
	expect_equal(_take_heard(), "", "wrong call: nobody is told, no signal")
	expect_equal(SceneNotificationServer.send_to_all(night), 1, "wrong call: the right call reaches the node")
	expect_equal(_take_heard(), "Village night, sent night 1", "wrong call: the right call arrives")
	_village.free()
	_finished += 1


## REQ-19: a target that does not exist.
func _test_wrong_targets() -> void:
	var night: int = SceneNotificationServer.register_notification(&"nowhere/night")
	_build_village(Receiver.new())
	var outside: Node = Receiver.new()
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_group(&"", night)), 0, "wrong target: an empty group")
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_type("", night)), 0, "wrong target: an empty class")
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_type("Anmial", night)), 0, "wrong target: an unknown class")
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_subtree(null, night)), 0, "wrong target: null")
	expect_equal(_quietly(func() -> int: return SceneNotificationServer.send_to_subtree(outside, night)), 0, "wrong target: a node outside the scene tree")
	expect_equal(_take_heard(), "", "wrong target: nobody is told, no signal")
	expect_equal(SceneNotificationServer.send_to_subtree(_village, night), 1, "wrong target: the right call reaches the node")
	expect_equal(_take_heard(), "Village night, sent night 1", "wrong target: the right call arrives")
	outside.free()
	_village.free()
	_finished += 1


## The class page: the number also works with Godot's own calls.
func _test_godot_calls() -> void:
	var night: int = SceneNotificationServer.register_notification(&"godot/night")
	_build_village(Receiver.new())
	var lamp: Node = _add_node(_village, "Lamp", Receiver.new())
	lamp.add_to_group(&"godot_shops")
	_village.propagate_notification(night)
	expect_equal(_take_heard(), "Village night, Lamp night", "Godot: propagate_notification() takes the number")
	get_tree().notify_group(&"godot_shops", night)
	expect_equal(_take_heard(), "Lamp night", "Godot: notify_group() takes the number")
	_village.free()
	_finished += 1


## REQ-22 in C++. The class is named as text only: with the extension loaded, a script class of the same name would be a parse error.
## Skipped only if the extension is not built: a built one that does not load fails.
func _test_lamp() -> void:
	# build.ps1 writes this file last, only after the library was built.
	if not FileAccess.file_exists("res://native/scene_notifications.gdextension"):
		print("  SKIP  Lamp (GDExtension not built, see native/README.md)")
		_finished += 1
		return
	if not expect(ClassDB.class_exists(&"Lamp"), "C++: the built GDExtension is loaded and registers the class"):
		return
	# The names of the C++ code.
	var night: int = SceneNotificationServer.register_notification(&"village/night")
	var day: int = SceneNotificationServer.register_notification(&"village/day")
	_build_village(Node.new())
	var lamp: PointLight2D = _add_node(_village, "Lamp1", ClassDB.instantiate(&"Lamp"))
	# It starts as true.
	lamp.enabled = false
	expect_equal(SceneNotificationServer.send_to_all(night), 1, "C++: the lamp counts without a script")
	expect(lamp.enabled, "C++: the lamp goes on at night")
	expect_equal(SceneNotificationServer.send_to_all(day), 1, "C++: the lamp counts by day")
	expect(not lamp.enabled, "C++: the lamp goes off by day")
	expect_equal(_take_heard(), "sent night 1, sent day 1", "C++: the signal comes for both")

	_add_node(_village, "Bird", Receiver.new())
	expect_equal(lamp.call(&"tell_night", _village), 2, "C++: tell_night() returns the number of nodes")
	expect(lamp.enabled, "C++: the lamp hears its own sending")
	expect_equal(_take_heard(), "Bird night, sent night 2", "C++: a script hears the sending of C++")
	_village.free()
	_finished += 1


func _on_notification_sent(notification_number: int, node_count: int) -> void:
	_heard.append("sent %s %d" % [_short_name(notification_number), node_count])


## Called by every receiver. The numbers of Godot come here too, also while the node is created and freed.
static func _hear(node: Node, what: int, reaction: Callable) -> void:
	if what < SceneNotificationServer.FIRST_NOTIFICATION:
		return
	var notification_name: String = _short_name(what)
	_heard.append("%s %s" % [node.name, notification_name])
	if reaction.is_valid():
		reaction.call(notification_name)


## "night" of "order/night": every test function has its own names.
static func _short_name(notification_number: int) -> String:
	return String(SceneNotificationServer.get_notification_name(notification_number)).get_file()


func _take_heard() -> String:
	var text: String = ", ".join(_heard)
	_heard.clear()
	return text


## Below this node, not below the root: that one is busy in _ready().
func _build_village(root: Node) -> void:
	_heard.clear()
	_village = _add_node(self, "Village", root)


func _add_node(parent: Node, node_name: String, node: Node) -> Node:
	node.name = node_name
	parent.add_child(node)
	return node


## The server tells the nodes of a frame before the timers run, so one call is exactly one portion.
func _next_frame() -> void:
	await get_tree().create_timer(0.0).timeout


## For a call that reports an error on purpose. FAIL lines are errors too, so they are on again right after it.
func _quietly(action: Callable) -> Variant:
	Engine.print_error_messages = false
	var result: Variant = action.call()
	Engine.print_error_messages = true
	return result


class Receiver extends Node:
	var reaction: Callable

	func _notification(what: int) -> void:
		SceneNotificationsTest._hear(self, what, reaction)


class Receiver2D extends Node2D:
	func _notification(what: int) -> void:
		SceneNotificationsTest._hear(self, what, Callable())


class Silent extends Node:
	pass


## Of the own class. It inherits _ready(), which would run all tests again.
class Animal extends SceneNotificationsTest:
	func _ready() -> void:
		pass

	func _notification(what: int) -> void:
		_hear(self, what, Callable())


class Cow extends Animal:
	pass
