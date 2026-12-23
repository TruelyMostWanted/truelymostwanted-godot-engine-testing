extends FeatureTest
## Full API test of the queue, stack, priority and sorted insert methods of Array, typed and untyped.
## The error cases check that the array stays as it is; the error texts are checked by the unit tests of the engine.
## Then BattleQueue of the GDExtension in native/ (build steps: native/README.md).

var _locked: Array = []
var _refused: int = 0


func _run_tests() -> void:
	_test_queue()
	_test_both_ends()
	_test_peek()
	_test_stack()
	_test_heap()
	_test_heap_with_number_in_front()
	_test_heap_custom()
	_test_insert_sorted()
	_test_sorted_array_is_heap()
	_test_empty()
	_test_read_only()
	_test_wrong_type()
	_test_cannot_compare()
	_test_no_heap()
	_test_wrong_function()
	_test_function_changes_array()
	_test_function_locks_array()
	_test_battle_queue()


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


func _test_both_ends() -> void:
	var line: Array = [2]
	line.add_back(3)
	line.push(4)
	line.enqueue(5)
	line.add_front(1)
	expect_equal(line, [1, 2, 3, 4, 5], "untyped: add_back, push and enqueue add at the end, add_front at the front")
	expect_equal(line.remove_front(), 1, "untyped: remove_front gives the first one")
	expect_equal(line.dequeue(), 2, "untyped: dequeue gives the first one as well")
	expect_equal(line.remove_back(), 5, "untyped: remove_back gives the last one")
	expect_equal(line.pop(), 4, "untyped: pop gives the last one as well")
	expect_equal(line, [3], "untyped: both ends are taken away")

	var typed: Array[int] = [2]
	typed.add_back(3)
	typed.push(4)
	typed.enqueue(5)
	typed.add_front(1)
	expect_equal(typed, [1, 2, 3, 4, 5], "typed: add_back, push and enqueue add at the end, add_front at the front")
	expect_equal(typed.remove_front(), 1, "typed: remove_front gives the first one")
	expect_equal(typed.dequeue(), 2, "typed: dequeue gives the first one as well")
	expect_equal(typed.remove_back(), 5, "typed: remove_back gives the last one")
	expect_equal(typed.pop(), 4, "typed: pop gives the last one as well")
	expect_equal(typed, [3], "typed: both ends are taken away")


func _test_peek() -> void:
	var line: Array = [1, 2, 3]
	var typed: Array[int] = [1, 2, 3]
	expect_equal(line.peek_front(), 1, "untyped: peek_front gives the first one")
	expect_equal(line.peek_back(), 3, "untyped: peek_back gives the last one")
	expect_equal(typed.peek_front(), 1, "typed: peek_front gives the first one")
	expect_equal(typed.peek_back(), 3, "typed: peek_back gives the last one")
	expect_equal(line, [1, 2, 3], "untyped: peek_front and peek_back remove nothing")
	expect_equal(typed, [1, 2, 3], "typed: peek_front and peek_back remove nothing")


## The stack of the wiki guide, section "Other names for both ends".
func _test_stack() -> void:
	var undo: Array[String] = []
	undo.push("walk")
	undo.push("attack")
	expect_equal(undo.pop(), "attack", "stack: the last one in is the first one out")
	expect_equal(undo.peek_back(), "walk", "stack: peek_back shows the next one")


func _test_heap() -> void:
	var heap: Array = []
	var typed: Array[int] = []
	for number: int in [5, 1, 4, 1, 3]:
		heap.enqueue_by_priority(number)
		typed.enqueue_by_priority(number)
	expect_equal(heap.peek_by_priority(), 1, "untyped: peek_by_priority gives the smallest")
	expect_equal(typed.peek_by_priority(), 1, "typed: peek_by_priority gives the smallest")
	expect_equal(heap.size(), 5, "peek_by_priority removes nothing")
	var from_heap: Array = []
	var from_typed: Array = []
	while not heap.is_empty():
		from_heap.append(heap.dequeue_by_priority())
		from_typed.append(typed.dequeue_by_priority())
	expect_equal(from_heap, [1, 1, 3, 4, 5], "untyped: dequeue_by_priority gives the smallest first")
	expect_equal(from_typed, [1, 1, 3, 4, 5], "typed: dequeue_by_priority gives the smallest first")


func _test_heap_with_number_in_front() -> void:
	var orc: RefCounted = RefCounted.new()
	var goblin: RefCounted = RefCounted.new()
	var turns: Array[Array] = []
	turns.enqueue_by_priority([15, orc])
	turns.enqueue_by_priority([12, goblin])
	turns.enqueue_by_priority([15, goblin])
	expect_equal(turns.dequeue_by_priority(), [12, goblin], "[12, unit] comes before [15, unit]")
	expect_equal(turns.dequeue_by_priority()[0], 15, "equal numbers both come out")
	expect_equal(turns.dequeue_by_priority()[0], 15, "equal numbers both come out")


