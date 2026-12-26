extends SceneTree
## Measurement of Video Commands (REQ-1, REQ-10, REQ-23), the table "Measurement" of #1605. Prints Expected | Measured.
## Needs no scene and no window. Run it from the repository folder:
##   godot --headless --path unit-test-projects/video-commands --script res://scripts/gd/measure_commands.gd
## Exit code 1: a value is outside its limit.

const FILM := "res://resources/film_a.webm"
const FILMS := "res://resources/films.tres"
const CALLS := 41
const MIDDLE := 20
const PLAYERS := 200
const FRAMES := 600

var _failed: bool = false


func _initialize() -> void:
	_measure.call_deferred()


func _measure() -> void:
	print("%s, %s, %s build" % [OS.get_name(), OS.get_processor_name(), "debug" if OS.is_debug_build() else "release"])
	print("| Case | Expected | Measured |")
	print("|---|---|---|")
	await _measure_play_next()
	await _measure_idle()
	await _measure_volume_move()
	quit(1 if _failed else 0)


## The median of many calls: the direct call is the baseline, the command does the same and a check before it.
func _measure_play_next() -> void:
	var player: VideoStreamPlayer = _add_player(FILMS)
	player.play()
	await create_timer(0.3).timeout
	var command := VideoCommand.new()
	command.command = VideoCommand.COMMAND_PLAY_NEXT
	var direct: Array[int] = []
	var executed: Array[int] = []
	for _i: int in CALLS:
		var start: int = Time.get_ticks_usec()
		player.play_next_track()
		direct.append(Time.get_ticks_usec() - start)
		await create_timer(0.05).timeout
		start = Time.get_ticks_usec()
		player.execute(command)
		executed.append(Time.get_ticks_usec() - start)
		await create_timer(0.05).timeout
	direct.sort()
	executed.sort()
	print("| One execute() with \"Play Next\", median of %d | play_next_track(): %d us | %d us |" % [CALLS, direct[MIDDLE], executed[MIDDLE]])
	player.free()


## The length of a frame with many players: never touched, and after a volume move that is over.
func _measure_idle() -> void:
	Engine.max_fps = 0
	OS.low_processor_usage_mode_sleep_usec = 0 # Without a window each frame would sleep 6.9 ms.
	var players: Array[VideoStreamPlayer] = []
	for _i: int in PLAYERS:
		players.append(_add_player(FILM))
	var untouched: float = await _measure_frame()
	var command := VideoCommand.new()
	command.command = VideoCommand.COMMAND_SET_VOLUME
	command.volume_db = -6.0
	command.fade_time = 0.1
	for player: VideoStreamPlayer in players:
		player.execute(command)
	await create_timer(0.5).timeout
	var after: float = await _measure_frame()
	print("| %d players with no command running, length of a frame | never a command: %.4f ms | %.4f ms |" % [PLAYERS, untouched, after])
	for player: VideoStreamPlayer in players:
		player.free()


func _measure_frame() -> float:
	await process_frame
	var start: int = Time.get_ticks_usec()
	for _i: int in FRAMES:
		await process_frame
	return (Time.get_ticks_usec() - start) / 1000.0 / FRAMES


## A frame does not come at exactly 0.5 s: the expected volume is that of the time that really passed.
func _measure_volume_move() -> void:
	var player: VideoStreamPlayer = _add_player(FILM)
	var command := VideoCommand.new()
	command.command = VideoCommand.COMMAND_SET_VOLUME
	command.volume_db = -20.0
	command.fade_time = 1.0
	await process_frame
	player.execute(command)
	var elapsed: float = 0.0
	while elapsed < 0.5:
		# The nodes of this frame run after process_frame, so the move sees this time before the next one.
		elapsed += root.get_process_delta_time()
		await process_frame
	var expected: float = -20.0 * elapsed
	var measured: float = player.volume_db
	if absf(measured - expected) > 0.5:
		_failed = true
	print("| Volume move from 0 dB to -20 dB in 1 s, at %.3f s | %.2f dB, within 0.5 dB | %.2f dB |" % [elapsed, expected, measured])
	player.free()


func _add_player(path: String) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.stream = load(path)
	root.add_child(player)
	return player
