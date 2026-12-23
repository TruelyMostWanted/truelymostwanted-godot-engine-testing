extends Node
## Measurements of Broadcast Events. Run it headless on a desktop system, nothing else running. Prints every run, median and maximum.
## REQ-23: an event with ten listeners against a signal with ten connections. Expected: a ratio of at most 2.
## REQ-20: emit() without listeners. Expected: a debugger with Record off costs the same as no debugger.
## For Record on, the script plays the debugger: it starts itself again with --remote-debug and talks to that child.
## Exit code 1 if the runs are no valid measurement (calls or records are missing), not if a value is too high.

const RUNS: int = 9
const EMITS: int = 20000
const LISTENERS: int = 10
const FRAMES: int = 50
## The debugger records only the first 200 events of a frame (MAX_FRAME_RECORDS of the engine).
const EMITS_PER_FRAME: int = 200
const TIME_LIMIT_MSEC: int = 30000
const NAMES_SETTING: String = "application/events/declared_names"

signal ten_connections(sender: Object, event: StringName, payload: Variant)


class Listener extends RefCounted:
	static var calls: int = 0

	func hear(_sender: Object, _event: StringName, _payload: Variant) -> void:
		calls += 1


var _valid: bool = true
var _go: bool = false


func _ready() -> void:
	if "child" in OS.get_cmdline_user_args():
		await _run_child()
	else:
		_measure_ten_listeners()
		_measure_declared_names()
		await _measure_record()
		print("valid measurement: ", _valid)
	get_tree().quit(0 if _valid else 1)


func _print_row(label: String, values: Array[float]) -> void:
	var sorted_values: Array[float] = values.duplicate()
	sorted_values.sort()
	var texts: Array[String] = []
	for value: float in values:
		texts.append("%.3f" % value)
	print("%s: median %.3f, maximum %.3f, runs %s" % [label, sorted_values[RUNS / 2], sorted_values[-1], " ".join(texts)])


func _check(condition: bool, message: String) -> void:
	if not condition:
		_valid = false
		printerr("not valid: ", message)


func _time_signal() -> float:
	var start: int = Time.get_ticks_usec()
	for _i: int in EMITS:
		ten_connections.emit(self, &"bench/ten", 1)
	return float(Time.get_ticks_usec() - start) / EMITS


func _time_event(event: StringName) -> float:
	var start: int = Time.get_ticks_usec()
	for _i: int in EMITS:
		EventServer.emit(self, event, 1)
	return float(Time.get_ticks_usec() - start) / EMITS


func _measure_ten_listeners() -> void:
	var listeners: Array[Listener] = []
	for _i: int in LISTENERS:
		var listener: Listener = Listener.new()
		listeners.append(listener)
		ten_connections.connect(listener.hear)
		EventServer.add_listener(&"bench/ten", listener.hear)
	var signal_usec: Array[float] = []
	var event_usec: Array[float] = []
	var ratios: Array[float] = []
	for run: int in range(1, RUNS + 1):
		if run % 2 == 1:
			signal_usec.append(_time_signal())
			event_usec.append(_time_event(&"bench/ten"))
		else:
			event_usec.append(_time_event(&"bench/ten"))
			signal_usec.append(_time_signal())
		ratios.append(event_usec[-1] / signal_usec[-1])
	_print_row("signal with ten connections, us per emit", signal_usec)
	_print_row("event with ten listeners, us per emit", event_usec)
	_print_row("ratio event / signal (expected at most 2)", ratios)
	_check(Listener.calls == 2 * RUNS * EMITS * LISTENERS, "%d calls of the listeners" % Listener.calls)
	for listener: Listener in listeners:
		EventServer.remove_all_listeners(listener)
		ten_connections.disconnect(listener.hear)


func _measure_declared_names() -> void:
	var lists: Array[PackedStringArray] = [PackedStringArray(), PackedStringArray(["bench/none", "boss/health_changed", "enemy/defeated", "player/healed", "quest/advanced", "wave/started"])]
	var usec: Array[Array] = [[] as Array[float], [] as Array[float]]
	for run: int in range(1, RUNS + 1):
		for step: int in 2:
			var filled: int = (run + step + 1) % 2
			ProjectSettings.set_setting(NAMES_SETTING, lists[filled])
			EventServer.emit(self, &"bench/none") # Reads the changed list, outside the measured time.
			usec[filled].append(_time_event(&"bench/none"))
	ProjectSettings.set_setting(NAMES_SETTING, PackedStringArray())
	_print_row("emit without listeners, empty list of names, us", usec[0])
	_print_row("emit without listeners, six names in the list, us", usec[1])


