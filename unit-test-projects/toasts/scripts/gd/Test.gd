extends FeatureTest
## Checks of the toasts, one function per requirement of #1242 with the proof "project", then every public name.
## Same tests as scripts/cs/Test.cs. Each "ERROR" and "WARNING" in the console belongs to a line "expected": the last check counts them.

const HUD_PATH: String = "user://toasts_test_hud.tscn"
const SAVE_PATH: String = "user://toasts_test_achievements.cfg"
const REASONS: Array[String] = ["EXPIRED", "PLAYER", "SCRIPT", "DROPPED"]
const LIMIT_MSEC: int = 5000

var _view: ToastView
var _events: Array[String] = [] # Such as "shown saved", "repeated saved 2", "closed saved SCRIPT".
var _only_main_thread: bool = true
var _log := LogCounter.new()
var _expected_errors: int = 0


class LogCounter extends Logger:
	var errors: int = 0
	var view_warnings: int = 0
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		if error_type != ERROR_TYPE_WARNING:
			errors += 1
		elif (code + rationale).contains("ToastView"):
			view_warnings += 1
		_mutex.unlock()


## The own look of REQ-17: a plain label for information, the usual look for the rest.
class OwnView extends ToastView:
	func _create_toast_control(toast: ToastMessage) -> Control:
		if toast.kind != ToastMessage.KIND_INFO:
			return null
		var label := Label.new()
		label.text = "own: %s" % toast.text
		return label


func _run_tests() -> void:
	get_window().size = Vector2i(1152, 648) # Headless it has 64 x 64 pixels, room for one toast only (REQ-16).
	OS.add_logger(_log)
	ToastServer.toast_shown.connect(_on_toast_shown)
	ToastServer.toast_repeated.connect(_on_toast_repeated)
	ToastServer.toast_closed.connect(_on_toast_closed)
	_test_defaults()
	await _test_one_line()
	await _test_message()
	await _test_places()
	await _test_priority()
	await _test_repeat()
	await _test_limit()
	await _test_time()
	await _test_persistent()
	await _test_change()
	await _test_close_and_hold()
	await _test_scene_change()
	await _test_paused_game()
	await _test_look()
	await _test_achievements()
	await _test_thread()
	await _test_errors()
	await _test_missing_view()
	expect(_only_main_thread, "REQ-23: every signal came on the main thread")
	ToastServer.toast_shown.disconnect(_on_toast_shown)
	ToastServer.toast_repeated.disconnect(_on_toast_repeated)
	ToastServer.toast_closed.disconnect(_on_toast_closed)
	expect_equal(_log.errors, _expected_errors, "no other error in the console")
	OS.remove_logger(_log)


func _on_toast_shown(toast: ToastMessage) -> void:
	_only_main_thread = _only_main_thread and OS.get_thread_caller_id() == OS.get_main_thread_id()
	_events.append("shown %s" % toast.text)


func _on_toast_repeated(toast: ToastMessage, count: int) -> void:
	_events.append("repeated %s %d" % [toast.text, count])


func _on_toast_closed(toast: ToastMessage, reason: ToastServer.CloseReason) -> void:
	_events.append("closed %s %s" % [toast.text, REASONS[reason]])


# An empty queue with the start values and a view of its own.
func _start(places: int = 3, view: ToastView = ToastView.new()) -> void:
	_free_view()
	ToastServer.close_all_toasts()
	ToastServer.paused = false
	ToastServer.default_duration = TimeSpan.from_seconds(4)
	ToastServer.max_waiting_count = 20
	_view = view
	_view.max_visible_count = places
	add_child(_view)
	await _frames()
	_events.clear()


func _free_view() -> void:
	if _view:
		_view.free()
		_view = null


# The server works at the end of a frame, so after two frames its signals are here in both languages.
func _frames() -> void:
	await get_tree().process_frame
	await get_tree().process_frame


func _wait(seconds: float) -> void:
	await get_tree().create_timer(seconds, true, false, true).timeout


func _wait_for(event: String) -> bool:
	var end: int = Time.get_ticks_msec() + LIMIT_MSEC
	while not _events.has(event) and Time.get_ticks_msec() < end:
		await get_tree().process_frame
	return _events.has(event)


func _send(text: String, priority: ToastMessage.Priority = ToastMessage.PRIORITY_NORMAL, seconds: float = 0.0) -> ToastMessage:
	var toast := ToastMessage.new()
	toast.text = text
	toast.priority = priority
	toast.duration = TimeSpan.from_seconds(seconds)
	return ToastServer.push_toast(toast)


