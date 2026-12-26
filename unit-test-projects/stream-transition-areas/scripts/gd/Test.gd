extends FeatureTest
## AudioStreamTransitionArea2D and 3D (#3010), used as in the guide: walking, building by script, neighbours, a place in a place,
## levels that come and go. scripts/cs/Test.cs has the checks that the language can change.
## The songs are silent: the tests check streams, gains and times. The last check finds every error that was not expected.

const PHYSICS_FRAMES := 5

var _log := ErrorLog.new()
var _city := _make_song()
var _rain_song := _make_song()
var _forest := _make_song()
var _tavern := _make_song()


## Keeps the text of every error and warning.
class ErrorLog extends Logger:
	var _lines: PackedStringArray = []
	var _mutex := Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		_lines.append(code if rationale.is_empty() else rationale)
		_mutex.unlock()

	func take() -> String:
		_mutex.lock()
		var text := "\n".join(_lines)
		_lines.clear()
		_mutex.unlock()
		return text


## A scene with three players and a body, 1 m wide. The body stands at a number of meters along the road.
class World extends Node:
	var is_2d: bool
	var music := AudioStreamPlayer.new()
	var rain := AudioStreamPlayer.new()
	var crowd := AudioStreamPlayer.new()
	var body: Node

	func _init(in_2d: bool, rain_song: AudioStream) -> void:
		is_2d = in_2d
		name = "City"
		music.name = "Music"
		rain.name = "Rain"
		rain.stream = rain_song
		rain.autoplay = true
		crowd.name = "Crowd"
		for player: AudioStreamPlayer in [music, rain, crowd]:
			add_child(player)
		body = CharacterBody2D.new() if is_2d else CharacterBody3D.new()
		_add_box(body, 1.0)
		put_body(-50.0)
		add_child(body)

	func add_area(area_name: String, from: float, to: float) -> Node:
		var area: Node = AudioStreamTransitionArea2D.new() if is_2d else AudioStreamTransitionArea3D.new()
		area.name = area_name
		_add_box(area, to - from)
		_place(area, (from + to) / 2.0)
		add_child(area)
		return area

	func put_body(at: float) -> void:
		_place(body, at)

	func _place(node: Node, at: float) -> void:
		if is_2d:
			(node as Node2D).position = Vector2(at * 100.0, 0.0)
		else:
			(node as Node3D).position = Vector3(at, 0.0, 0.0)

	func _add_box(owner_node: Node, width: float) -> void:
		if is_2d:
			var shape := CollisionShape2D.new()
			shape.shape = RectangleShape2D.new()
			shape.shape.size = Vector2(width * 100.0, 400.0)
			owner_node.add_child(shape)
		else:
			var shape := CollisionShape3D.new()
			shape.shape = BoxShape3D.new()
			shape.shape.size = Vector3(width, 4.0, 4.0)
			owner_node.add_child(shape)


func _run_tests() -> void:
	OS.add_logger(_log)
	print("  3D physics: %s" % ProjectSettings.get_setting("physics/3d/physics_engine"))
	for is_2d: bool in [false, true]:
		await _test_gate(is_2d)
		await _test_players(is_2d)
		await _test_neighbours(is_2d)
		await _test_place_inside_place(is_2d)
		await _test_same_frame_order(is_2d)
		await _test_same_stream(is_2d, 2.0)
		await _test_same_stream(is_2d, 0.0)
	await _test_autoload()
	expect_equal(_log.take(), "", "no error that was not expected")
	OS.remove_logger(_log)


