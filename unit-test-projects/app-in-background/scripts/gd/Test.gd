extends FeatureTest
## Full API test of App In Background: the signals and the question of ApplicationServer and the window signals.
## Same tests as scripts/cs/Test.cs.
## Without a window no system reports anything: leaving and returning are played with get_tree().notification().
## The server outlives a test, so every test ends in focus, not in the background and disconnected.

## One entry per signal: its name and the answer of is_application_in_background() while it runs.
var _events: PackedStringArray = []
## The four application notifications that reached _notification().
var _notifications: PackedStringArray = []
var _window_signals: int = 0


func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_PAUSED or what == NOTIFICATION_APPLICATION_RESUMED or what == NOTIFICATION_APPLICATION_FOCUS_OUT or what == NOTIFICATION_APPLICATION_FOCUS_IN:
		_notifications.append(str(what))


func _run_tests() -> void:
	await _test_start()
	_test_leave_and_return()
	_test_focus()
	_test_click_away_then_leave()
	_test_old_notifications()
	_test_disconnected()
	await _test_window_signals()


func _test_start() -> void:
	_connect_recorders()
	await get_tree().process_frame
	await get_tree().process_frame
	expect(not ApplicationServer.is_application_in_background(), "a game starts in the foreground")
	expect_equal(_take_events(), "", "no signal at the start")
	_disconnect_recorders()


func _test_leave_and_return() -> void:
	_connect_recorders()
	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	expect_equal(_take_events(), "focus_exited false, background_entered true", "leaving: focus_exited, then background_entered")
	expect(ApplicationServer.is_application_in_background(), "in the background after leaving")
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	expect_equal(_take_events(), "background_exited false, focus_entered false", "returning: background_exited, then focus_entered")
	expect(not ApplicationServer.is_application_in_background(), "in the foreground after returning")
	_disconnect_recorders()


func _test_focus() -> void:
	_connect_recorders()
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	expect_equal(_take_events(), "focus_exited false", "losing the focus: only focus_exited")
	expect(not ApplicationServer.is_application_in_background(), "without focus is not in the background")
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_IN)
	expect_equal(_take_events(), "focus_entered false", "getting the focus: only focus_entered")
	_disconnect_recorders()


func _test_click_away_then_leave() -> void:
	_connect_recorders()
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_IN)
	expect_equal(_take_events(), "focus_exited false, background_entered true, background_exited false, focus_entered false", "click away, then leave: each signal once")
	_disconnect_recorders()


func _test_old_notifications() -> void:
	_notifications.clear()
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_OUT)
	expect_equal(_take_notifications(), str(NOTIFICATION_APPLICATION_FOCUS_OUT), "_notification() gets FOCUS_OUT once")
	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	expect_equal(_take_notifications(), str(NOTIFICATION_APPLICATION_PAUSED), "_notification() gets PAUSED once")
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	expect_equal(_take_notifications(), str(NOTIFICATION_APPLICATION_RESUMED), "_notification() gets RESUMED once")
	get_tree().notification(NOTIFICATION_APPLICATION_FOCUS_IN)
	expect_equal(_take_notifications(), str(NOTIFICATION_APPLICATION_FOCUS_IN), "_notification() gets FOCUS_IN once")


func _test_disconnected() -> void:
	_connect_recorders()
	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	expect_equal(_take_events(), "focus_exited false, background_entered true, background_exited false, focus_entered false", "connected: all four signals come")
	_disconnect_recorders()
	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	expect_equal(_take_events(), "", "disconnected: nothing comes")


## With a real window these signals must come, so the test only runs without one.
func _test_window_signals() -> void:
	if DisplayServer.get_name() != "headless":
		print("  SKIP  no window signal without a window: this run has a window")
		return
	var window: Window = get_window()
	window.minimized.connect(_on_window_signal)
	window.maximized.connect(_on_window_signal)
	window.restored.connect(_on_window_signal)
	_window_signals = 0

	get_tree().notification(NOTIFICATION_APPLICATION_PAUSED)
	get_tree().notification(NOTIFICATION_APPLICATION_RESUMED)
	var mode_before: Window.Mode = window.mode
	window.mode = Window.MODE_MAXIMIZED
	window.mode = mode_before
	await get_tree().process_frame
	await get_tree().process_frame
	expect_equal(_window_signals, 0, "no window signal without a window")

	window.minimized.disconnect(_on_window_signal)
	window.maximized.disconnect(_on_window_signal)
	window.restored.disconnect(_on_window_signal)


func _connect_recorders() -> void:
	_events.clear()
	ApplicationServer.background_entered.connect(_on_background_entered)
	ApplicationServer.background_exited.connect(_on_background_exited)
	ApplicationServer.focus_entered.connect(_on_focus_entered)
	ApplicationServer.focus_exited.connect(_on_focus_exited)


func _disconnect_recorders() -> void:
	ApplicationServer.background_entered.disconnect(_on_background_entered)
	ApplicationServer.background_exited.disconnect(_on_background_exited)
	ApplicationServer.focus_entered.disconnect(_on_focus_entered)
	ApplicationServer.focus_exited.disconnect(_on_focus_exited)
	_events.clear()


func _on_background_entered() -> void:
	_record("background_entered")


func _on_background_exited() -> void:
	_record("background_exited")


func _on_focus_entered() -> void:
	_record("focus_entered")


func _on_focus_exited() -> void:
	_record("focus_exited")


func _on_window_signal() -> void:
	_window_signals += 1


func _record(signal_name: String) -> void:
	_events.append("%s %s" % [signal_name, ApplicationServer.is_application_in_background()])


## The signals since the last call, in their order.
func _take_events() -> String:
	var text: String = ", ".join(_events)
	_events.clear()
	return text


## The notifications since the last call.
func _take_notifications() -> String:
	var text: String = ", ".join(_notifications)
	_notifications.clear()
	return text
