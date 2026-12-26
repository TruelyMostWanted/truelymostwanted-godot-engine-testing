extends SceneTree
## Measures the shared script of the guide (#960, REQ-14): check, missing and open for 100 and 1,000 entries.
## Run headless, after one import:
##   godot --headless --path unit-test-projects/skill-trees-quests-and-recipes -s res://measure/measure_needs.gd
## Every entry needs two earlier ones, picked with a fixed seed. Mean of 20 runs in milliseconds.
## Only the check of 1,000 entries has a limit: above it the script ends with exit code 1.

const RUNS := 20
const MAX_CHECK_MSEC := 10.0


func _initialize() -> void:
	seed(1)
	print("Engine: ", Engine.get_version_info().string, ", ", OS.get_processor_name())
	print("| Entries | Function | Expected (ms) | Measured (ms) |")
	print("|---|---|---|---|")
	_measure(100, "-")
	var check_msec := _measure(1000, "at most %d" % MAX_CHECK_MSEC)
	quit(0 if check_msec <= MAX_CHECK_MSEC else 1)


## Prints one row per function and returns the time of the check.
func _measure(count: int, expected: String) -> float:
	var needs := {}
	for i in count:
		var ids: PackedStringArray = []
		if i > 0:
			ids = [str(randi() % i), str(randi() % i)]
		needs[str(i)] = ids
	var check_msec := _get_mean_msec(Needs.find_mistake.bind(needs))
	print("| %d | find_mistake() | %s | %.2f |" % [count, expected, check_msec])
	print("| %d | get_missing() | - | %.2f |" % [count, _get_mean_msec(Needs.get_missing.bind(needs, str(count - 1)))])
	print("| %d | get_open() | - | %.2f |" % [count, _get_mean_msec(Needs.get_open.bind(needs, []))])
	return check_msec


func _get_mean_msec(function: Callable) -> float:
	var start := Time.get_ticks_usec()
	for run in RUNS:
		function.call()
	return (Time.get_ticks_usec() - start) / 1000.0 / RUNS