func _test_heap_custom() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var heap: Array = []
	var typed: Array[int] = []
	for number: int in [3, 7, 5]:
		heap.enqueue_by_priority_custom(number, larger)
		typed.enqueue_by_priority_custom(number, larger)
	expect_equal(heap.dequeue_by_priority_custom(larger), 7, "untyped: the largest first")
	expect_equal(typed.dequeue_by_priority_custom(larger), 7, "typed: the largest first")
	expect_equal(heap.dequeue_by_priority_custom(larger), 5, "untyped: then the next one")
	expect_equal(typed.dequeue_by_priority_custom(larger), 5, "typed: then the next one")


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
	numbers.enqueue_by_priority(2)
	expect_equal(numbers.dequeue_by_priority(), 1, "a sorted array works as a heap")


func _test_empty() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var typed: Array[int] = []
	expect_equal([].dequeue(), null, "untyped: dequeue on empty gives null")
	expect_equal([].dequeue_by_priority(), null, "untyped: dequeue_by_priority on empty gives null")
	expect_equal([].dequeue_by_priority_custom(larger), null, "untyped: dequeue_by_priority_custom on empty gives null")
	expect_equal([].peek_by_priority(), null, "untyped: peek_by_priority on empty gives null")
	expect_equal([].remove_front(), null, "untyped: remove_front on empty gives null")
	expect_equal([].remove_back(), null, "untyped: remove_back on empty gives null")
	expect_equal([].pop(), null, "untyped: pop on empty gives null")
	expect_equal([].peek_front(), null, "untyped: peek_front on empty gives null")
	expect_equal([].peek_back(), null, "untyped: peek_back on empty gives null")
	expect_equal(typed.dequeue(), null, "typed: dequeue on empty gives null")
	expect_equal(typed.remove_front(), null, "typed: remove_front on empty gives null")
	expect_equal(typed.remove_back(), null, "typed: remove_back on empty gives null")
	expect_equal(typed.pop(), null, "typed: pop on empty gives null")
	expect_equal(typed.peek_front(), null, "typed: peek_front on empty gives null")
	expect_equal(typed.peek_back(), null, "typed: peek_back on empty gives null")
	expect_equal(typed.dequeue_by_priority(), null, "typed: dequeue_by_priority on empty gives null")
	expect_equal(typed.peek_by_priority(), null, "typed: peek_by_priority on empty gives null")


func _test_read_only() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var array: Array = [1, 2, 3]
	array.make_read_only()
	_quietly(func() -> void: array.enqueue(4))
	_quietly(func() -> void: array.add_back(4))
	_quietly(func() -> void: array.add_front(0))
	_quietly(func() -> void: array.push(4))
	_quietly(func() -> void: array.enqueue_by_priority(0))
	_quietly(func() -> void: array.enqueue_by_priority_custom(9, larger))
	expect_equal(_quietly(func() -> Variant: return array.dequeue()), null, "read-only: dequeue gives null")
	expect_equal(_quietly(func() -> Variant: return array.remove_front()), null, "read-only: remove_front gives null")
	expect_equal(_quietly(func() -> Variant: return array.remove_back()), null, "read-only: remove_back gives null")
	expect_equal(_quietly(func() -> Variant: return array.pop()), null, "read-only: pop gives null")
	expect_equal(_quietly(func() -> Variant: return array.dequeue_by_priority()), null, "read-only: dequeue_by_priority gives null")
	expect_equal(_quietly(func() -> Variant: return array.dequeue_by_priority_custom(larger)), null, "read-only: dequeue_by_priority_custom gives null")
	expect_equal(_quietly(func() -> int: return array.insert_sorted(2)), -1, "read-only: insert_sorted gives -1")
	expect_equal(_quietly(func() -> int: return array.insert_sorted_custom(2, larger)), -1, "read-only: insert_sorted_custom gives -1")
	expect_equal(array.peek_by_priority(), 1, "read-only: peek_by_priority works")
	expect_equal(array.peek_front(), 1, "read-only: peek_front works")
	expect_equal(array.peek_back(), 3, "read-only: peek_back works")
	expect_equal(array, [1, 2, 3], "read-only: the array stays as it is")


