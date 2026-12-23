extends RefCounted
## Statics that stay filled until the game closes. Mentions no other script, so it keeps none of them alive.

static var held: Callable
static var held_list: Array
static var held_by_name: Dictionary
static var csharp_function: Callable


class Inner:
	static var held: Callable
