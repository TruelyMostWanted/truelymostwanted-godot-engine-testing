extends FeatureTest
## Checks of Stopwatch, one or more lines per requirement of #1026, and its cost next to subtracting ticks by hand (REQ-21).
## Same tests as scripts/cs/Test.cs. Each "SCRIPT ERROR" in the console belongs to a line "expected error": the last check counts them.
## Not here: REQ-2 and 15 (unit tests of the engine), REQ-12, 19 and 20 (playtest), REQ-17 (C# only), REQ-22 (example).

const ROUNDS: int = 100000
const RUNS: int = 5
const MAX_FACTOR: float = 3.0

var _errors := ErrorCounter.new()
var _expected_errors: int = 0


class ErrorCounter extends Logger:
	var count: int = 0
	var last: String = ""
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, _rationale: String, _editor_notify: bool, error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		if error_type != ERROR_TYPE_WARNING:
			_mutex.lock()
			count += 1
			last = code
			_mutex.unlock()


func _run_tests() -> void:
	OS.add_logger(_errors)
	_test_measure()
	_test_intervals()
	_test_reset_and_restart()
	_test_result()
	_test_print()
	await _test_pause_and_slow_motion()
	_test_call_too_many()
	_test_read_only()
	_test_api()
	_test_cost()
	expect_equal(_errors.count, _expected_errors, "REQ-13: no other error in the console")
	OS.remove_logger(_errors)


# Busy waiting: a sleep of the system can end too early or much too late.
func _let_pass(microseconds: int) -> void:
	var begin: int = Time.get_ticks_usec()
	while Time.get_ticks_usec() - begin < microseconds:
		pass


func _test_measure() -> void:
	var stopwatch := Stopwatch.new()
	stopwatch.start()
	_let_pass(2000)
	stopwatch.stop()
	var measured: TimeSpan = stopwatch.elapsed
	expect(measured >= TimeSpan.from_milliseconds(2), "REQ-1: start, stop and read at least 2 ms")
	_let_pass(1000)
	expect_equal(stopwatch.elapsed, measured, "REQ-1: a stopped stopwatch keeps its time")

	stopwatch = Stopwatch.start_new()
	expect(stopwatch.is_running(), "REQ-7: start_new() runs at once")
	var first: TimeSpan = stopwatch.elapsed
	_let_pass(1000)
	var second: TimeSpan = stopwatch.elapsed
	expect(second >= first + TimeSpan.from_milliseconds(1), "REQ-3: the time goes on while it runs")
	expect(stopwatch.is_running(), "REQ-3: reading does not stop it")
	var went_back: bool = false
	for _i: int in 1000:
		first = second
		second = stopwatch.elapsed
		went_back = went_back or second < first
	expect(not went_back, "REQ-3: the time never goes back")


func _test_intervals() -> void:
	var stopwatch := Stopwatch.start_new()
	_let_pass(2000)
	stopwatch.stop()
	var first: TimeSpan = stopwatch.elapsed
	_let_pass(20000)
	var begin: int = Time.get_ticks_usec()
	stopwatch.start()
	_let_pass(3000)
	stopwatch.stop()
	var second := TimeSpan.from_microseconds(Time.get_ticks_usec() - begin)
	expect(stopwatch.elapsed >= first + TimeSpan.from_milliseconds(3), "REQ-4: two intervals add up")
	expect(stopwatch.elapsed <= first + second, "REQ-4: the time between them does not count")


func _test_reset_and_restart() -> void:
	var stopwatch := Stopwatch.new()
	expect(not stopwatch.is_running(), "REQ-8: a new one does not run")
	stopwatch.start()
	expect(stopwatch.is_running(), "REQ-8: it runs after start()")
	stopwatch.stop()
	expect(not stopwatch.is_running(), "REQ-8: it does not run after stop()")

	stopwatch.start()
	_let_pass(1000)
	stopwatch.reset()
	expect(not stopwatch.is_running(), "REQ-5: reset() stops")
	expect_equal(stopwatch.elapsed, TimeSpan(), "REQ-5: reset() sets the time to zero")

	stopwatch.start()
	_let_pass(20000)
	var begin: int = Time.get_ticks_usec()
	stopwatch.restart()
	expect(stopwatch.is_running(), "REQ-6: restart() runs on")
	stopwatch.stop()
	expect(stopwatch.elapsed <= TimeSpan.from_microseconds(Time.get_ticks_usec() - begin), "REQ-6: restart() begins at zero")
	stopwatch.restart()
	expect(stopwatch.is_running(), "REQ-6: restart() starts a stopped one")


func _test_result() -> void:
	var stopwatch := Stopwatch.start_new()
	_let_pass(2000)
	stopwatch.stop()
	var elapsed: TimeSpan = stopwatch.elapsed
	expect_equal(elapsed.total_milliseconds, elapsed.total_microseconds / 1000.0, "REQ-9: as milliseconds")
	expect_equal(elapsed.total_seconds, elapsed.total_microseconds / 1000000.0, "REQ-9: as seconds")
	expect(elapsed > TimeSpan.from_milliseconds(1), "REQ-9: compare with a duration")
	expect_equal(elapsed.format("ss.fff"), "%02d.%03d" % [elapsed.seconds, elapsed.milliseconds], "REQ-9: in my own format")