func _names(toasts: Array[ToastMessage]) -> String:
	var names := PackedStringArray()
	for toast: ToastMessage in toasts:
		names.append(toast.text)
	return ", ".join(names)


func _expect_queue(shown: String, waiting: String, message: String) -> void:
	expect_equal([_names(ToastServer.get_shown_toasts()), _names(ToastServer.get_waiting_toasts())], [shown, waiting], message)


func _visible_labels(node: Node) -> PackedStringArray:
	var texts := PackedStringArray()
	for child: Node in node.get_children(true):
		if child is Label and child.is_visible_in_tree():
			texts.append(child.text)
		texts.append_array(_visible_labels(child))
	return texts


func _visible_icon(node: Node) -> TextureRect:
	for child: Node in node.get_children(true):
		if child is TextureRect and child.is_visible_in_tree():
			return child
		var icon: TextureRect = _visible_icon(child)
		if icon:
			return icon
	return null


func _expect_error(action: Callable, message: String) -> void:
	print("  expected error: ", message)
	var before: int = _log.errors
	action.call()
	expect_equal(_log.errors, before + 1, "REQ-24: %s gives one error" % message)
	_expected_errors += 1


func _test_defaults() -> void:
	expect_equal(ToastServer.default_duration, TimeSpan.from_seconds(4), "default_duration is 4 s")
	expect_equal(ToastServer.max_waiting_count, 20, "max_waiting_count is 20")
	expect(not ToastServer.paused, "paused is off")
	expect_equal(ProjectSettings.get_setting("gui/toasts/default_duration"), TimeSpan.from_seconds(4), "project setting of the duration")
	expect_equal(ProjectSettings.get_setting("gui/toasts/max_waiting_count"), 20, "project setting of the limit")
	expect_equal([ToastServer.CLOSE_REASON_EXPIRED, ToastServer.CLOSE_REASON_PLAYER, ToastServer.CLOSE_REASON_SCRIPT, ToastServer.CLOSE_REASON_DROPPED, ToastServer.CLOSE_REASON_MAX], [0, 1, 2, 3, 4], "enum CloseReason")

	var toast := ToastMessage.new()
	expect_equal([toast.title, toast.text, toast.color], ["", "", Color(0, 0, 0, 0)], "an empty toast")
	expect_equal(toast.icon, null, "a toast has no icon of its own at first")
	expect_equal([toast.kind, toast.priority, toast.persistent, toast.duration], [ToastMessage.KIND_INFO, ToastMessage.PRIORITY_NORMAL, false, TimeSpan.from_seconds(0)], "start values of a toast")
	expect_equal([ToastMessage.KIND_INFO, ToastMessage.KIND_SUCCESS, ToastMessage.KIND_WARNING, ToastMessage.KIND_ERROR, ToastMessage.KIND_MAX], [0, 1, 2, 3, 4], "enum Kind")
	expect_equal([ToastMessage.PRIORITY_LOW, ToastMessage.PRIORITY_NORMAL, ToastMessage.PRIORITY_HIGH, ToastMessage.PRIORITY_MAX], [0, 1, 2, 3], "enum Priority")

	var view := ToastView.new()
	expect_equal([view.max_visible_count, view.closable], [3, true], "start values of a view")
	expect_equal([view.horizontal_alignment, view.vertical_alignment], [HORIZONTAL_ALIGNMENT_RIGHT, VERTICAL_ALIGNMENT_TOP], "a view starts at the top right")
	expect_equal([view.anchor_right, view.anchor_bottom], [1.0, 1.0], "a view fills its parent")
	expect_equal([view.process_mode, view.mouse_filter], [Node.PROCESS_MODE_ALWAYS, Control.MOUSE_FILTER_IGNORE], "a view works in a paused game and lets clicks through")
	view.closable = false
	view.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	view.vertical_alignment = VERTICAL_ALIGNMENT_BOTTOM
	expect_equal([view.closable, view.horizontal_alignment, view.vertical_alignment], [false, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_BOTTOM], "properties of a view")
	view.free()