## One run spread over many frames. Returns the time per emit() and per round of an empty loop, in microseconds.
func _time_frames() -> Array[float]:
	var emit_usec: int = 0
	var empty_usec: int = 0
	for _frame: int in FRAMES:
		await get_tree().process_frame
		var start: int = Time.get_ticks_usec()
		for _i: int in EMITS_PER_FRAME:
			EventServer.emit(self, &"bench/none", 1)
		var middle: int = Time.get_ticks_usec()
		for _i: int in EMITS_PER_FRAME:
			pass
		empty_usec += Time.get_ticks_usec() - middle
		emit_usec += middle - start
	await get_tree().process_frame # The records of the last frame are sent.
	return [float(emit_usec) / (FRAMES * EMITS_PER_FRAME), float(empty_usec) / (FRAMES * EMITS_PER_FRAME)]


func _run_child() -> void:
	get_tree().create_timer(TIME_LIMIT_MSEC / 1000.0).timeout.connect(get_tree().quit)
	EngineDebugger.register_message_capture("bench", _on_debugger_message)
	for run: int in range(1, RUNS + 1):
		for step: int in 2:
			var record: bool = (run + step) % 2 == 0
			_go = false
			EngineDebugger.send_message("bench:ready", [record])
			while not _go:
				await get_tree().process_frame
			var usec: Array[float] = await _time_frames()
			EngineDebugger.send_message("bench:result", [record, usec[0], usec[1]])
	EngineDebugger.send_message("bench:done", [])
	await get_tree().process_frame
	EngineDebugger.unregister_message_capture("bench")


func _on_debugger_message(message: String, _data: Array) -> bool:
	_go = message == "go"
	return _go


func _measure_record() -> void:
	var without_usec: Array[float] = []
	var without_empty_usec: Array[float] = []
	for _run: int in RUNS:
		var usec: Array[float] = await _time_frames()
		without_usec.append(usec[0])
		without_empty_usec.append(usec[1])
	_print_row("no debugger, us per emit", without_usec)
	_print_row("no debugger, us per empty round", without_empty_usec)

	var server: TCPServer = TCPServer.new()
	var listen_error: Error = server.listen(0, "127.0.0.1")
	_check(listen_error == OK, "no port for the debugger: %s" % error_string(listen_error))
	var address: String = "tcp://127.0.0.1:%d" % server.get_local_port()
	var child: int = OS.create_process(OS.get_executable_path(), ["--headless", "--path", ProjectSettings.globalize_path("res://"), "--remote-debug", address, scene_file_path, "--", "child"])
	var peer: PacketPeerStream = PacketPeerStream.new()
	peer.input_buffer_max_size = 1 << 23
	# Index 0: Record off, index 1: Record on.
	var emit_usec: Array[Array] = [[] as Array[float], [] as Array[float]]
	var empty_usec: Array[Array] = [[] as Array[float], [] as Array[float]]
	var batches: Array[int] = [0, 0]
	var records: int = 0
	var left_out: int = 0
	var recording: int = 0
	var done: bool = false
	var deadline: int = Time.get_ticks_msec() + TIME_LIMIT_MSEC
	while not done and Time.get_ticks_msec() < deadline and OS.is_process_running(child):
		await get_tree().process_frame
		if peer.stream_peer == null:
			if server.is_connection_available():
				peer.stream_peer = server.take_connection()
			continue
		while peer.get_available_packet_count() > 0:
			var message: Array = peer.get_var() # Name, thread, data.
			var data: Array = message[2]
			match message[0]:
				"bench:ready":
					recording = int(data[0])
					peer.put_var(["event_server:record", message[1], [data[0]]])
					peer.put_var(["bench:go", message[1], []])
				"bench:result":
					emit_usec[int(data[0])].append(data[1])
					empty_usec[int(data[0])].append(data[2])
				"event_server:batch":
					batches[recording] += 1
					records += data[0].size()
					left_out += data[1]
				"bench:done":
					done = true
	while OS.is_process_running(child) and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	if OS.is_process_running(child):
		OS.kill(child)
	_check(done, "the child did not finish")
	if not done:
		return
	_print_row("debugger, Record off, us per emit", emit_usec[0])
	_print_row("debugger, Record off, us per empty round", empty_usec[0])
	_print_row("debugger, Record on, us per emit (no limit)", emit_usec[1])
	_print_row("debugger, Record on, us per empty round", empty_usec[1])
	print("batches with Record off: %d, on: %d, records: %d, left out: %d" % [batches[0], batches[1], records, left_out])
	_check(batches[0] == 0, "events were recorded with Record off")
	_check(batches[1] == RUNS * FRAMES and records == RUNS * FRAMES * EMITS_PER_FRAME and left_out == 0, "events are missing with Record on")
