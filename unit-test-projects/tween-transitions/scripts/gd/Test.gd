extends FeatureTest
## Checks of Tween Transitions (Tween.tween_transition_screen, TransitionScreenTweener). Same tests as scripts/cs/Test.cs.
## The error checks print engine errors on purpose. A scene change only replaces a child of the root that the test
## made, so the runner is never freed.

const GARDEN := "res://resources/garden.tscn"
const MISSING := "res://resources/missing.tscn"
const BROKEN := "user://broken_garden.tscn"


func _wait_until(condition: Callable, timeout_msec: int = 8000) -> bool:
	var start := Time.get_ticks_msec()
	while not condition.call():
		if Time.get_ticks_msec() - start > timeout_msec:
			return false
		await get_tree().process_frame
	return true


## A step after the transition runs at the earliest one frame after the screen is gone.
func _wait_frames(count: int = 3) -> void:
	for i in count:
		await get_tree().process_frame


func _find_screen() -> TransitionScreen:
	for child in get_tree().root.get_children():
		if child is TransitionScreen and not child.is_queued_for_deletion():
			return child
	return null


func _screen_gone() -> bool:
	return _find_screen() == null


func _is_fading_out() -> bool:
	var screen := _find_screen()
	return screen != null and screen.get_state() == TransitionScreen.STATE_FADING_OUT


## A child of the root that stands for the scene of the game.
func _enter_old_scene() -> Node:
	var old := Node.new()
	old.name = "House"
	get_tree().root.add_child(old)
	get_tree().current_scene = old
	return old


func _leave_old_scene() -> void:
	var current := get_tree().current_scene
	get_tree().current_scene = self
	if current != null and current != self:
		current.queue_free()
	await get_tree().process_frame


func _run_tests() -> void:
	await get_tree().process_frame
	await _test_step_order()
	await _test_scene_change()
	await _test_screen_never_stays()
	await _test_errors()
	await _test_second_transition()
	await _test_pause_menu()
	await _test_refused_from_pause_menu()
	await _test_reduced_motion()


func _test_step_order() -> void:
	var order: Array[String] = []
	var scene := get_tree().current_scene
	var tween := get_tree().create_tween()
	tween.tween_callback(func() -> void: order.append("before"))
	var step := tween.tween_transition_screen()
	step.set_covered_callback(func() -> void: order.append("covered"))
	tween.tween_callback(func() -> void:
		var screen := _find_screen()
		order.append("after" if screen == null or screen.get_fade() == 0.0 else "after while covered"))
	expect(await _wait_until(func() -> bool: return order.size() >= 3), "REQ-1: the tween runs a step before and after the transition")
	expect_equal(order, ["before", "covered", "after"] as Array[String], "REQ-1, REQ-2: order of the steps, the next one after the picture is back")
	expect_equal(step.get_error(), OK, "REQ-11: no error after a good run")
	expect(get_tree().current_scene == scene, "REQ-4: without a path the scene stays")
	expect(await _wait_until(_screen_gone), "the screen is gone")


func _test_scene_change() -> void:
	var old := _enter_old_scene()
	var old_id := old.get_instance_id()
	var record := {"old_in_dark": false, "after": false, "time": 0}
	var slow := TransitionScreen.new()
	slow.min_duration = 1.0
	var slow_screen := PackedScene.new()
	slow_screen.pack(slow)
	slow.free()
	var start := Time.get_ticks_msec()
	var tween := get_tree().create_tween()
	var step := tween.tween_transition_screen(GARDEN, slow_screen)
	step.set_covered_callback(func() -> void:
		record.old_in_dark = is_instance_id_valid(old_id) and get_tree().current_scene.get_instance_id() == old_id)
	tween.tween_callback(func() -> void:
		record.after = true
		record.time = Time.get_ticks_msec() - start)
	expect(await _wait_until(func() -> bool: return record.after), "REQ-2, REQ-22: the next step starts after the change")
	expect(record.time >= 1000, "REQ-2: the next step waits as long as the screen takes (%d ms)" % record.time)
	expect(record.old_in_dark, "REQ-3: the old scene is still there while the picture is dark")
	expect(not is_instance_id_valid(old_id), "REQ-3: the old scene is left")
	expect_equal(String(get_tree().current_scene.name), "Garden", "REQ-3: the next scene is the current one")
	expect_equal(step.get_error(), OK, "REQ-11: no error after a scene change")
	await _leave_old_scene()


func _test_screen_never_stays() -> void:
	var record := {"covered": 0, "after": 0}
	var covered := func() -> void: record.covered += 1
	var after := func() -> void: record.after += 1

	var killed := get_tree().create_tween()
	killed.tween_transition_screen().set_covered_callback(covered)
	killed.tween_callback(after)
	expect(await _wait_until(func() -> bool: return _find_screen() != null), "a screen starts")
	killed.kill()
	expect(await _wait_until(_screen_gone), "REQ-7: the picture comes back if the tween is killed")
	expect_equal(record.covered, 1, "REQ-7: the covered callback of a killed tween still runs")
	await _wait_frames()
	expect_equal(record.after, 0, "REQ-7: the later steps of a killed tween do not run")

	var paused := get_tree().create_tween()
	paused.tween_transition_screen().set_covered_callback(func() -> void: pass)
	paused.tween_callback(after)
	await _wait_until(func() -> bool: return _find_screen() != null)
	get_tree().paused = true
	expect(await _wait_until(_screen_gone), "REQ-7: the picture comes back if the game is paused")
	await _wait_frames()
	expect_equal(record.after, 0, "REQ-7: the tween waits while the game is paused")
	get_tree().paused = false
	expect(await _wait_until(func() -> bool: return record.after == 1), "REQ-7: the tween goes on after the pause")

	var door := Node.new()
	add_child(door)
	var bound := door.create_tween()
	bound.tween_transition_screen().set_covered_callback(func() -> void: pass)
	bound.tween_callback(after)
	await _wait_until(func() -> bool: return _find_screen() != null)
	door.queue_free()
	expect(await _wait_until(_screen_gone), "REQ-7: the picture comes back if the node of the tween is gone")
	await _wait_frames()
	expect_equal(record.after, 1, "REQ-7: the later steps of a freed node do not run")


