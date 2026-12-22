extends Node
## Measurement of TimeSpan: a million times + and total_microseconds, next to the same with int. Prints the median of 5 runs.
## Expected and measured values: the Measurements section of the wiki guide Durations. No baseline yet: baseline first.

const COUNT: int = 1000000
const RUNS: int = 5


func _ready() -> void:
	# The loops with int are the baseline.
	_print_case("int: a + b", "TimeSpan: a + b", _add_int, _add_time_span)
	_print_case("int: read", "TimeSpan: total_microseconds", _read_int, _read_time_span)
	get_tree().quit()


func _print_case(baseline_name: String, name_of_case: String, baseline: Callable, measured: Callable) -> void:
	var baseline_usec: int = _median(baseline)
	var measured_usec: int = _median(measured)
	print("%s: %d us, %s: %d us, ratio: %.2f" % [baseline_name, baseline_usec, name_of_case, measured_usec, float(measured_usec) / float(baseline_usec)])


func _median(run: Callable) -> int:
	var times: Array[int] = []
	for _i: int in RUNS:
		times.append(run.call())
	times.sort()
	@warning_ignore("integer_division")
	return times[RUNS / 2]


func _add_int() -> int:
	var sum: int = 0
	var step: int = 2400
	var start: int = Time.get_ticks_usec()
	for _i: int in COUNT:
		sum = sum + step
	return Time.get_ticks_usec() - start


func _add_time_span() -> int:
	var sum: TimeSpan = TimeSpan()
	var step: TimeSpan = TimeSpan.from_microseconds(2400)
	var start: int = Time.get_ticks_usec()
	for _i: int in COUNT:
		sum = sum + step
	return Time.get_ticks_usec() - start


func _read_int() -> int:
	var span: int = 2400
	var _read: int = 0
	var start: int = Time.get_ticks_usec()
	for _i: int in COUNT:
		_read = span
	return Time.get_ticks_usec() - start


func _read_time_span() -> int:
	var span: TimeSpan = TimeSpan.from_microseconds(2400)
	var _read: int = 0
	var start: int = Time.get_ticks_usec()
	for _i: int in COUNT:
		_read = span.total_microseconds
	return Time.get_ticks_usec() - start