# example_gate_check, set_by_script_check, command_by_script_check, several_players_check
func _test_gate(is_2d: bool) -> void:
	var dimension := "2D" if is_2d else "3D"
	var world := _add_world(is_2d)
	var area := world.add_area("CityArea", 0.0, 10.0)
	area.set_enter_change(^"../Music", _city, _make_transition(1.0))
	area.set_enter_fade_out(^"../Rain", _make_transition(2.0))
	area.set_exit_fade_out(^"../Music", _make_transition(0.5))
	area.set_exit_change(^"../Rain", _rain_song, _make_transition(0.5))
	area.set_enter_change(^"../Crowd", _city)
	area.set_enter_command(^"../Crowd", _make_volume(-6.0, 0.5))
	expect_equal(area.enter_change_count, 3, "command_by_script_check: %s, the command replaces the change of its player" % dimension)
	expect_equal(area.get_enter_change_stream(^"../Music"), _city, "set_by_script_check: %s, On Enter reads back its stream" % dimension)
	area.set_enter_command(^"../Crowd", null)
	expect(_log.take().contains("audio command is null"), "command_by_script_check: %s, expected error for no command" % dimension)

	await _walk(world, 5.0)
	expect_equal(world.music.stream, _city, "example_gate_check: %s, the city music starts" % dimension)
	expect(world.rain.is_fading(), "several_players_check: %s, the rain changes in the same frame" % dimension)
	await _wait(1.0)
	expect_equal(world.music.get_fade_gain(), 1.0, "example_gate_check: %s, at full volume after 1 s" % dimension)
	expect(is_equal_approx(world.crowd.volume_db, -6.0), "command_by_script_check: %s, the crowd is at -6 dB" % dimension)
	expect(world.rain.is_playing(), "several_players_check: %s, the rain is not out after 1 s" % dimension)
	await _wait(1.1)
	expect(not world.rain.is_playing(), "several_players_check: %s, the rain is out after 2 s" % dimension)
	await _walk(world, -5.0)
	await _wait(0.6)
	expect(not world.music.is_playing(), "set_by_script_check: %s, no music outside" % dimension)
	expect_equal(world.rain.stream, _rain_song, "set_by_script_check: %s, the rain is back" % dimension)
	expect(world.rain.is_playing(), "set_by_script_check: %s, the rain plays" % dimension)
	world.free()


# all_player_kinds_check
func _test_players(is_2d: bool) -> void:
	var world := _add_world(is_2d)
	var fountain := AudioStreamPlayer2D.new()
	fountain.name = "Fountain"
	world.add_child(fountain)
	var bells := AudioStreamPlayer3D.new()
	bells.name = "Bells"
	world.add_child(bells)
	var area := world.add_area("CityArea", 0.0, 10.0)
	for path: NodePath in [^"../Music", ^"../Fountain", ^"../Bells"]:
		area.set_enter_change(path, _city, _make_transition(0.3))
	await _walk(world, 5.0)
	await _wait(0.5)
	for player: Node in [world.music, fountain, bells]:
		expect_equal(player.stream, _city, "all_player_kinds_check: %s changes" % player.get_class())
		expect(player.is_playing() and player.get_fade_gain() == 1.0, "all_player_kinds_check: %s is at full volume" % player.get_class())
	world.free()


# neighbours_with_gap_check
func _test_neighbours(is_2d: bool) -> void:
	var world := _add_world(is_2d)
	world.add_area("ForestArea", -10.0, 0.0).set_enter_change(^"../Music", _forest, _make_transition(0.2))
	world.add_area("CityArea", 2.0, 12.0).set_enter_change(^"../Music", _city, _make_transition(0.2))
	for step: Array in [[-5.0, _forest, "in the forest"], [1.0, _forest, "in the gap"], [7.0, _city, "in the city"], [1.0, _city, "in the gap again"], [7.0, _city, "after turning around"], [1.0, _city, "on the way back"], [-5.0, _forest, "back in the forest"]]:
		await _walk(world, step[0])
		expect_equal(world.music.stream, step[1], "neighbours_with_gap_check: the right song %s" % step[2])
	world.free()


# place_inside_place_check
func _test_place_inside_place(is_2d: bool) -> void:
	var world := _add_world(is_2d)
	_add_city_with_tavern(world)
	for step: Array in [[2.0, _city, "in the city"], [5.0, _tavern, "in the tavern"], [8.0, _city, "in the city again"]]:
		await _walk(world, step[0])
		expect_equal(world.music.stream, step[1], "place_inside_place_check: the right song %s" % step[2])
		if step[0] == 5.0:
			world.rain.play()
	expect(world.rain.is_playing() and not world.rain.is_fading(), "place_inside_place_check: the city starts nothing meanwhile")
	world.free()


