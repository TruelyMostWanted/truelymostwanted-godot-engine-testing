extends Node
## REQ-22: measures 100,000 presses of an EventPad with one event against the same presses of a Button whose script sends it.
## The time of the button is the baseline. Expected: at most 1.2 times.
## Expected and measured values: the Measurements section of the wiki guide and issue #1239.

const PRESSES: int = 100_000
const ROUNDS: int = 11

var _heard: int = 0


class SendingButton extends Button:
	func _pressed() -> void:
		EventServer.emit(self, &"measure/count", 1)


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build())
	EventServer.add_listener(&"measure/count", _count)
	var count := NamedEvent.new()
	count.event_name = &"measure/count"
	count.payload = 1
	var events := NamedEvents.new()
	events.events = [count]

	var pad := EventPad.new()
	pad.events = events
	add_child(pad)
	var button := SendingButton.new()
	add_child(button)
	await get_tree().process_frame
	await _measure(pad, button)
	EventServer.remove_all_listeners(self)
	get_tree().quit()


func _count(_sender: Object, _event: StringName, payload: int) -> void:
	_heard += payload


## Both loops in every round, in turn first. The first round warms up and does not count.
func _measure(pad: EventPad, button: Button) -> void:
	var pad_times: Array[int] = []
	var button_times: Array[int] = []
	for i: int in ROUNDS + 1:
		var pad_usec: int = 0
		var button_usec: int = 0
		if i % 2 == 0:
			pad_usec = _press(pad)
			button_usec = _press(button)
		else:
			button_usec = _press(button)
			pad_usec = _press(pad)
		if i > 0:
			pad_times.append(pad_usec)
			button_times.append(button_usec)
		await get_tree().process_frame
	pad_times.sort()
	button_times.sort()
	@warning_ignore("integer_division")
	var middle: int = ROUNDS / 2
	print("events heard: ", _heard, " (expected ", (ROUNDS + 1) * PRESSES * 2, ")")
	print("baseline, ", PRESSES, " presses of a Button with a script: median ", button_times[middle] / 1000.0, " ms, best ", button_times[0] / 1000.0, " ms")
	print(PRESSES, " presses of EventPad: median ", pad_times[middle] / 1000.0, " ms, best ", pad_times[0] / 1000.0, " ms")
	print("ratio of the medians: ", snappedf(float(pad_times[middle]) / button_times[middle], 0.01), " (expected at most 1.2)")


func _press(button: BaseButton) -> int:
	var start: int = Time.get_ticks_usec()
	for _i: int in PRESSES:
		button.press()
	return Time.get_ticks_usec() - start
