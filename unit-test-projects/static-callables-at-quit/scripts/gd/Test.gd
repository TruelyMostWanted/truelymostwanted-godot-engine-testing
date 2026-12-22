extends FeatureTest
## Quits with filled statics. A crash at quit turns the run red. Never empty the statics here.

const StaticHolder = preload("res://scripts/gd/static_holder.gd")


func _run_tests() -> void:
	_test_fill_statics()
	# The quit comes long after the node was freed, and after the fill function let go of its locals.
	await get_tree().create_timer(2.0).timeout


func _test_fill_statics() -> void:
	var kept := _add_filler("Kept")
	var freed := _add_filler("Freed")
	var functions: Array = kept.get_functions()
	StaticHolder.held = functions[0]
	StaticHolder.held_list = functions + freed.get_functions()
	StaticHolder.held_by_name = { "kept": functions[0] }
	StaticHolder.Inner.held = functions[0]

	var results := StaticHolder.held_list.map(func(function: Callable) -> String: return function.call())
	expect_equal(results, [
		"Kept", "Kept!", "Kept", "counter", "Kept", "Kept!", "nothing",
		"Freed", "Freed!", "Freed", "counter", "Freed", "Freed!", "nothing",
	], "every function in the list answers")
	expect_equal(StaticHolder.held.call(), "Kept", "static")
	expect_equal(StaticHolder.held_by_name["kept"].call(), "Kept", "static dictionary")
	expect_equal(StaticHolder.Inner.held.call(), "Kept", "static of an inner class")

	freed.free()
	var orphan: Callable = StaticHolder.held_list[7]
	expect(not is_instance_valid(freed) and not orphan.is_null() and not orphan.is_valid(), "the freed filler node is gone, the static still holds its function")


# load() instead of a constant: only the nodes and their functions may keep the filler script.
func _add_filler(filler_name: String) -> Node:
	var filler: Node = load("res://scripts/gd/static_filler.gd").new()
	filler.name = filler_name
	add_child(filler)
	return filler