# same_frame_order_check
func _test_same_frame_order(is_2d: bool) -> void:
	var world := _add_world(is_2d)
	_add_city_with_tavern(world)
	world.add_area("ForestArea", 20.0, 30.0).set_enter_change(^"../Music", _forest, _make_transition(0.5))
	await _walk(world, 5.0)
	expect_equal(world.music.stream, _tavern, "same_frame_order_check: a start in the tavern")
	await _walk(world, 25.0)
	await _wait(0.7)
	expect_equal(world.music.stream, _forest, "same_frame_order_check: a teleport into the forest")
	expect_equal(world.music.get_fade_gain(), 1.0, "same_frame_order_check: the forest is at full volume")
	await _walk(world, 5.0)
	expect_equal(world.music.stream, _tavern, "same_frame_order_check: a teleport back")
	world.free()


# same_stream_two_areas_check
func _test_same_stream(is_2d: bool, gap: float) -> void:
	var world := _add_world(is_2d)
	for from: float in [0.0, 10.0 + gap]:
		world.add_area("ForestArea", from, from + 10.0).set_enter_change(^"../Music", _forest, _make_transition(0.2))
	await _walk(world, 5.0)
	await _wait(0.3)
	world.music.seek(60.0)
	for at: float in [10.0 + gap / 2.0, 15.0 + gap]:
		await _walk(world, at)
		expect(world.music.get_playback_position() >= 60.0, "same_stream_two_areas_check: gap %.0f m, the song goes on at 60 s" % gap)
		expect(not world.music.is_fading(), "same_stream_two_areas_check: gap %.0f m, no fade" % gap)
	world.free()


# level_removed_check, autoload_player_check
func _test_autoload() -> void:
	var player: AudioStreamPlayer = get_node("/root/GameMusic")
	var world := World.new(false, _rain_song)
	var area := world.add_area("CityArea", 0.0, 10.0)
	area.set_enter_change(^"/root/GameMusic", _city, _make_transition(0.2))
	area.set_exit_fade_out(^"/root/GameMusic")
	world.put_body(5.0)
	for node: Node in world.find_children("*", "", true, false):
		node.owner = world
	world.set_script(null) # Only the nodes are saved.
	var level := PackedScene.new()
	level.pack(world)
	world.free()

	var first := level.instantiate()
	add_child(first)
	await _physics()
	expect_equal(player.stream, _city, "autoload_player_check: the area of the level changes the autoload")
	await _wait(0.4)
	var playback := player.get_stream_playback()
	first.free()
	await _physics()
	expect(player.is_playing() and not player.is_fading(), "level_removed_check: the music plays on without the level")
	add_child(level.instantiate())
	await _physics()
	expect_equal(player.get_stream_playback(), playback, "autoload_player_check: the song goes on in the level loaded again")
	expect_equal(player.get_fade_gain(), 1.0, "autoload_player_check: it stays at full volume")
	player.stop()


func _add_world(is_2d: bool) -> World:
	var world := World.new(is_2d, _rain_song)
	add_child(world)
	return world


func _add_city_with_tavern(world: World) -> void:
	var city := world.add_area("CityArea", 0.0, 10.0)
	city.set_enter_change(^"../Music", _city, _make_transition(0.2))
	city.set_enter_fade_out(^"../Rain", _make_transition(0.0))
	city.set_exit_fade_out(^"../Music", _make_transition(0.2))
	var tavern := world.add_area("TavernArea", 4.0, 6.0)
	tavern.set_enter_change(^"../Music", _tavern, _make_transition(0.2))
	tavern.set_exit_change(^"../Music", _city, _make_transition(0.2))


func _walk(world: World, to: float) -> void:
	world.put_body(to)
	await _physics()


func _physics() -> void:
	for i in PHYSICS_FRAMES:
		await get_tree().physics_frame


func _wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout


func _make_song() -> AudioStreamWAV:
	var song := AudioStreamWAV.new()
	song.mix_rate = 8000
	var silence := PackedByteArray()
	silence.resize(70 * 8000)
	song.data = silence
	return song


func _make_transition(seconds: float) -> AudioStreamTransition:
	var transition := AudioStreamTransition.new()
	transition.fade_in_duration = seconds
	transition.fade_out_duration = seconds
	return transition


func _make_volume(volume_db: float, seconds: float) -> AudioCommand:
	var command := AudioCommand.new()
	command.command = AudioCommand.COMMAND_SET_VOLUME
	command.volume_db = volume_db
	command.fade_time = seconds
	return command