func _test_print() -> void:
	var stopwatch := Stopwatch.new()
	expect_equal(str(stopwatch), "00:00:00", "REQ-10: the text before the first start")
	stopwatch.start()
	_let_pass(1000)
	stopwatch.stop()
	expect_equal(str(stopwatch), str(stopwatch.elapsed), "REQ-10: the text is the measured time")


func _test_pause_and_slow_motion() -> void:
	get_tree().paused = true
	Engine.time_scale = 0.1
	var stopwatch := Stopwatch.start_new()
	var begin: int = Time.get_ticks_usec()
	# This timer runs in the pause and in real time.
	await get_tree().create_timer(0.05, true, false, true).timeout
	var real := TimeSpan.from_microseconds(Time.get_ticks_usec() - begin)
	stopwatch.stop()
	get_tree().paused = false
	Engine.time_scale = 1.0
	expect(real > TimeSpan(), "REQ-11: time passed in the pause")
	expect(stopwatch.elapsed >= real, "REQ-11: it runs on in the pause and in slow motion")


func _test_call_too_many() -> void:
	var stopwatch := Stopwatch.new()
	expect_equal(stopwatch.elapsed, TimeSpan(), "REQ-13: zero before the first start")
	stopwatch.stop()
	expect_equal(stopwatch.elapsed, TimeSpan(), "REQ-13: stop() without start()")
	stopwatch.start()
	_let_pass(1000)
	stopwatch.start()
	expect(stopwatch.elapsed >= TimeSpan.from_milliseconds(1), "REQ-13: a second start() does not begin anew")
	stopwatch.stop()
	var measured: TimeSpan = stopwatch.elapsed
	stopwatch.stop()
	expect_equal(stopwatch.elapsed, measured, "REQ-13: a second stop() changes nothing")


func _test_read_only() -> void:
	expect_equal(_compile("print(stopwatch.elapsed)"), OK, "REQ-14: a script may read elapsed")
	_expect_read_only("stopwatch.elapsed = TimeSpan()")
	_expect_read_only("stopwatch.elapsed.hours = 4")

	var stopwatch := Stopwatch.new()
	var copy: TimeSpan = stopwatch.elapsed
	copy.hours = 4
	expect_equal(stopwatch.elapsed, TimeSpan(), "REQ-14: changing a copy does not change the stopwatch")


func _compile(line: String) -> Error:
	var script := GDScript.new()
	script.source_code = "extends RefCounted\n\nfunc measure() -> void:\n\tvar stopwatch := Stopwatch.new()\n\t%s\n" % line
	return script.reload()


func _expect_read_only(line: String) -> void:
	print("  expected error: ", line)
	var before: int = _errors.count
	expect(_compile(line) != OK, "REQ-14: '%s' does not compile" % line)
	expect(_errors.last.contains("read-only property"), "REQ-14: '%s' names the reason (got: %s)" % [line, _errors.last])
	expect_equal(_errors.count, before + 1, "REQ-14: '%s' gives one error" % line)
	_expected_errors += 1


func _test_api() -> void:
	var names := PackedStringArray()
	for method: Dictionary in ClassDB.class_get_method_list("Stopwatch", true):
		names.append(method.name)
	names.sort()
	expect_equal(", ".join(names), "get_elapsed, is_running, reset, restart, start, start_new, stop", "REQ-16: the same steps in GDScript and C#")
	expect(ClassDB.can_instantiate("Stopwatch"), "REQ-18: it exists on %s" % OS.get_name())


func _test_cost() -> void:
	# Baseline first: two calls of Time.get_ticks_usec() and a subtraction.
	var by_hand: int = _best(_run_by_hand)
	var measured: int = _best(_run_stopwatch)
	print("  REQ-21, GDScript, %d rounds, best of %d runs" % [ROUNDS, RUNS])
	print("  Expected | Measured")
	print("  %d us (ticks by hand, the same within the noise) | %d us (start() and stop()), factor %.2f" % [by_hand, measured, float(measured) / by_hand])
	expect(measured <= by_hand * MAX_FACTOR, "REQ-21: costs at most %.0f times as much as by hand" % MAX_FACTOR)


func _best(run: Callable) -> int:
	var best: int = run.call()
	for _i: int in RUNS - 1:
		best = mini(best, run.call())
	return best


func _run_by_hand() -> int:
	var sum: int = 0
	var begin: int = Time.get_ticks_usec()
	for _i: int in ROUNDS:
		var start: int = Time.get_ticks_usec()
		sum += Time.get_ticks_usec() - start
	return Time.get_ticks_usec() - begin


func _run_stopwatch() -> int:
	var stopwatch := Stopwatch.new()
	var begin: int = Time.get_ticks_usec()
	for _i: int in ROUNDS:
		stopwatch.start()
		stopwatch.stop()
	return Time.get_ticks_usec() - begin