## Runs one transition to `path` and returns the error that the next step sees, or -1 if it never ran.
func _error_of(path: String) -> int:
	var record := {"error": -1}
	var tween := get_tree().create_tween()
	var step := tween.tween_transition_screen(path)
	tween.tween_callback(func() -> void: record.error = step.get_error())
	await _wait_until(func() -> bool: return record.error != -1)
	await _wait_until(_screen_gone)
	return record.error


func _test_errors() -> void:
	var old := _enter_old_scene()
	var tween_error: int = await _error_of(MISSING)
	expect_equal(tween_error, ERR_CANT_OPEN, "REQ-9, REQ-11: a wrong path is reported to the next step")
	expect(get_tree().current_scene == old, "REQ-9: the scene stays with a wrong path")

	var file := FileAccess.open(BROKEN, FileAccess.WRITE)
	file.store_string("this is no scene")
	file.close()
	var load_error: int = await _error_of(BROKEN)
	expect(load_error > OK, "REQ-10, REQ-11: a scene that cannot be loaded is reported to the next step (error %d)" % load_error)
	expect(get_tree().current_scene == old, "REQ-10: the old scene stays")
	expect(_screen_gone(), "REQ-10: the picture comes back")
	DirAccess.remove_absolute(BROKEN)
	await _leave_old_scene()


func _test_second_transition() -> void:
	var record := {"first": -1, "second": -1}
	var first := get_tree().create_tween()
	var first_step := first.tween_transition_screen()
	first_step.set_covered_callback(func() -> void: pass)
	first.tween_callback(func() -> void: record.first = first_step.get_error())
	await _wait_until(func() -> bool: return _find_screen() != null)
	var second := get_tree().create_tween()
	var second_step := second.tween_transition_screen()
	second.tween_callback(func() -> void: record.second = second_step.get_error())
	expect(await _wait_until(func() -> bool: return record.first != -1 and record.second != -1), "both tweens go on")
	expect_equal(record.second, ERR_BUSY, "REQ-12: a second transition is refused")
	expect_equal(record.first, OK, "REQ-12: the first one is not disturbed")
	await _wait_until(_screen_gone)


func _test_pause_menu() -> void:
	var record := {"after": false}
	get_tree().paused = true
	var tween := get_tree().create_tween()
	tween.set_pause_mode(Tween.TWEEN_PAUSE_PROCESS)
	tween.tween_transition_screen().set_covered_callback(func() -> void: get_tree().paused = false)
	tween.tween_callback(func() -> void: record.after = true)
	expect(await _wait_until(func() -> bool: return record.after), "REQ-16: a transition starts from a pause menu")
	expect(not get_tree().paused, "REQ-16: the covered callback ends the pause")
	get_tree().paused = false
	await _wait_until(_screen_gone)


## Quit to the title while the picture of another transition comes back.
func _test_refused_from_pause_menu() -> void:
	var record := {"covered": false, "error": -1}
	var slow := TransitionScreen.new()
	slow.fade_out_duration = 1.0
	var slow_screen := PackedScene.new()
	slow_screen.pack(slow)
	slow.free()
	get_tree().create_tween().tween_transition_screen("", slow_screen).set_covered_callback(func() -> void: pass)
	expect(await _wait_until(_is_fading_out), "the picture of the first transition comes back")
	get_tree().paused = true
	var tween := get_tree().create_tween()
	tween.set_pause_mode(Tween.TWEEN_PAUSE_PROCESS)
	var step := tween.tween_transition_screen()
	step.set_covered_callback(func() -> void:
		record.covered = true
		get_tree().paused = false)
	tween.tween_callback(func() -> void:
		record.error = step.get_error()
		if step.get_error() != OK:
			get_tree().paused = false)
	expect(await _wait_until(func() -> bool: return record.error != -1), "REQ-12, REQ-16: the tween goes on after a refused step, also in the pause")
	expect_equal(record.error, ERR_BUSY, "REQ-12, REQ-16: the refused step reports why")
	expect(not record.covered, "REQ-12: the covered callback of a refused step does not run")
	expect(not get_tree().paused, "REQ-16: get_error() lets the game end the pause")
	get_tree().paused = false
	await _wait_until(_screen_gone)


func _test_reduced_motion() -> void:
	var own := TransitionScreen.new()
	own.name = "Wipe"
	var wipe := PackedScene.new()
	wipe.pack(own)
	own.free()
	var before := AccessibilitySettingsServer.is_reducing_motion()
	for reduced: bool in [false, true]:
		AccessibilitySettingsServer.set_reduce_motion(reduced)
		var screen: PackedScene = null if AccessibilitySettingsServer.is_reducing_motion() else wipe
		get_tree().create_tween().tween_transition_screen("", screen).set_covered_callback(func() -> void: pass)
		await _wait_until(func() -> bool: return _find_screen() != null)
		var is_wipe := _find_screen() != null and String(_find_screen().name) == "Wipe"
		expect_equal(is_wipe, not reduced, "REQ-17: the own screen, or the fade with reduced motion %s" % reduced)
		await _wait_until(_screen_gone)
	AccessibilitySettingsServer.set_reduce_motion(before)
