extends FeatureTest
## Full API test of the queue, heap and sorted insert methods of Array, typed and untyped.
## The error cases check that the array stays as it is; the error texts are checked by the unit tests of the engine.

var _locked: Array = []


func _run_tests() -> void:
	_test_queue()
	_test_heap()
	_test_heap_with_number_in_front()
	_test_heap_custom()
	_test_insert_sorted()
	_test_sorted_array_is_heap()
	_test_empty()
	# These calls report errors on purpose.
	Engine.print_error_messages = false
	_test_read_only()
	_test_wrong_type()
	_test_cannot_compare()
	_test_no_heap()
	_test_wrong_function()
	_test_function_changes_array()
	Engine.print_error_messages = true


func _test_queue() -> void:
	var line: Array = []
	line.enqueue("Goblin")
	line.enqueue("Orc")
	expect_equal(line.dequeue(), "Goblin", "untyped: dequeue gives the first one")
	line.enqueue("Troll")
	expect_equal(line, ["Orc", "Troll"], "untyped: the others keep their order")

	var typed: Array[String] = []
	typed.enqueue("Goblin")
	typed.enqueue("Orc")
	expect_equal(typed.dequeue(), "Goblin", "typed: dequeue gives the first one")
	expect_equal(typed.size(), 1, "typed: dequeue removes it")


func _test_heap() -> void:
	var heap: Array = []
	var typed: Array[int] = []
	for number: int in [5, 1, 4, 1, 3]:
		heap.heap_push(number)
		typed.heap_push(number)
	expect_equal(heap.heap_peek(), 1, "untyped: heap_peek gives the smallest")
	expect_equal(typed.heap_peek(), 1, "typed: heap_peek gives the smallest")
	expect_equal(heap.size(), 5, "heap_peek removes nothing")
	var from_heap: Array = []
	var from_typed: Array = []
	while not heap.is_empty():
		from_heap.append(heap.heap_pop())
		from_typed.append(typed.heap_pop())
	expect_equal(from_heap, [1, 1, 3, 4, 5], "untyped: heap_pop gives the smallest first")
	expect_equal(from_typed, [1, 1, 3, 4, 5], "typed: heap_pop gives the smallest first")


func _test_heap_with_number_in_front() -> void:
	var orc: RefCounted = RefCounted.new()
	var goblin: RefCounted = RefCounted.new()
	var turns: Array[Array] = []
	turns.heap_push([15, orc])
	turns.heap_push([12, goblin])
	turns.heap_push([15, goblin])
	expect_equal(turns.heap_pop(), [12, goblin], "[12, unit] comes before [15, unit]")
	expect_equal(turns.heap_pop()[0], 15, "equal numbers both come out")
	expect_equal(turns.heap_pop()[0], 15, "equal numbers both come out")


func _test_heap_custom() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var heap: Array = []
	var typed: Array[int] = []
	for number: int in [3, 7, 5]:
		heap.heap_push_custom(number, larger)
		typed.heap_push_custom(number, larger)
	expect_equal(heap.heap_pop_custom(larger), 7, "untyped: the largest first")
	expect_equal(typed.heap_pop_custom(larger), 7, "typed: the largest first")
	expect_equal(heap.heap_pop_custom(larger), 5, "untyped: then the next one")
	expect_equal(typed.heap_pop_custom(larger), 5, "typed: then the next one")


func _test_insert_sorted() -> void:
	var scores: Array[int] = [100, 250, 400]
	expect_equal(scores.insert_sorted(300), 2, "typed: insert_sorted returns the place")
	expect_equal(scores, [100, 250, 300, 400], "typed: the array stays sorted")
	var untyped: Array = [100, 250, 250]
	expect_equal(untyped.insert_sorted(250), 3, "untyped: an equal value goes behind the others")

	var better: Callable = func(a: int, b: int) -> bool: return a > b
	var best: Array[int] = [400, 250]
	expect_equal(best.insert_sorted_custom(300, better), 1, "typed: insert_sorted_custom uses the function")
	var best_untyped: Array = [400, 250]
	expect_equal(best_untyped.insert_sorted_custom(250, better), 2, "untyped: an equal score goes behind the others")


func _test_sorted_array_is_heap() -> void:
	var numbers: Array = [5, 1, 3]
	numbers.sort()
	numbers.heap_push(2)
	expect_equal(numbers.heap_pop(), 1, "a sorted array works as a heap")


