extends Node
## REQ-20: measures 100,000 presses of a CallablePad with one call against the same presses of a CallableButton.
## The time of the button is the baseline. Expected: at most 1.2 times.
## Expected and measured values: the Measurements section of the wiki guide and issue #955.

const PRESSES: int = 100_000
const ROUNDS: int = 11

var _called: int = 0


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build())
	CallableServer.register_callable(&"measure/count", _count)
	var count := NamedCall.new()
	count.call_name = &"measure/count"
	var calls := NamedCalls.new()
	calls.calls = [count]

	var pad := CallablePad.new()
	pad.calls = calls
	add_child(pad)
	var button := CallableButton.new()
	button.calls = calls
	add_child(button)
	await get_tree().process_frame
	await _measure(pad, button)
	CallableServer.unregister_all(self)
	get_tree().quit()


func _count() -> void:
	_called += 1


## Both loops in every round, in turn first. The first round warms up and does not count.
func _measure(pad: CallablePad, button: CallableButton) -> void:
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
	print("calls: ", _called, " (expected ", (ROUNDS + 1) * PRESSES * 2, ")")
	print("baseline, ", PRESSES, " presses of CallableButton: median ", button_times[middle] / 1000.0, " ms, best ", button_times[0] / 1000.0, " ms")
	print(PRESSES, " presses of CallablePad: median ", pad_times[middle] / 1000.0, " ms, best ", pad_times[0] / 1000.0, " ms")
	print("ratio of the medians: ", snappedf(float(pad_times[middle]) / button_times[middle], 0.01), " (expected at most 1.2)")


func _press(button: BaseButton) -> int:
	var start: int = Time.get_ticks_usec()
	for _i: int in PRESSES:
		button.press()
	return Time.get_ticks_usec() - start
