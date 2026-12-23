extends Node
## What 1000 empty tests in one script cost (engine issue #1130, REQ-22). There is no expected number yet: this is the baseline.
## Run it alone: godot --headless --path . res://scenes/measure_gd.tscn
## Every time is the median of three runs after one that is not counted. The run with one test loads the same script.

const RUNS: int = 3

var _failed: bool = false


func _ready() -> void:
	var one: float = _median("thousand_tests.gd::_empty_0001", 1)
	var all: float = _median("thousand_tests.gd", 1000)
	print("| Check | Expected | Measured |")
	print("|---|---|---|")
	print("| Whole run with 1 empty test | baseline first | %.3f s |" % one)
	print("| Whole run with 1000 empty tests | baseline first | %.3f s |" % all)
	print("| Time added by 999 empty tests | baseline first | %.3f s |" % (all - one))
	get_tree().quit(1 if _failed else 0)


## Seconds.
func _median(filter: String, count: int) -> float:
	_run(filter, count)
	var times: Array[float] = []
	for _i: int in RUNS:
		times.append(_run(filter, count))
	times.sort()
	@warning_ignore("integer_division")
	return times[RUNS / 2]


func _run(filter: String, count: int) -> float:
	var arguments: PackedStringArray = ["--headless", "--path", ProjectSettings.globalize_path("res://"), "--run-tests", "--test-filter", filter]
	var output: Array = []
	var start: int = Time.get_ticks_usec()
	var code: int = OS.execute(OS.get_executable_path(), arguments, output, true)
	var time: float = (Time.get_ticks_usec() - start) / 1000000.0
	var text: String = "".join(output)
	if code != 0 or not text.contains("\n%d passed in " % count):
		_failed = true
		printerr("The run did not pass %d tests, exit code %d:\n%s" % [count, code, text.right(2000)])
	return time
