extends Node
## Benchmark of Node Tags (REQ-20), medians of three runs. Also runs in a build without node tags: it prints what that build has.
## Expected and measured values: the Measurements section of the wiki guide and issue #1056.
## Compare the rows "call()" with each other (new names are only reachable that way here) and the direct rows with the baseline.

const NODES: int = 10000
const LISTED: int = 100
const CHECKS: int = 1000000
const LISTS: int = 10000
const RUNS: int = 3

var _node: Node


func _ready() -> void:
	var has_tags: bool = has_method("has_any_node_tag")
	print("Node tags in this build: ", has_tags)
	_measure_create()
	_measure_checks(has_tags)
	_measure_list(has_tags)
	get_tree().quit()


func _measure_create() -> void:
	var memory: Array[float] = []
	var time: Array[float] = []
	var nodes: Array = []
	nodes.resize(NODES)
	# One run more than counted: the first one warms up.
	for run: int in RUNS + 1:
		var memory_start: int = OS.get_static_memory_usage()
		var start: int = Time.get_ticks_usec()
		for i: int in NODES:
			nodes[i] = Node.new()
		var usec: int = Time.get_ticks_usec() - start
		var bytes: int = OS.get_static_memory_usage() - memory_start
		for node: Node in nodes:
			node.free()
		if run > 0:
			memory.append(bytes / 1000000.0)
			time.append(usec / 1000.0)
	print("memory of 10,000 plain nodes: ", _median(memory), " MB")
	print("create 10,000 plain nodes: ", _median(time), " ms")


func _measure_checks(has_tags: bool) -> void:
	_node = Node.new()
	add_child(_node)
	_node.add_to_group("c")

	var empty: float = _ns(_loop_empty)
	print("empty loop: ", empty, " ns (subtracted below)")
	print("direct, one is_in_group(): ", _ns(_loop_one_group) - empty, " ns")
	print("direct, three is_in_group(): ", _ns(_loop_three_groups) - empty, " ns")
	print("call(), one is_in_group(): ", _ns(_loop_one_group_call) - empty, " ns")
	print("call(), three is_in_group(): ", _ns(_loop_three_groups_call) - empty, " ns")
	if has_tags:
		# Mask 4 is one tag, mask 7 any of three.
		_node.set("node_tags", 4)
		print("call(), one tag by mask: ", _ns(_loop_mask_call.bind(4)) - empty, " ns")
		print("call(), any of three tags: ", _ns(_loop_mask_call.bind(7)) - empty, " ns")
	_node.free()


func _loop_empty() -> void:
	for i: int in CHECKS:
		pass


func _loop_one_group() -> void:
	for i: int in CHECKS:
		if _node.is_in_group(&"c"):
			pass


func _loop_three_groups() -> void:
	for i: int in CHECKS:
		if _node.is_in_group(&"a") or _node.is_in_group(&"b") or _node.is_in_group(&"c"):
			pass


func _loop_one_group_call() -> void:
	for i: int in CHECKS:
		if _node.call(&"is_in_group", &"c"):
			pass


func _loop_three_groups_call() -> void:
	for i: int in CHECKS:
		if _node.call(&"is_in_group", &"a") or _node.call(&"is_in_group", &"b") or _node.call(&"is_in_group", &"c"):
			pass


func _loop_mask_call(mask: int) -> void:
	for i: int in CHECKS:
		if _node.call(&"has_any_node_tag", mask):
			pass


func _measure_list(has_tags: bool) -> void:
	var holder := Node.new()
	add_child(holder)
	for i: int in NODES:
		var node := Node.new()
		if i % (NODES / LISTED) == 0:
			node.add_to_group("listed")
			if has_tags:
				node.set("node_tags", 1)
		holder.add_child(node)

	print("direct, get_nodes_in_group() of 100: ", _us(_loop_group_list), " us")
	print("call(), get_nodes_in_group() of 100: ", _us(_loop_group_list_call), " us")
	if has_tags:
		print("nodes listed by tag: ", get_tree().call(&"get_nodes_with_any_tag", 1).size())  # Also sorts the list once.
		print("call(), get_nodes_with_any_tag() of 100: ", _us(_loop_tag_list_call), " us")
	holder.free()


func _loop_group_list() -> void:
	var tree: SceneTree = get_tree()
	for i: int in LISTS:
		tree.get_nodes_in_group(&"listed")


func _loop_group_list_call() -> void:
	var tree: SceneTree = get_tree()
	for i: int in LISTS:
		tree.call(&"get_nodes_in_group", &"listed")


func _loop_tag_list_call() -> void:
	var tree: SceneTree = get_tree()
	for i: int in LISTS:
		tree.call(&"get_nodes_with_any_tag", 1)


## Median time of one of the CHECKS passes of the loop, in nanoseconds.
func _ns(loop: Callable) -> float:
	return snappedf(_median_usec(loop) * 1000.0 / CHECKS, 0.1)


## Median time of one of the LISTS passes of the loop, in microseconds.
func _us(loop: Callable) -> float:
	return snappedf(_median_usec(loop) / LISTS, 0.01)


func _median_usec(loop: Callable) -> float:
	var times: Array[float] = []
	for run: int in RUNS:
		var start: int = Time.get_ticks_usec()
		loop.call()
		times.append(float(Time.get_ticks_usec() - start))
	return _median(times)


func _median(values: Array[float]) -> float:
	values.sort()
	return values[values.size() / 2]