func _test_one_line() -> void:
	await _start()
	var toast: ToastMessage = ToastServer.push_text("Rain tomorrow")
	expect_equal([toast.text, toast.kind], ["Rain tomorrow", ToastMessage.KIND_INFO], "REQ-1: push_text() returns the toast")
	expect_equal(ToastServer.get_repeat_count(toast), 1, "REQ-1: it was sent once")
	await _frames()
	_expect_queue("Rain tomorrow", "", "REQ-1: it has a place")
	expect(_visible_labels(_view).has("Rain tomorrow"), "REQ-1: the text is on the screen")
	expect_equal(_events, ["shown Rain tomorrow"] as Array[String], "REQ-19: toast_shown comes once")
	expect_equal(ToastServer.push_text("Game saved", ToastMessage.KIND_SUCCESS).kind, ToastMessage.KIND_SUCCESS, "REQ-1: push_text() with a kind")


func _test_message() -> void:
	await _start()
	var file: ToastMessage = load("res://resources/storage_full.tres")
	expect_equal([file.title, file.text, file.kind, file.duration], ["Storage almost full", "Only 8 of 100 places are free.", ToastMessage.KIND_WARNING, TimeSpan.from_seconds(6)], "REQ-2: a toast as a file")
	expect_equal(ToastServer.push_toast(file), file, "REQ-2: push_toast() returns the same object")
	await _frames()
	var labels: PackedStringArray = _visible_labels(_view)
	expect(labels.has(file.title) and labels.has(file.text), "REQ-2: title and text are on the screen")

	await _start()
	var toast := ToastMessage.new()
	toast.text = "Mia is online"
	toast.color = Color.ORCHID
	ToastServer.push_toast(toast)
	await _frames()
	expect_equal(_visible_icon(_view).self_modulate, Color.ORCHID, "REQ-2: the icon of the kind takes the color")
	toast.icon = PlaceholderTexture2D.new()
	await _frames()
	expect_equal(_visible_icon(_view).texture, toast.icon, "REQ-2: an own icon")
	expect_equal(_visible_icon(_view).self_modulate, Color.WHITE, "REQ-2: an own icon keeps its colors")

	await _start()
	_send("short", ToastMessage.PRIORITY_NORMAL, 0.2)
	_send("long")
	expect(await _wait_for("closed short EXPIRED"), "REQ-2: a lifetime of its own")
	_expect_queue("long", "", "REQ-2: the other one stays for the default time")


func _test_places() -> void:
	await _start(2)
	var first: ToastMessage = _send("a")
	_send("b")
	_send("c")
	_send("d")
	await _frames()
	_expect_queue("a, b", "c, d", "REQ-4: two places, the others wait in order")
	ToastServer.close_toast(first)
	await _frames()
	_expect_queue("b, c", "d", "REQ-4: the next one takes the free place")
	_view.max_visible_count = 1
	await _frames()
	_expect_queue("c", "b, d", "REQ-4: with fewer places the oldest goes back to the queue")


func _test_priority() -> void:
	await _start(1)
	_send("low", ToastMessage.PRIORITY_LOW)
	var normal: ToastMessage = _send("normal")
	_send("high", ToastMessage.PRIORITY_HIGH)
	await _frames()
	_expect_queue("high", "normal, low", "REQ-5: the more important one comes first")
	normal.priority = ToastMessage.PRIORITY_LOW
	_expect_queue("high", "low, normal", "REQ-5: a new priority changes the place in the queue")

	await _start(1)
	_send("harvest", ToastMessage.PRIORITY_LOW, 1.5)
	await _frames()
	await _wait(1.0)
	var lost: ToastMessage = _send("lost", ToastMessage.PRIORITY_HIGH)
	await _frames()
	_expect_queue("lost", "harvest", "REQ-5: the less important one makes room")
	ToastServer.close_toast(lost)
	await _frames()
	var from: int = Time.get_ticks_msec()
	_expect_queue("harvest", "", "REQ-5: it comes back")
	expect_equal(_events.count("shown harvest"), 2, "REQ-19: toast_shown comes again when it returns")
	expect(await _wait_for("closed harvest EXPIRED"), "REQ-5: it goes after its time")
	expect(Time.get_ticks_msec() - from < 1200, "REQ-5: it stays only for the rest of its 1.5 s")


