extends Node2D
## Minimal example of Measuring Code: a level that loads slowly, the snippets of the wiki guide in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Measuring-Code
## With a window it stays open: M starts and ends a measurement, Esc cancels it, Enter switches between the fast and the slow path search.

const GRASS := Color("5b7a52")
const OUTLINE := Color("32432d")
const ENEMY := Color("a14b4b")
const WALL := Color("3d4652")
const HOUSE := Color("8a6a3c")
const PATH := Color("f3e3a0")
const SLOW := Color("ffd45c")

const FEW_WALLS: Array[Rect2] = [Rect2(180, 120, 40, 150), Rect2(330, 40, 40, 150)]
const MANY_WALLS: Array[Rect2] = [Rect2(150, 110, 36, 170), Rect2(235, 50, 36, 160), Rect2(320, 110, 36, 170), Rect2(405, 60, 36, 150)]
const SHORT_PATH: Array[Vector2] = [Vector2(88, 202), Vector2(160, 90), Vector2(260, 90), Vector2(300, 230), Vector2(390, 230), Vector2(430, 75), Vector2(484, 75)]
const LONG_PATH: Array[Vector2] = [Vector2(90, 202), Vector2(125, 80), Vector2(201, 80), Vector2(213, 245), Vector2(292, 245), Vector2(300, 80), Vector2(372, 80), Vector2(385, 235), Vector2(452, 235), Vector2(461, 119), Vector2(481, 89)]


class Enemy:
	var position := Vector2()

	func _init(at: Vector2) -> void:
		position = at

	func find_path() -> void:
		OS.delay_usec(600)

	func draw_path() -> void:
		OS.delay_usec(2000)


var walls: Array[Rect2] = []
var enemies: Array[Enemy] = []
var key_stopwatch := Stopwatch.new()
var path_stopwatch := Stopwatch.new()

@onready var label: Label = $Overlay/PathTime


func _ready() -> void:
	InputMap.add_action("measure")
	var key := InputEventKey.new()
	key.keycode = KEY_M
	InputMap.action_add_event("measure", key)

	measure_level()
	measure_parts()
	measure_one_call()
	measure_short_code()
	compare_two_ways()

	if DisplayServer.get_name() != "headless":
		return  # The level stays open.
	press(KEY_M)
	await get_tree().process_frame
	await get_tree().process_frame
	press(KEY_M)
	press(KEY_ESCAPE)
	print("After Esc: ", key_stopwatch)
	print("Overlay: ", label.text)
	# 8. Work next to .NET in C#: see Example.cs
	get_tree().quit()


# 1. How long does the level take?
func measure_level() -> void:
	var stopwatch := Stopwatch.start_new()
	build_map()
	place_enemies()
	stopwatch.stop()
	print("Level: ", stopwatch)  # Level: 00:00:00.223400


# 2. Which part is slow?
func measure_parts() -> void:
	var stopwatch := Stopwatch.start_new()
	build_map()
	var map_time := stopwatch.elapsed
	place_enemies()
	var enemy_time := stopwatch.elapsed - map_time
	print("Map: %.1f ms" % map_time.total_milliseconds)        # Map: 182.4 ms
	print("Enemies: %.1f ms" % enemy_time.total_milliseconds)  # Enemies: 41.0 ms


# 3. Measure only one call in a loop
func measure_one_call() -> void:
	var stopwatch := Stopwatch.new()
	for enemy in enemies:
		stopwatch.start()
		enemy.find_path()
		stopwatch.stop()
		enemy.draw_path()  # not measured
	print("All paths: ", stopwatch)


# 4. Measure very short code
func measure_short_code() -> void:
	const RUNS = 10000

	var stopwatch := Stopwatch.start_new()
	for i in RUNS:
		get_damage()
	stopwatch.stop()
	print(stopwatch.elapsed.total_microseconds / float(RUNS), " microseconds per call")


# 5. Compare two ways
func compare_two_ways() -> void:
	var stopwatch := Stopwatch.start_new()
	find_path_old()
	var old_time := stopwatch.elapsed
	stopwatch.restart()
	find_path_new()
	var new_time := stopwatch.elapsed
	if new_time < old_time:
		print("Faster by ", old_time - new_time)


# 6. Measure only when asked
func _unhandled_key_input(event: InputEvent) -> void:
	if event.is_action_pressed("measure"):
		if key_stopwatch.is_running():
			key_stopwatch.stop()
			print("Measured: ", key_stopwatch)
		else:
			key_stopwatch.restart()
	elif event.is_action_pressed("ui_cancel"):
		key_stopwatch.reset()  # stopped, 00:00:00
	elif event.is_action_pressed("ui_accept"):
		walls = MANY_WALLS if walls == FEW_WALLS else FEW_WALLS
		queue_redraw()


# 7. Show it in the game
func _process(_delta: float) -> void:
	path_stopwatch.restart()
	find_paths()
	path_stopwatch.stop()
	label.text = "Path search: %.1f ms" % path_stopwatch.elapsed.total_milliseconds
	# 16 ms is one frame at 60 images per second.
	label.modulate = SLOW if path_stopwatch.elapsed > TimeSpan.from_milliseconds(16) else Color.WHITE


# The level: the waiting times stand for real work.
func build_map() -> void:
	OS.delay_usec(182400)
	walls = FEW_WALLS
	queue_redraw()


func place_enemies() -> void:
	OS.delay_usec(41000)
	enemies = [Enemy.new(Vector2(40, 180)), Enemy.new(Vector2(74, 180)), Enemy.new(Vector2(40, 214)), Enemy.new(Vector2(74, 214))]


func find_paths() -> void:
	OS.delay_usec(2400 if walls == FEW_WALLS else 19700)


func find_path_old() -> void:
	OS.delay_usec(9000)


func find_path_new() -> void:
	OS.delay_usec(2000)


func get_damage() -> int:
	return 3 * 7


# As the player.
func press(keycode: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.pressed = true
	get_viewport().push_input(event)


func _draw() -> void:
	draw_rect(get_viewport_rect(), GRASS)
	var zoom: float = get_viewport_rect().size.x / 560.0
	draw_set_transform(Vector2.ZERO, 0.0, Vector2(zoom, zoom))
	for wall in walls:
		draw_rect(wall, WALL)
	var path := SHORT_PATH if walls == FEW_WALLS else LONG_PATH
	for i in path.size() - 1:
		draw_dashed_line(path[i], path[i + 1], PATH, 4.0, 8.0)
	draw_rect(Rect2(484, 52, 44, 44), HOUSE)
	draw_rect(Rect2(484, 52, 44, 44), OUTLINE, false, 3.0)
	for enemy in enemies:
		draw_circle(enemy.position, 13.0, ENEMY)
		draw_circle(enemy.position, 13.0, OUTLINE, false, 3.0)
