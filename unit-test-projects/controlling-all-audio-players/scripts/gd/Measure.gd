extends Node
## Measures finding by name, entering the tree and the frame time with 1,000 players among 10,000 nodes. Run it alone, without a build
## or another Godot next to it, first with an engine without AudioStreamPlayerServer (the baseline), then with the new one.
##
## 1. Finding by name against find_children(): at most 0.2 times. Both in the new engine.
## 2. 1,000 players enter the tree: at most 1.1 times the baseline of the old engine.
## 3. Frame time: the same as in the old engine within the noise. Start the scene from the editor and leave the tab
##    "Audio Players" of the debugger hidden. A run with the tab open shows what it costs while it is visible.
##
## Expected and measured values: the Measurements section of the wiki guide and issue #927.

const ENEMIES: int = 1000 ## Each has 9 children, one of them is a player: 10,000 nodes.
const ROUNDS: int = 50
const FRAMES: int = 2000

# By name, so that the old engine loads the script too.
var _server: Object = Engine.get_singleton(&"AudioStreamPlayerServer") if Engine.has_singleton(&"AudioStreamPlayerServer") else null
var _silence: AudioStreamWAV = _make_silence()
var _level: Node = Node.new()


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build(), ", list of players: ", _server != null, ", debugger: ", EngineDebugger.is_active())
	_level.name = "Level"
	for i: int in ENEMIES:
		_level.add_child(_make_enemy(i))
	add_child(_level)
	_measure_find()
	_measure_enter()
	await _measure_frames()
	get_tree().quit()


## Every tenth enemy has a player "Steps", the others have a player "Voice". They play silence.
func _make_enemy(index: int) -> Node:
	var enemy := Node.new()
	var player := AudioStreamPlayer.new()
	player.name = "Steps" if index % 10 == 0 else "Voice"
	player.stream = _silence
	enemy.add_child(player)
	for i: int in 8:
		var part := Node.new()
		part.name = "Part%d" % i
		enemy.add_child(part)
	return enemy


func _make_silence() -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(44100 * 2)
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	wav.data = data
	wav.loop_mode = AudioStreamWAV.LOOP_FORWARD
	wav.loop_end = 44100
	return wav


func _median(times: Array[int]) -> int:
	times.sort()
	@warning_ignore("integer_division")
	return times[times.size() / 2]


func _find_children() -> int:
	var start: int = Time.get_ticks_usec()
	var found: Array[Node] = _level.find_children("Steps", "", true, false)
	var usec: int = Time.get_ticks_usec() - start
	assert(found.size() == ENEMIES * 0.1)
	return usec


func _find_players() -> int:
	var start: int = Time.get_ticks_usec()
	var found: Array[Node] = _server.find_players("Steps")
	var usec: int = Time.get_ticks_usec() - start
	assert(found.size() == ENEMIES * 0.1)
	return usec


## Both in every round, in turn first.
func _measure_find() -> void:
	var baseline: Array[int] = []
	var players: Array[int] = []
	for i: int in ROUNDS:
		if _server != null and i % 2 == 0:
			players.append(_find_players())
		baseline.append(_find_children())
		if _server != null and i % 2 == 1:
			players.append(_find_players())
	print("1. baseline, find_children(\"Steps\") in 10,000 nodes: median ", _median(baseline), " us")
	if _server != null:
		print("1. find_players(\"Steps\") with 1,000 players: median ", _median(players), " us, ", snappedf(float(_median(players)) / _median(baseline), 0.001), " times (expected at most 0.2)")


## Only players below one node, so that nothing else hides the cost of the list. New ones in every round.
func _measure_enter() -> void:
	var times: Array[int] = []
	for _round: int in ROUNDS:
		var branch := Node.new()
		for _i: int in ENEMIES:
			branch.add_child(AudioStreamPlayer.new())
		var start: int = Time.get_ticks_usec()
		add_child(branch)
		times.append(Time.get_ticks_usec() - start)
		branch.free()
	print("2. 1,000 players enter the tree: median ", _median(times), " us (expected at most 1.1 times the old engine)")


## 100 of the 1,000 players play. Without limits, or every engine shows the same time.
func _measure_frames() -> void:
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	OS.low_processor_usage_mode_sleep_usec = 1 # Headless waits this long in every frame.
	for player: AudioStreamPlayer in _level.find_children("Steps", "", true, false):
		player.play()
	for _i: int in 200:
		await get_tree().process_frame # The start does not count.
	var times: Array[int] = []
	var last: int = Time.get_ticks_usec()
	for _i: int in FRAMES:
		await get_tree().process_frame
		var now: int = Time.get_ticks_usec()
		times.append(now - last)
		last = now
	print("3. frame time over ", FRAMES, " frames: median ", _median(times), " us (expected the same as the old engine)")
