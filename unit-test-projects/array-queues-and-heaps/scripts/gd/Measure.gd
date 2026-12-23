extends Node
## Measures the front calls, the priority queue, reading, push_back() and the memory of Array. Run it with the old and the new engine:
## the old one has no priority methods and skips them.
## Expected and measured values: the Measurements section of the wiki guide and issue #797.

const SMALL: int = 100
const LARGE: int = 100000
const ROUNDS: int = 5
const ARRAYS: int = 10000


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build())
	for size: int in [SMALL, LARGE]:
		print("pop_front + push_back, ", size, " elements: ", _best(_line.bind(size)), " ns per step")
		print("push_front, from ", size, " to ", size * 2, " elements: ", _best(_push_front.bind(size)), " ns per call")
	print("read by index, ", LARGE, " elements: ", _best(_read), " ns per call")
	print("push_back, ", LARGE, " elements: ", _best(_push_back), " ns per call")
	if Callable.create([], &"enqueue_by_priority").is_valid():
		for size: int in [SMALL, LARGE]:
			print("enqueue_by_priority + dequeue_by_priority, ", size, " elements: ", _best(_heap.bind(size)), " ns per step")
		_count_comparisons()
	_measure_memory()
	get_tree().quit()


## The fastest of some rounds: the least disturbed one.
func _best(measure: Callable) -> float:
	var best: float = INF
	for _i: int in ROUNDS:
		best = minf(best, measure.call())
	return snappedf(best, 0.1)


func _filled(size: int) -> Array:
	var array: Array = []
	array.resize(size)
	array.fill(1)
	return array


## As many steps as the large line has elements, but at most one second: the old engine moves the whole line.
func _line(size: int) -> float:
	var line: Array = _filled(size)
	var steps: int = 0
	var start: int = Time.get_ticks_usec()
	while steps < LARGE and Time.get_ticks_usec() - start < 1000000:
		for _i: int in 100:
			line.push_back(line.pop_front())
		steps += 100
	return (Time.get_ticks_usec() - start) * 1000.0 / steps


## Doubles the array, for the small one often enough to be measured. At most one second.
func _push_front(size: int) -> float:
	var steps: int = 0
	var usec: int = 0
	while steps < LARGE and usec < 1000000:
		var array: Array = _filled(size)
		var start: int = Time.get_ticks_usec()
		var calls: int = 0
		while calls < size and Time.get_ticks_usec() - start < 1000000:
			for _i: int in 100:
				array.push_front(1)
			calls += 100
		usec += Time.get_ticks_usec() - start
		steps += calls
	return usec * 1000.0 / steps


## A turn order: the first one acts and comes back with a later time. Without a static type, so that the old engine loads the script.
func _heap(size: int) -> float:
	var heap: Variant = range(size)
	var start: int = Time.get_ticks_usec()
	for i: int in LARGE:
		heap.enqueue_by_priority(heap.dequeue_by_priority() + (i * 7919) % size + 1)
	return (Time.get_ticks_usec() - start) * 1000.0 / LARGE


## The most comparisons of one call with 100,000 elements. Expected: at most 17 to push and 34 to pop.
func _count_comparisons() -> void:
	var count: Array[int] = [0]
	var smaller: Callable = func(a: int, b: int) -> bool:
		count[0] += 1
		return a < b
	var heap: Variant = range(LARGE)
	var push: int = 0
	var pop: int = 0
	for i: int in 1000:
		count[0] = 0
		heap.dequeue_by_priority_custom(smaller)
		pop = maxi(pop, count[0])
		count[0] = 0
		heap.enqueue_by_priority_custom(-i, smaller)
		push = maxi(push, count[0])
	print("comparisons, ", LARGE, " elements: push at most ", push, ", pop at most ", pop)


func _read() -> float:
	var array: Array = _filled(LARGE)
	var sum: int = 0
	var start: int = Time.get_ticks_usec()
	for _round: int in 10:
		for i: int in LARGE:
			sum += array[i]
	var usec: int = Time.get_ticks_usec() - start
	assert(sum == LARGE * 10)
	return usec * 1000.0 / (LARGE * 10)


func _push_back() -> float:
	var usec: int = 0
	for _round: int in 10:
		var array: Array = []
		var start: int = Time.get_ticks_usec()
		for i: int in LARGE:
			array.push_back(i)
		usec += Time.get_ticks_usec() - start
	return usec * 1000.0 / (LARGE * 10)


## Static memory per array: empty, and with one element.
func _measure_memory() -> void:
	var holder: Array = []
	holder.resize(ARRAYS)
	var before: int = OS.get_static_memory_usage()
	for i: int in ARRAYS:
		holder[i] = []
	var empty: int = OS.get_static_memory_usage()
	for i: int in ARRAYS:
		holder[i].push_back(1)
	var used: int = OS.get_static_memory_usage()
	print("memory: empty array ", float(empty - before) / ARRAYS, " bytes, first element ", float(used - empty) / ARRAYS, " bytes more")