func _test_repeat() -> void:
	await _start(1)
	var carrot: ToastMessage = ToastServer.push_text("carrot")
	expect_equal(ToastServer.push_text("carrot"), carrot, "REQ-6: an equal text returns the first toast")
	ToastServer.push_toast(carrot)
	expect_equal(ToastServer.get_repeat_count(carrot), 3, "REQ-6: the same object counts too")
	var melon: ToastMessage = ToastServer.push_text("melon")
	ToastServer.push_text("melon")
	await _frames()
	expect(_visible_labels(_view).has("x3"), "REQ-6: the counter is on the screen")
	_expect_queue("carrot", "melon", "REQ-6: each one is in the queue once")
	expect_equal(ToastServer.get_repeat_count(melon), 2, "REQ-6: it counts while it waits")
	expect_equal([_events.count("repeated carrot 3"), _events.count("repeated carrot 2")], [1, 0], "REQ-19: several in one frame give one toast_repeated")
	expect_equal(ToastServer.push_text("carrot", ToastMessage.KIND_SUCCESS) == carrot, false, "REQ-6: another kind is another toast")

	await _start()
	var again: ToastMessage = _send("again", ToastMessage.PRIORITY_NORMAL, 1.0)
	await _frames()
	await _wait(0.7)
	ToastServer.push_toast(again)
	await _wait(0.7)
	_expect_queue("again", "", "REQ-6: its time started again")


func _test_limit() -> void:
	await _start(1)
	ToastServer.max_waiting_count = 2
	_send("shown")
	_send("old low", ToastMessage.PRIORITY_LOW)
	_send("new low", ToastMessage.PRIORITY_LOW)
	_send("normal")
	await _frames()
	_expect_queue("shown", "normal, new low", "REQ-7: two may wait")
	expect(_events.has("closed old low DROPPED"), "REQ-7: the oldest of the least important ones is dropped")
	ToastServer.max_waiting_count = 1
	_expect_queue("shown", "normal", "REQ-7: a smaller limit drops at once")
	await _frames()
	expect(_events.has("closed new low DROPPED"), "REQ-19: toast_closed says why, also if it never was on the screen")


func _test_time() -> void:
	await _start()
	_send("hidden", ToastMessage.PRIORITY_NORMAL, 0.2)
	_view.hide()
	await _wait(0.5)
	expect(not _events.has("closed hidden EXPIRED"), "REQ-8: no time runs while the view is hidden")
	_view.show()
	expect(await _wait_for("closed hidden EXPIRED"), "REQ-8: it goes on when the view is back")

	await _start()
	_send("loading", ToastMessage.PRIORITY_NORMAL, 0.4)
	await _frames()
	OS.delay_msec(600)
	await _frames()
	_expect_queue("loading", "", "REQ-8: a long frame does not swallow a toast")


func _test_persistent() -> void:
	await _start()
	var toast := ToastMessage.new()
	toast.text = "lost"
	toast.duration = TimeSpan.from_seconds(0.2)
	toast.persistent = true
	ToastServer.push_toast(toast)
	await _wait(0.6)
	_expect_queue("lost", "", "REQ-9: it stays longer than its duration")
	expect(ToastServer.close_toast(toast), "REQ-9: close_toast() finds it")
	expect(not ToastServer.close_toast(toast), "REQ-9: the second time it is gone")
	await _frames()
	expect_equal(_events, ["shown lost", "closed lost SCRIPT"] as Array[String], "REQ-19: shown, then closed by the script")


func _test_change() -> void:
	await _start()
	var toast: ToastMessage = ToastServer.push_text("map 0 %")
	toast.persistent = true
	await _frames()
	toast.text = "map 50 %"
	await _frames()
	var labels: PackedStringArray = _visible_labels(_view)
	expect(labels.has("map 50 %") and not labels.has("map 0 %"), "REQ-10: the new text is on the screen")
	expect_equal(_events, ["shown map 0 %"] as Array[String], "REQ-10: it did not appear again")
	toast.text = "map ready"
	toast.duration = TimeSpan.from_seconds(0.2)
	toast.persistent = false
	expect(await _wait_for("closed map ready EXPIRED"), "REQ-10: without persistent it goes after its time")


func _test_close_and_hold() -> void:
	await _start(1)
	var first: ToastMessage = _send("first")
	_send("second")
	_send("third")
	await _frames()
	ToastServer.close_toast(first)
	await _frames()
	_expect_queue("second", "third", "REQ-11: a script closes one")
	ToastServer.close_all_toasts()
	_expect_queue("", "", "REQ-11: a script closes all")
	await _frames()
	expect(_events.has("closed second SCRIPT") and _events.has("closed third SCRIPT"), "REQ-19: each one says that a script closed it")

	await _start()
	_send("before", ToastMessage.PRIORITY_NORMAL, 0.4)
	await _frames()
	ToastServer.paused = true
	_send("during")
	await _wait(0.8)
	expect(not _visible_labels(_view).has("before"), "REQ-11: nothing is on the screen in a cutscene")
	_expect_queue("before", "during", "REQ-11: no time runs, sending works")
	ToastServer.paused = false
	await _frames()
	_expect_queue("before, during", "", "REQ-11: afterwards all are there")
	expect(_visible_labels(_view).has("before"), "REQ-11: and back on the screen")


