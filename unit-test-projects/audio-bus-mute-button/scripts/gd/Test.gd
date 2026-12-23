extends FeatureTest
## Test of Audio Bus Mute Button: one check per requirement of the feature. Same tests as scripts/cs/Test.cs.

const BUS := "MuteMusic"


func _run_tests() -> void:
	AudioServer.add_bus()
	AudioServer.set_bus_name(AudioServer.bus_count - 1, BUS)
	AudioServer.set_bus_volume_db(_bus(), -6.0)
	_test_click()
	await _test_outside_change()
	_test_signal()
	await _test_store()
	_test_apply_and_cancel()
	# The test bus leaves no stored record behind; removed first, so the layout change warns about no missing bus.
	var record := AudioBusSettingsServer.find_record(BUS)
	if record >= 0:
		AudioBusSettingsServer.remove_record(record)
		AudioBusSettingsServer.save()
	AudioServer.remove_bus(_bus())


func _bus() -> int:
	return AudioServer.get_bus_index(BUS)


func _add_button(store: bool) -> AudioBusMuteButton:
	var button := AudioBusMuteButton.new()
	button.bus_name = BUS
	button.store = store
	add_child(button)
	return button


# REQ-1: a click mutes, the next one unmutes, the volume stays.
func _test_click() -> void:
	var button := AudioBusMuteButton.new()
	expect_equal(button.bus_name, &"Master", "default bus")
	expect(button.store, "store is on by default")
	button.free()
	button = _add_button(false)
	button.press()
	expect(AudioServer.is_bus_mute(_bus()), "a click mutes the bus")
	expect(button.button_pressed, "the button is pressed while the bus is muted")
	expect(not AudioServer.is_bus_mute(0), "Master is not muted")
	button.press()
	expect(not AudioServer.is_bus_mute(_bus()), "the next click unmutes it")
	expect(is_equal_approx(AudioServer.get_bus_volume_db(_bus()), -6.0), "the volume stays")
	button.free()


# REQ-3: the button follows a script, a slider, a second button and a new bus layout.
func _test_outside_change() -> void:
	var button := _add_button(false)
	var unmuted_layout := AudioServer.generate_bus_layout()
	AudioServer.set_bus_mute(_bus(), true)
	await get_tree().process_frame
	expect(button.button_pressed, "follows a script")
	AudioServer.set_bus_layout(unmuted_layout)
	await get_tree().process_frame
	expect(not button.button_pressed, "follows a new bus layout")

	var slider := AudioBusHSlider.new()
	slider.bus_name = BUS
	slider.store = false
	slider.mute_on_zero = true
	add_child(slider)
	slider.value = 0.0
	await get_tree().process_frame
	expect(button.button_pressed, "follows a slider at 0")
	slider.value = 50.0
	await get_tree().process_frame
	expect(not button.button_pressed, "follows the slider up again")
	slider.free()

	var second := _add_button(false)
	second.press()
	await get_tree().process_frame
	expect(button.button_pressed, "follows a second button")
	second.press()
	second.free()
	button.free()


# REQ-15: the API is the same in GDScript and C#.
func _test_signal() -> void:
	var button := _add_button(false)
	var states: Array[bool] = []
	button.toggled.connect(func(muted: bool) -> void: states.append(muted))
	button.press()
	button.button_pressed = false
	expect_equal(states, [true, false] as Array[bool], "toggled for a click and for a script")
	expect(not AudioServer.is_bus_mute(_bus()), "button_pressed works like a click")
	expect(button.has_theme_icon("muted"), "theme icon muted")
	expect(button.has_theme_icon("unmuted"), "theme icon unmuted")
	button.free()


# REQ-5: the choice is back after a restart, here save() and load(). Without store it is not saved.
func _test_store() -> void:
	var button := _add_button(false)
	button.press()
	expect(AudioBusSettingsServer.find_record(BUS) < 0, "without store the settings know nothing")
	button.press()

	button.store = true
	button.press()
	expect(AudioBusSettingsServer.is_bus_mute(BUS), "with store the settings have the choice")
	expect_equal(AudioBusSettingsServer.save(), OK, "save")
	button.press()
	expect(not AudioServer.is_bus_mute(_bus()), "unmuted after the save")
	expect_equal(AudioBusSettingsServer.load(), OK, "load")
	AudioBusSettingsServer.apply()
	await get_tree().process_frame
	expect(AudioServer.is_bus_mute(_bus()), "the saved choice is back")
	expect(button.button_pressed, "the button shows it")
	button.press()
	button.free()


# REQ-6: with Apply and Cancel the button shows the new choice at once, Cancel takes it back.
func _test_apply_and_cancel() -> void:
	var button := _add_button(true)
	AudioBusSettingsServer.apply_mode = SettingsServer.APPLY_MODE_MANUAL
	button.press()
	expect(button.button_pressed, "the new choice is shown at once")
	expect(not AudioServer.is_bus_mute(_bus()), "the sound waits for apply()")
	AudioBusSettingsServer.revert()
	button.free()
	button = _add_button(true)
	expect(not button.button_pressed, "revert() takes it back")
	button.press()
	AudioBusSettingsServer.apply()
	expect(AudioServer.is_bus_mute(_bus()), "apply() mutes the bus")
	AudioBusSettingsServer.apply_mode = SettingsServer.APPLY_MODE_IMMEDIATE
	button.press()
	button.free()