func _test_wrong_type() -> void:
	var larger: Callable = func(a: int, b: int) -> bool: return a > b
	var numbers: Array[int] = [1, 2, 3]
	# Without a static type, so that the check happens while the game runs.
	var wrong: Variant = "Orc"
	_quietly(func() -> void: numbers.enqueue(wrong))
	_quietly(func() -> void: numbers.add_back(wrong))
	_quietly(func() -> void: numbers.add_front(wrong))
	_quietly(func() -> void: numbers.push(wrong))
	_quietly(func() -> void: numbers.enqueue_by_priority(wrong))
	_quietly(func() -> void: numbers.enqueue_by_priority_custom(wrong, larger))
	expect_equal(_quietly(func() -> int: return numbers.insert_sorted(wrong)), -1, "wrong type: insert_sorted gives -1")
	expect_equal(_quietly(func() -> int: return numbers.insert_sorted_custom(wrong, larger)), -1, "wrong type: insert_sorted_custom gives -1")
	expect_equal(numbers, [1, 2, 3], "wrong type: the array stays as it is")


func _test_cannot_compare() -> void:
	var units: Array[RefCounted] = []
	units.enqueue_by_priority(RefCounted.new())
	expect_equal(units.size(), 1, "the first unit is always added")
	_quietly(func() -> void: units.enqueue_by_priority(RefCounted.new()))
	expect_equal(units.size(), 1, "the second unit without a number is not added")
	expect_equal(_quietly(func() -> int: return units.insert_sorted(RefCounted.new())), -1, "insert_sorted of a unit gives -1")
	var others: Array = [RefCounted.new(), RefCounted.new(), RefCounted.new()]
	var taken: int = 0
	while not others.is_empty():
		_quietly(func() -> Variant: return others.dequeue_by_priority())
		taken += 1
	expect_equal(taken, 3, "a loop over units without a number ends")


func _test_no_heap() -> void:
	var numbers: Array = [5, 1, 3]
	expect_equal(_quietly(func() -> Variant: return numbers.dequeue_by_priority()), 5, "no heap: dequeue_by_priority gives the first element")
	expect_equal(numbers.size(), 2, "no heap: dequeue_by_priority removes it")


func _test_wrong_function() -> void:
	var no_bool: Callable = func(_a: int, _b: int) -> int: return 1
	for function: Callable in [no_bool, Callable()]:
		var array: Array = [1, 2, 3]
		_quietly(func() -> void: array.enqueue_by_priority_custom(0, function))
		expect_equal(_quietly(func() -> int: return array.insert_sorted_custom(0, function)), -1, "wrong function: insert_sorted_custom gives -1")
		expect_equal(array, [1, 2, 3], "wrong function: nothing is added")
		expect_equal(_quietly(func() -> Variant: return array.dequeue_by_priority_custom(function)), 1, "wrong function: dequeue_by_priority_custom gives the first element")
		expect_equal(array.size(), 2, "wrong function: dequeue_by_priority_custom removes it")

	# With nothing to compare: a function that cannot be called is an error all the same.
	for function: Callable in [Callable(), Callable(self, &"_missing_method")]:
		var empty: Array = []
		_quietly(func() -> void: empty.enqueue_by_priority_custom(7, function))
		expect_equal(empty, [], "no function, empty array: enqueue_by_priority_custom adds nothing")
		expect_equal(_quietly(func() -> int: return empty.insert_sorted_custom(7, function)), -1, "no function, empty array: insert_sorted_custom gives -1")
		expect_equal(empty, [], "no function, empty array: insert_sorted_custom adds nothing")
		var single: Array = [7]
		expect_equal(_quietly(func() -> Variant: return single.dequeue_by_priority_custom(function)), 7, "no function, one element: dequeue_by_priority_custom gives it")
		expect_equal(single, [], "no function, one element: dequeue_by_priority_custom removes it")


