extends Node
## Benchmark of Scene Notifications: 10,000 receivers below one plain node, five runs. Run it headless with nothing else running.
## At once: send_to_subtree() against propagate_notification() on the same node, the order changes from run to run. At most 2 times as long (REQ-24).
## Spread: 500 nodes per frame, the 19 frames after the first one. Every single frame stays under 1000 us (REQ-25).
## Expected and measured values: the Measurements section of the wiki guide and issue #1116.

const NODE_COUNT: int = 10000
const NODES_PER_FRAME: int = 500
const RUN_COUNT: int = 5

var _village: Node = Node.new()
var _probe: Probe = Probe.new()


func _ready() -> void:
	Receiver.night = SceneNotificationServer.register_notification(&"measure/night")
	for _i: int in NODE_COUNT:
		_village.add_child(Receiver.new())
	add_child(_village)
	add_child(_probe)
	# From here on every step is exactly one frame.
	await _next_frame()
	_measure_at_once()
	await _measure_spread()
	get_tree().quit()


func _measure_at_once() -> void:
	var server_times: Array = []
	var godot_times: Array = []
	var ratios: Array = []
	for run: int in RUN_COUNT:
		if run % 2 == 0:
			server_times.append(_time_of_server())
			godot_times.append(_time_of_godot())
		else:
			godot_times.append(_time_of_godot())
			server_times.append(_time_of_server())
		ratios.append(snappedf(float(server_times[run]) / float(godot_times[run]), 0.01))
		print("at once, run %d: send_to_subtree %d us, propagate_notification %d us, ratio %.2f" % [run + 1, server_times[run], godot_times[run], ratios[run]])
	print("at once, send_to_subtree in us: ", _summary(server_times))
	print("at once, propagate_notification in us: ", _summary(godot_times))
	print("at once, ratio: ", _summary(ratios))


func _time_of_server() -> int:
	Receiver.told_count = 0
	var start: int = Time.get_ticks_usec()
	SceneNotificationServer.send_to_subtree(_village, Receiver.night)
	var time: int = Time.get_ticks_usec() - start
	_check_told_count("send_to_subtree")
	return time


func _time_of_godot() -> int:
	Receiver.told_count = 0
	var start: int = Time.get_ticks_usec()
	_village.propagate_notification(Receiver.night)
	var time: int = Time.get_ticks_usec() - start
	_check_told_count("propagate_notification")
	return time


## The idle line is the same time without a sending: what the probe itself costs.
func _measure_spread() -> void:
	var idle_times: Array = []
	var spread_times: Array = []
	for run: int in RUN_COUNT:
		var idle: Array = await _times_of_next_frames()
		Receiver.told_count = 0
		SceneNotificationServer.send_to_subtree(_village, Receiver.night, NODES_PER_FRAME)
		var spread: Array = await _times_of_next_frames()
		_check_told_count("spread")
		print("spread, run %d in us per frame: %s, idle: %s" % [run + 1, _summary(spread), _summary(idle)])
		idle_times.append_array(idle)
		spread_times.append_array(spread)
	print("spread, all runs in us per frame: ", _summary(spread_times))
	print("idle, all runs in us per frame: ", _summary(idle_times))


## A fixed number of frames, also if nobody is told. The current frame does not count: the first nodes are told in it.
func _times_of_next_frames() -> Array:
	@warning_ignore("integer_division")
	var frame_count: int = NODE_COUNT / NODES_PER_FRAME - 1
	var first_frame: int = Engine.get_process_frames() + 1
	# One more: the time of a frame is written after this function goes on.
	for _i: int in frame_count + 1:
		await _next_frame()
	var times: Array = []
	for frame: int in range(first_frame, first_frame + frame_count):
		times.append(_probe.times[frame])
	return times


func _check_told_count(call_name: String) -> void:
	if Receiver.told_count != NODE_COUNT:
		printerr("%s told %d of %d nodes" % [call_name, Receiver.told_count, NODE_COUNT])


func _summary(values: Array) -> String:
	var sorted: Array = values.duplicate()
	sorted.sort()
	@warning_ignore("integer_division")
	return "median %s, maximum %s" % [sorted[sorted.size() / 2], sorted[-1]]


func _next_frame() -> void:
	await get_tree().create_timer(0.0).timeout


class Receiver extends Node:
	static var night: int = 0
	static var told_count: int = 0

	func _notification(what: int) -> void:
		if what == night:
			told_count += 1


## Measures the server from outside: _process() of the last node runs right before it, a timer of 0 seconds right after it in the same frame.
class Probe extends Node:
	# Frame -> microseconds.
	var times: Dictionary[int, int] = {}

	func _init() -> void:
		process_priority = 1000000

	func _process(_delta: float) -> void:
		var start: int = Time.get_ticks_usec()
		get_tree().create_timer(0.0).timeout.connect(_write_time.bind(Engine.get_process_frames(), start))

	func _write_time(frame: int, start: int) -> void:
		times[frame] = Time.get_ticks_usec() - start
