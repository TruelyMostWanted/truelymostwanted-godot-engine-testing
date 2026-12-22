extends Node
## Source of the functions the statics hold. Keep it without static variables: they would hide the crash at quit.

signal used

var _counter := Counter.new()


class Counter:
	var _word := "counter"

	func get_function() -> Callable:
		return func() -> String: return _word


## One function per case of the engine research (#1307).
func get_functions() -> Array:
	var connected := func() -> String: return name
	used.connect(connected)
	return [
		func() -> String: return name,
		(func(suffix: String) -> String: return name + suffix).bind("!"),
		connected,
		_counter.get_function(),
		get_label,
		get_label.bind("!"),
		func() -> String: return "nothing",
	]


func get_label(suffix: String = "") -> String:
	return name + suffix