func _test_function_changes_array() -> void:
	_locked = [1, 3]
	_refused = 0
	_locked.enqueue_by_priority_custom(2, _smaller_and_push)
	_expect_refused("enqueue_by_priority_custom")
	expect_equal(_locked, [1, 3, 2], "the function cannot add while enqueue_by_priority_custom compares")
	_refused = 0
	expect_equal(_locked.dequeue_by_priority_custom(_smaller_and_push), 1, "dequeue_by_priority_custom gives the smallest")
	_expect_refused("dequeue_by_priority_custom")
	expect_equal(_locked, [2, 3], "the function cannot add while dequeue_by_priority_custom compares")
	_refused = 0
	expect_equal(_locked.insert_sorted_custom(4, _smaller_and_push), 2, "insert_sorted_custom gives the place")
	_expect_refused("insert_sorted_custom")
	expect_equal(_locked, [2, 3, 4], "the function cannot add while insert_sorted_custom compares")
	expect(not _locked.is_read_only(), "the array can be changed again afterwards")

	var typed: Array[int] = [1, 3]
	_locked = typed
	_refused = 0
	_locked.enqueue_by_priority_custom(2, _smaller_and_push)
	_expect_refused("typed: enqueue_by_priority_custom")
	expect_equal(_locked, [1, 3, 2], "typed: the function cannot add while enqueue_by_priority_custom compares")
	_refused = 0
	expect_equal(_locked.dequeue_by_priority_custom(_smaller_and_push), 1, "typed: dequeue_by_priority_custom gives the smallest")
	_expect_refused("typed: dequeue_by_priority_custom")
	expect_equal(_locked, [2, 3], "typed: the function cannot add while dequeue_by_priority_custom compares")
	_refused = 0
	expect_equal(_locked.insert_sorted_custom(4, _smaller_and_push), 2, "typed: insert_sorted_custom gives the place")
	_expect_refused("typed: insert_sorted_custom")
	expect_equal(_locked, [2, 3, 4], "typed: the function cannot add while insert_sorted_custom compares")
	expect(not _locked.is_read_only(), "typed: the array can be changed again afterwards")


func _test_function_locks_array() -> void:
	_locked = [1, 3]
	_locked.enqueue_by_priority_custom(2, _smaller_and_lock)
	expect_equal(_locked, [1, 3, 2], "the function cannot lock while enqueue_by_priority_custom compares")
	expect_equal(_locked.dequeue_by_priority_custom(_smaller_and_lock), 1, "dequeue_by_priority_custom gives the smallest although the function tries to lock")
	expect_equal(_locked.insert_sorted_custom(4, _smaller_and_lock), 2, "insert_sorted_custom gives the place although the function tries to lock")
	expect(not _locked.is_read_only(), "the array is not locked afterwards")


## The class is named as text only, so that this file parses without the extension.
## Skipped only if the extension is not built: a built one that does not load fails.
func _test_battle_queue() -> void:
	# build.ps1 writes this file last, only after the library was built.
	if not FileAccess.file_exists("res://native/array_queues_and_heaps.gdextension"):
		print("  SKIP  BattleQueue (GDExtension not built, see native/README.md)")
		return
	if not expect(ClassDB.class_exists(&"BattleQueue"), "BattleQueue: the built GDExtension is loaded and registers the class"):
		return
	var queue: RefCounted = ClassDB.instantiate(&"BattleQueue")
	queue.add_to_gate("Troll")
	queue.add_to_gate("Goblin")
	queue.add_to_gate("Orc")
	expect_equal(queue.let_one_in(), "Troll", "BattleQueue: the first one comes in first")
	expect_equal(queue.let_one_in(), "Goblin", "BattleQueue: then the second one")
	expect_equal(queue.let_one_in(), "Orc", "BattleQueue: then the third one")
	expect_equal(queue.let_one_in(), "", "BattleQueue: nobody waits")

	var attacks: Array = []
	# Without units, this call must not crash or print an error.
	queue.next_turn()
	# The times never become equal, because equal ones would compare the units.
	queue.add_unit(Unit.new("Orc", 10, attacks), 4)
	queue.add_unit(Unit.new("Troll", 10, attacks), 8)
	queue.add_unit(Unit.new("Goblin", 2, attacks), 1)
	for turn: int in 6:
		queue.next_turn()
	expect_equal(attacks, ["Goblin", "Goblin", "Orc", "Goblin", "Goblin", "Troll"], "BattleQueue: the smallest time first, a fast unit acts twice before a slow one")


## Tries to add to the array that is compared, which is read-only meanwhile: a refused add leaves the size.
func _smaller_and_push(a: int, b: int) -> bool:
	var size: int = _locked.size()
	_quietly(func() -> void: _locked.push_back(100))
	if _locked.size() == size:
		_refused += 1
	return a < b


## Tries to lock the array that is compared.
func _smaller_and_lock(a: int, b: int) -> bool:
	_quietly(func() -> void: _locked.make_read_only())
	return a < b


func _expect_refused(method: String) -> void:
	expect(_refused > 0, "%s: the function could not add" % method)


## For a call that reports an error on purpose. FAIL lines are errors too, so they are on again right after it.
func _quietly(action: Callable) -> Variant:
	Engine.print_error_messages = false
	var result: Variant = action.call()
	Engine.print_error_messages = true
	return result


## A unit as BattleQueue needs it: delay and attack(), which writes its name into the shared list.
class Unit extends RefCounted:
	var delay: int
	var _name: String
	var _attacks: Array

	func _init(unit_name: String, unit_delay: int, attacks: Array) -> void:
		_name = unit_name
		delay = unit_delay
		_attacks = attacks

	func attack() -> void:
		_attacks.append(_name)
