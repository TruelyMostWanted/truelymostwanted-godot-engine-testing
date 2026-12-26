extends Node
## Runs the tour of a scene to its end and checks what it shows: 5 s, 10 s, 15 s by the forest, 5 s on the way out.
## It only looks at the WorldEnvironment, so it checks both languages: `-- --tour --scene=res://environment-transition-areas/scenes/valley_cs.tscn`.

const EXPECTED: Array[Array] = [["Evening", 5.0], ["Storm night", 10.0], ["Foggy forest", 15.0], ["Clear day", 5.0]]
const LIMIT := 80.0

var _seconds := 0.0
var _started := 0.0
var _look: Environment
var _seen: Array[Array] = []

@onready var _game: Node = (load(_get_scene()) as PackedScene).instantiate()


func _ready() -> void:
	add_child(_game)
	var world: WorldEnvironment = _game.get_node("WorldEnvironment")
	_look = world.environment
	world.transition_finished.connect(func(environment: Environment) -> void:
		_seen.append([environment.get_meta("title"), _seconds - _started]))


func _process(delta: float) -> void:
	_seconds += delta
	var world: WorldEnvironment = _game.get_node("WorldEnvironment")
	if world.environment != _look:
		_look = world.environment
		_started = _seconds
		print("%5.1f s: change to %s" % [_seconds, _look.get_meta("title")])
	var is_over: bool = _seconds > 5.0 and not _game.get_node("Hud/Tour").visible
	if not is_over and _seconds < LIMIT:
		return
	var is_right := is_over and _seen.size() == EXPECTED.size()
	for i: int in mini(_seen.size(), EXPECTED.size()):
		print("  %s in %.2f s" % _seen[i])
		is_right = is_right and _seen[i][0] == EXPECTED[i][0] and absf(_seen[i][1] - EXPECTED[i][1]) < 0.1
	print("%s tour of %s, %.1f s, %d changes" % ["PASS" if is_right else "FAIL", _get_scene(), _seconds, _seen.size()])
	set_process(false)
	get_tree().quit(0 if is_right else 1)


func _get_scene() -> String:
	for argument: String in OS.get_cmdline_user_args():
		if argument.begins_with("--scene="):
			return argument.trim_prefix("--scene=")
	return "res://environment-transition-areas/scenes/valley_gd.tscn"
