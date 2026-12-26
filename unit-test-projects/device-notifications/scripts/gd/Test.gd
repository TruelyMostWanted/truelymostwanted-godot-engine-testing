extends FeatureTest
## Checks of Device Notifications. Same tests as scripts/cs/Test.cs.
## Without a window nothing is supported. Run the scene with a window for the other checks: the game then plays a phone.

var _answers: Array[bool] = []


func _run_tests() -> void:
	DeviceNotificationServer.permission_answered.connect(_on_permission_answered)
	_test_names()
	if DisplayServer.get_name() == "headless":
		await _test_without_window()
		print("  SKIP  show, plan, ask and take back: this run has no window")
	else:
		_test_not_used()
		_test_without_permission()
		await _test_permission()
		_test_show_and_plan()
		_test_wrong_input()
		_test_take_back()
	DeviceNotificationServer.permission_answered.disconnect(_on_permission_answered)


# REQ-22
func _test_names() -> void:
	expect_equal(DeviceNotificationServer.PERMISSION_STATE_NOT_ASKED, 0, "PERMISSION_STATE_NOT_ASKED")
	expect_equal(DeviceNotificationServer.PERMISSION_STATE_GRANTED, 1, "PERMISSION_STATE_GRANTED")
	expect_equal(DeviceNotificationServer.PERMISSION_STATE_DENIED, 2, "PERMISSION_STATE_DENIED")
	expect_equal(DeviceNotificationServer.MAX_SCHEDULED_NOTIFICATIONS, 64, "MAX_SCHEDULED_NOTIFICATIONS")
	expect(DeviceNotificationServer.has_signal("notification_opened"), "signal notification_opened")
	expect_equal(DeviceNotificationServer.get_last_opened_id(), "", "nothing was tapped")


# REQ-18
func _test_without_window() -> void:
	expect(not DeviceNotificationServer.is_supported(), "no window: not supported")
	expect(not DeviceNotificationServer.is_scheduling_supported(), "no window: planning is not supported")
	expect_equal(DeviceNotificationServer.get_permission_state(), DeviceNotificationServer.PERMISSION_STATE_DENIED, "no window: denied")
	expect_equal(DeviceNotificationServer.show_notification("farm/market", "The market opens", ""), ERR_UNAVAILABLE, "no window: show")
	expect_equal(_plan("farm/carrots", 4), ERR_UNAVAILABLE, "no window: plan")
	expect(not DeviceNotificationServer.cancel_notification("farm/carrots"), "no window: take back")
	DeviceNotificationServer.cancel_all_notifications()
	expect(DeviceNotificationServer.get_scheduled_ids().is_empty(), "no window: nothing is planned")
	DeviceNotificationServer.request_permission()
	expect(_answers.is_empty(), "no window: no answer in the same call")
	await _wait()
	expect_equal(_answers, [false] as Array[bool], "no window: the answer is no")


# REQ-13, REQ-20
func _test_not_used() -> void:
	expect(DeviceNotificationServer.is_supported(), "messages can be shown")
	expect(DeviceNotificationServer.is_scheduling_supported(), "a run from the editor can plan")
	expect_equal(DeviceNotificationServer.get_permission_state(), DeviceNotificationServer.PERMISSION_STATE_NOT_ASKED, "nobody was asked")
	expect(DeviceNotificationServer.get_scheduled_ids().is_empty(), "nothing is planned")
	expect(_answers.is_empty(), "no answer without a question")


# REQ-10
func _test_without_permission() -> void:
	expect_equal(DeviceNotificationServer.show_notification("farm/market", "The market opens", ""), ERR_UNAUTHORIZED, "show before asking")
	expect_equal(_plan("farm/carrots", 4), ERR_UNAUTHORIZED, "plan before asking")
	expect(DeviceNotificationServer.get_scheduled_ids().is_empty(), "still nothing is planned")


func _test_permission() -> void:
	DeviceNotificationServer.request_permission()
	DeviceNotificationServer.request_permission()
	expect(_answers.is_empty(), "no answer in the same call")
	await _wait()
	expect_equal(_answers, [true] as Array[bool], "one answer for both calls")
	expect_equal(DeviceNotificationServer.get_permission_state(), DeviceNotificationServer.PERMISSION_STATE_GRANTED, "allowed")


# REQ-1, REQ-5, REQ-7
func _test_show_and_plan() -> void:
	expect_equal(DeviceNotificationServer.show_notification("farm/market", "The market opens", "Sell your carrots."), OK, "show now")
	expect(DeviceNotificationServer.get_scheduled_ids().is_empty(), "a message for now is not planned")
	expect_equal(_plan("farm/cow", 6), OK, "plan the cow")
	expect_equal(_plan("farm/carrots", 4), OK, "plan the carrots")
	expect_equal(DeviceNotificationServer.get_scheduled_ids(), PackedStringArray(["farm/carrots", "farm/cow"]), "the next one first")
	expect_equal(_plan("farm/carrots", 8), OK, "the same name again")
	expect_equal(DeviceNotificationServer.get_scheduled_ids(), PackedStringArray(["farm/cow", "farm/carrots"]), "it replaced the message")


# REQ-15
func _test_wrong_input() -> void:
	expect_equal(_plan("", 4), ERR_INVALID_PARAMETER, "plan: empty name")
	expect_equal(DeviceNotificationServer.schedule_notification("farm/cow", "", "", TimeSpan.from_hours(1)), ERR_INVALID_PARAMETER, "plan: empty title")
	expect_equal(_plan("farm/cow", 0), ERR_INVALID_PARAMETER, "plan: no time")
	expect_equal(_plan("farm/cow", -1), ERR_INVALID_PARAMETER, "plan: in the past")
	expect_equal(DeviceNotificationServer.show_notification("", "The market opens", ""), ERR_INVALID_PARAMETER, "show: empty name")
	expect_equal(DeviceNotificationServer.show_notification("farm/market", "", ""), ERR_INVALID_PARAMETER, "show: empty title")
	expect_equal(DeviceNotificationServer.get_scheduled_ids(), PackedStringArray(["farm/cow", "farm/carrots"]), "nothing has changed")


func _test_take_back() -> void:
	expect(DeviceNotificationServer.cancel_notification("farm/cow"), "take one back")
	expect(not DeviceNotificationServer.cancel_notification("farm/cow"), "it is gone")
	expect(not DeviceNotificationServer.cancel_notification(""), "an empty name takes nothing back")
	expect_equal(DeviceNotificationServer.get_scheduled_ids(), PackedStringArray(["farm/carrots"]), "the other one stays")
	DeviceNotificationServer.cancel_all_notifications()
	expect(DeviceNotificationServer.get_scheduled_ids().is_empty(), "take all back")


func _plan(id: String, hours: float) -> Error:
	return DeviceNotificationServer.schedule_notification(id, "Your carrots are ripe", "12 plants are waiting.", TimeSpan.from_hours(hours))


func _wait() -> void:
	await get_tree().process_frame
	await get_tree().process_frame


func _on_permission_answered(granted: bool) -> void:
	_answers.append(granted)