func _test_scene_change() -> void:
	await _start()
	_free_view()
	var hud := CanvasLayer.new()
	var toasts := ToastView.new()
	toasts.name = "Toasts"
	hud.add_child(toasts)
	toasts.owner = hud
	var scene := PackedScene.new()
	scene.pack(hud)
	hud.free()
	expect_equal(ResourceSaver.save(scene, HUD_PATH), OK, "REQ-14: a scene with its own view")

	var tree: SceneTree = get_tree()
	tree.current_scene = null # Otherwise the change frees this test.
	tree.change_scene_to_file(HUD_PATH)
	await tree.scene_changed
	_send("saved")
	await _frames()
	var old_scene: int = tree.current_scene.get_instance_id()
	tree.change_scene_to_file(HUD_PATH)
	await tree.scene_changed
	await _frames()
	expect(tree.current_scene.get_instance_id() != old_scene, "REQ-14: the scene changed")
	_expect_queue("saved", "", "REQ-14: the toast is still there")
	expect(_visible_labels(tree.current_scene).has("saved"), "REQ-14: the view of the new scene shows it")
	expect(not _events.has("closed saved SCRIPT") and not _events.has("closed saved EXPIRED"), "REQ-14: it was never closed")
	tree.current_scene.free()
	tree.current_scene = self
	DirAccess.remove_absolute(HUD_PATH)


func _test_paused_game() -> void:
	await _start()
	get_tree().paused = true
	Engine.time_scale = 0.0
	_send("saved", ToastMessage.PRIORITY_NORMAL, 0.2)
	expect(await _wait_for("closed saved EXPIRED"), "REQ-15: it comes and goes in a paused game with a time scale of 0")
	expect(_events.has("shown saved"), "REQ-15: it was on the screen")
	get_tree().paused = false
	Engine.time_scale = 100.0
	_send("fast", ToastMessage.PRIORITY_NORMAL, 1.0)
	await _wait(0.4)
	Engine.time_scale = 1.0
	_expect_queue("fast", "", "REQ-15: a fast game does not shorten it")


func _test_look() -> void:
	await _start()
	_view.add_theme_color_override(&"success_color", Color.RED)
	ToastServer.push_text("saved", ToastMessage.KIND_SUCCESS)
	await _frames()
	expect_equal(_visible_icon(_view).self_modulate, Color.RED, "REQ-17: the look follows the theme")

	await _start()
	ToastServer.push_text("saved", ToastMessage.KIND_SUCCESS).color = Color.MAGENTA
	await _frames()
	expect_equal(_visible_icon(_view).self_modulate, Color.MAGENTA, "REQ-3: a color of its own")
	AccessibilitySettingsServer.set_color_scheme(AccessibilitySettingsServer.COLOR_SCHEME_HIGH_CONTRAST_DARK)
	await _frames()
	expect_equal(_visible_icon(_view).self_modulate, AccessibilitySettingsServer.get_active_color_scheme().ok_color, "REQ-22: high contrast wins over it")
	AccessibilitySettingsServer.set_color_scheme(AccessibilitySettingsServer.COLOR_SCHEME_DEFAULT)

	await _start(3, OwnView.new())
	ToastServer.push_text("carrot")
	ToastServer.push_text("saved", ToastMessage.KIND_SUCCESS)
	await _frames()
	var labels: PackedStringArray = _visible_labels(_view)
	expect(labels.has("own: carrot"), "REQ-17: a control of my own")
	expect(labels.has("saved"), "REQ-17: null takes the usual look")