func _test_empty() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var typed: Array[int] = []
	expect_equal([].dequeue(), null, "untyped: dequeue on empty gives null")
	expect_equal([].heap_pop(), null, "untyped: heap_pop on empty gives null")
	expect_equal([].heap_pop_custom(larger), null, "untyped: heap_pop_custom on empty gives null")
	expect_equal([].heap_peek(), null, "untyped: heap_peek on empty gives null")
	expect_equal(typed.dequeue(), null, "typed: dequeue on empty gives null")
	expect_equal(typed.heap_pop(), null, "typed: heap_pop on empty gives null")
	expect_equal(typed.heap_peek(), null, "typed: heap_peek on empty gives null")


func _test_read_only() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var array: Array = [1, 2, 3]
	array.make_read_only()
	array.enqueue(4)
	array.heap_push(0)
	array.heap_push_custom(9, larger)
	expect_equal(array.dequeue(), null, "read-only: dequeue gives null")
	expect_equal(array.heap_pop(), null, "read-only: heap_pop gives null")
	expect_equal(array.heap_pop_custom(larger), null, "read-only: heap_pop_custom gives null")
	expect_equal(array.insert_sorted(2), -1, "read-only: insert_sorted gives -1")
	expect_equal(array.insert_sorted_custom(2, larger), -1, "read-only: insert_sorted_custom gives -1")
	expect_equal(array.heap_peek(), 1, "read-only: heap_peek works")
	expect_equal(array, [1, 2, 3], "read-only: the array stays as it is")


func _test_wrong_type() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var numbers: Array[int] = [1, 2, 3]
	# Without a static type, so that the check happens while the game runs.
	var wrong: Variant = "Orc"
	numbers.enqueue(wrong)
	numbers.heap_push(wrong)
	numbers.heap_push_custom(wrong, larger)
	expect_equal(numbers.insert_sorted(wrong), -1, "wrong type: insert_sorted gives -1")
	expect_equal(numbers.insert_sorted_custom(wrong, larger), -1, "wrong type: insert_sorted_custom gives -1")
	expect_equal(numbers, [1, 2, 3], "wrong type: the array stays as it is")


func _test_cannot_compare() -> void:
	var units: Array[RefCounted] = []
	units.heap_push(RefCounted.new())
	expect_equal(units.size(), 1, "the first unit is always added")
	units.heap_push(RefCounted.new())
	expect_equal(units.size(), 1, "the second unit without a number is not added")
	expect_equal(units.insert_sorted(RefCounted.new()), -1, "insert_sorted of a unit gives -1")
	var others: Array = [RefCounted.new(), RefCounted.new(), RefCounted.new()]
	var taken: int = 0
	while not others.is_empty():
		others.heap_pop()
		taken += 1
	expect_equal(taken, 3, "a loop over units without a number ends")


func _test_no_heap() -> void:
	var numbers: Array = [5, 1, 3]
	expect_equal(numbers.heap_pop(), 5, "no heap: heap_pop gives the first element")
	expect_equal(numbers.size(), 2, "no heap: heap_pop removes it")


func _test_wrong_function() -> void:
	var no_bool: Callable = func(_a: int, _b: int) -> int: return 1
	for function: Callable in [no_bool, Callable()]:
		var array: Array = [1, 2, 3]
		array.heap_push_custom(0, function)
		expect_equal(array.insert_sorted_custom(0, function), -1, "wrong function: insert_sorted_custom gives -1")
		expect_equal(array, [1, 2, 3], "wrong function: nothing is added")
		expect_equal(array.heap_pop_custom(function), 1, "wrong function: heap_pop_custom gives the first element")
		expect_equal(array.size(), 2, "wrong function: heap_pop_custom removes it")


func _test_function_changes_array() -> void:
	_locked = [1, 3]
	_locked.heap_push_custom(2, _smaller_and_push)
	expect_equal(_locked, [1, 3, 2], "the function cannot add while heap_push_custom compares")
	expect_equal(_locked.heap_pop_custom(_smaller_and_push), 1, "heap_pop_custom gives the smallest")
	expect_equal(_locked, [2, 3], "the function cannot add while heap_pop_custom compares")
	expect_equal(_locked.insert_sorted_custom(4, _smaller_and_push), 2, "insert_sorted_custom gives the place")
	expect_equal(_locked, [2, 3, 4], "the function cannot add while insert_sorted_custom compares")
	expect(not _locked.is_read_only(), "the array can be changed again afterwards")


func _smaller_and_push(a: int, b: int) -> bool:
	_locked.push_back(100)
	return a < b