func _test_achievements() -> void:
	await _start()
	AchievementsServer.save_path = SAVE_PATH
	var achievement := Achievement.new()
	achievement.id = &"green_thumb"
	achievement.display_name = "Green Thumb"
	achievement.description = "Harvest 100 plants"
	var achievements := Achievements.new()
	achievements.id = &"toasts"
	achievements.entries = [achievement]
	AchievementsServer.add_achievements(achievements)
	var popup := AchievementPopup.new()
	popup.duration = 6.0
	add_child(popup)
	expect(not popup.show_as_toast, "REQ-20: show_as_toast is off")
	popup.show_achievement(&"toasts/green_thumb")
	await _frames()
	expect_equal(popup.get_current_achievement(), &"toasts/green_thumb", "REQ-20: the popup works as before")
	_expect_queue("", "", "REQ-20: and sends no toast")
	popup.show_as_toast = true
	await _frames()
	expect(not popup.visible, "REQ-20: with show_as_toast the popup hides")
	_expect_queue("Harvest 100 plants", "", "REQ-20: its achievement moves to the queue")

	ToastServer.close_all_toasts()
	await _frames()
	AchievementsServer.unlock(&"toasts/green_thumb")
	await _frames()
	var shown: Array[ToastMessage] = ToastServer.get_shown_toasts()
	if expect_equal(shown.size(), 1, "REQ-20: an unlocked achievement is a toast"):
		var toast: ToastMessage = shown[0]
		expect_equal([toast.title, toast.text, toast.kind, toast.duration], ["Green Thumb", "Harvest 100 plants", ToastMessage.KIND_SUCCESS, TimeSpan.from_seconds(6)], "REQ-20: name, description, kind and time")
	expect_equal([popup.visible, popup.get_current_achievement(), popup.get_queued_count()], [false, &"", 0], "REQ-20: the popup has nothing to show")
	popup.free()
	AchievementsServer.unload_achievements(&"toasts")
	AchievementsServer.save_path = ""
	AchievementsServer.load() # The player file again, so quitting saves nothing of the test.
	DirAccess.remove_absolute(SAVE_PATH)


func _test_thread() -> void:
	await _start()
	if OS.has_feature("nothreads"):
		ToastServer.push_text.call_deferred("level ready")
	else:
		var thread := Thread.new()
		thread.start(func() -> void: ToastServer.push_text("level ready"))
		thread.wait_to_finish()
	await _frames()
	_expect_queue("level ready", "", "REQ-23: a loading thread sends a toast")


func _test_errors() -> void:
	await _start()
	_expect_error(func() -> void: expect_equal(ToastServer.push_text(""), null, "REQ-24: no toast without a text"), "an empty text")
	_expect_error(func() -> void: expect_equal(ToastServer.push_toast(ToastMessage.new()), null, "REQ-24: no toast without text and title"), "an empty toast")
	_expect_error(func() -> void: expect_equal(ToastServer.push_toast(null), null, "REQ-24: null is no toast"), "null")
	_expect_error(func() -> void: ToastServer.call(&"push_text", "text", 99), "an unknown kind")
	var toast := ToastMessage.new()
	_expect_error(func() -> void: toast.duration = TimeSpan.from_seconds(-1), "a negative duration")
	expect_equal(toast.duration, TimeSpan.from_seconds(0), "REQ-24: the duration did not change")
	_expect_error(func() -> void: ToastServer.default_duration = TimeSpan.from_seconds(0), "a default duration of 0")
	expect_equal(ToastServer.default_duration, TimeSpan.from_seconds(4), "REQ-24: the default duration did not change")
	_expect_error(func() -> void: ToastServer.max_waiting_count = -1, "a negative limit")
	expect_equal(ToastServer.max_waiting_count, 20, "REQ-24: the limit did not change")
	_expect_error(func() -> void: _view.max_visible_count = 0, "a view without a place")
	expect_equal(_view.max_visible_count, 3, "REQ-24: the number of places did not change")
	expect_equal([ToastServer.close_toast(null), ToastServer.get_repeat_count(null)], [false, 0], "null in the queue is no error")
	_expect_queue("", "", "REQ-24: nothing wrong is in the queue")
	ToastServer.push_text("fine")
	await _frames()
	_expect_queue("fine", "", "REQ-24: the game goes on")


func _test_missing_view() -> void:
	await _start()
	_free_view()
	print("  expected warning: no visible ToastView")
	_send("nobody sees me")
	await _wait(2.0)
	expect_equal(_log.view_warnings, 0, "REQ-24: no warning in the first seconds")
	var end: int = Time.get_ticks_msec() + LIMIT_MSEC
	while _log.view_warnings == 0 and Time.get_ticks_msec() < end:
		await get_tree().process_frame
	await _wait(0.5)
	expect_equal(_log.view_warnings, 1, "REQ-24: one warning that a ToastView is missing")
	_expect_queue("", "nobody sees me", "REQ-24: the toast waits")
	ToastServer.close_all_toasts()
	await _frames()
