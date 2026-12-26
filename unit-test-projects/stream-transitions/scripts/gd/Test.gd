extends FeatureTest
## Changes between streams (#952): AudioStreamTransition, AudioStreamTransitionRule, AudioStreamTransitions, transition_to()
## and transitions of the three players, playlists and the project setting. Same tests as scripts/cs/Test.cs.
## The songs are silent: the tests check state, gains, signals and times, not sound.
## Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.
## Engine.print_error_messages stays on: without it the logger gets no errors.

const LIST_SETTING := "audio/transitions/default_list"
const GAME := "user://stream_transitions_game_gd"
## A linear fade of n seconds has the gain time / n. After this time the gain says which transition runs.
const LOOK_AFTER := 0.4

var _log: ErrorLog = ErrorLog.new()
var _time: float = 0.0
var _saved: Array[String] = []


## Keeps the text of every error and warning.
class ErrorLog extends Logger:
	var _lines: Array[String] = []
	var _mutex: Mutex = Mutex.new()

	func _log_error(_function: String, _file: String, _line: int, code: String, rationale: String, _editor_notify: bool, _error_type: int, _script_backtraces: Array[ScriptBacktrace]) -> void:
		_mutex.lock()
		_lines.append(code if rationale.is_empty() else rationale)
		_mutex.unlock()

	func take() -> String:
		_mutex.lock()
		var text: String = "\n".join(_lines)
		_lines.clear()
		_mutex.unlock()
		return text


## Writes down what the signals of one player say.
class Watch extends RefCounted:
	var player: Variant
	var streams: Array[AudioStream] = []
	var gains: Array[float] = []
	var faded: int = 0
	var finished: int = 0
	var playing_changes: int = 0
	var tracks: Array[int] = []
	var track_times: Array[float] = []
	var track_positions: Array[float] = []

	func _init(watched: Variant) -> void:
		player = watched
		player.stream_changed.connect(_on_stream_changed)
		player.fade_finished.connect(func() -> void: faded += 1)
		player.finished.connect(func() -> void: finished += 1)
		player.playing_changed.connect(func(_playing: bool) -> void: playing_changes += 1)
		player.track_changed.connect(_on_track_changed)

	func _on_stream_changed(stream: AudioStream) -> void:
		streams.append(stream)
		gains.append(player.get_fade_gain())

	func _on_track_changed(index: int, _stream: AudioStream) -> void:
		tracks.append(index)
		track_times.append(Time.get_ticks_msec() / 1000.0)
		track_positions.append(player.get_track_position())

	## Seconds from the start of one track to the start of the next one.
	func track_gap(number: int) -> float:
		return track_times[number + 1] - track_times[number] if number + 1 < track_times.size() else -1.0


func _process(delta: float) -> void:
	_time += delta


func _run_tests() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS # Goes on while a test pauses the game.
	OS.add_logger(_log)
	_test_transition_file()
	_test_closest_rule()
	_test_edit_list()
	_test_songs_by_path()
	_test_whole_api()
	await _test_one_line()
	await _test_cut()
	await _test_crossfade()
	await _test_without_a_transition()
	await _test_fade_out_in()
	await _test_same_stream()
	await _test_third_stream()
	await _test_turned_around()
	await _test_pause()
	await _test_other_calls()
	await _test_old_stream_ends_early()
	await _test_nothing_plays()
	await _test_players_at_a_place()
	await _test_wrong_values()
	await _test_order_of_the_lists()
	await _test_project_list()
	await _test_broken_project_list()
	await _test_playlists()
	_test_export()
	expect_equal(_log.take(), "", "no other error or warning")
	OS.remove_logger(_log)
	for path: String in _saved:
		DirAccess.remove_absolute(path)


# REQ-1, REQ-5
func _test_transition_file() -> void:
	var transition := AudioStreamTransition.new()
	expect_equal(transition.mode, AudioStreamTransition.MODE_CROSSFADE, "a new transition is a crossfade")
	expect_equal(transition.curve, AudioMixerServer.FADE_CURVE_EQUAL_POWER, "with equal power")
	expect_equal([transition.fade_out_duration, transition.fade_in_duration], [1.0, 1.0], "and 1 second for each fade")
	expect_equal(AudioStreamTransition.MODE_MAX, 3, "there are 3 modes")
	transition.mode = AudioStreamTransition.MODE_FADE_OUT_IN
	transition.curve = AudioMixerServer.FADE_CURVE_LINEAR
	transition.fade_out_duration = 1.5
	transition.fade_in_duration = 0.0
	var saved: AudioStreamTransition = ResourceLoader.load(_save(transition, "transition"), "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(saved.mode, AudioStreamTransition.MODE_FADE_OUT_IN, "REQ-1: the file keeps the mode")
	expect_equal(saved.curve, AudioMixerServer.FADE_CURVE_LINEAR, "REQ-1: the file keeps the curve")
	expect_equal([saved.fade_out_duration, saved.fade_in_duration], [1.5, 0.0], "REQ-5: the file keeps two times, 0 is allowed")


# REQ-29, REQ-30
func _test_closest_rule() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var fight: AudioStreamWAV = _song("fight")
	var boss: AudioStreamWAV = _song("boss")
	var list := AudioStreamTransitions.new()
	expect(list.find_rule(calm, fight) == null, "an empty list finds nothing")
	var to_fight: AudioStreamTransitionRule = _rule("", "fight", 1.0)
	var from_calm: AudioStreamTransitionRule = _rule("calm", "", 1.0)
	var both: AudioStreamTransitionRule = _rule("calm", "fight", 1.0)
	var without_transition := AudioStreamTransitionRule.new()
	without_transition.from_path = calm.resource_path
	without_transition.to_path = fight.resource_path
	list.rules = [without_transition, _rule("", "", 1.0), to_fight, from_calm, both, _rule("calm", "fight", 2.0)]
	expect(list.find_rule(calm, fight) == both, "REQ-29: the rule for both songs is the closest, the upper one of two")
	expect(list.find_rule(calm, boss) == from_calm, "REQ-30: an empty right side fits any song")
	expect(list.find_rule(boss, fight) == to_fight, "REQ-30: an empty left side fits any song")
	list.remove_rule(5)
	list.remove_rule(4)
	expect(list.find_rule(calm, fight) == from_calm, "REQ-29: the old song counts more than the new one")
	expect(list.find_rule(boss, calm) == null, "REQ-30: a rule with two empty sides or without a transition is skipped")
	expect(list.find_rule(null, fight) == to_fight, "no stream fits only an empty side")
	expect(list.find_rule(_silence(1.0), fight) == to_fight, "a stream without a file fits only an empty side")


func _test_edit_list() -> void:
	var list := AudioStreamTransitions.new()
	expect(list.rules.is_empty() and list.default_transition == null, "a new list is empty")
	var first: AudioStreamTransitionRule = _rule("calm", "fight", 1.0)
	var second: AudioStreamTransitionRule = _rule("fight", "calm", 1.0)
	list.add_rule(first)
	list.add_rule(second)
	expect_equal(list.rules, [first, second], "add_rule adds at the end")
	list.rules.append(first)
	expect_equal(list.rules.size(), 2, "rules is a copy")
	list.remove_rule(0)
	expect_equal(list.rules, [second], "remove_rule removes one rule")


# REQ-21
func _test_whole_api() -> void:
	var transition := AudioStreamTransition.new()
	transition.mode = AudioStreamTransition.MODE_CUT
	transition.curve = AudioMixerServer.FADE_CURVE_LINEAR
	transition.fade_out_duration = 0.25
	transition.fade_in_duration = 0.5
	expect_equal([transition.mode, transition.curve, transition.fade_out_duration, transition.fade_in_duration], [AudioStreamTransition.MODE_CUT, AudioMixerServer.FADE_CURVE_LINEAR, 0.25, 0.5], "REQ-21: every property of AudioStreamTransition")
	var rule := AudioStreamTransitionRule.new()
	rule.from_path = _song_path("calm")
	rule.to_path = _song_path("fight")
	rule.transition = transition
	expect_equal([rule.from_path, rule.to_path, rule.transition], [_song_path("calm"), _song_path("fight"), transition], "REQ-21: every property of AudioStreamTransitionRule")
	var list := AudioStreamTransitions.new()
	list.default_transition = transition
	list.rules = [rule]
	list.add_rule(_rule("fight", "calm", 1.0))
	list.remove_rule(1)
	expect_equal([list.default_transition, list.rules, list.find_rule(_song("calm"), _song("fight"))], [transition, [rule], rule], "REQ-21: every property and method of AudioStreamTransitions")
	var fight: AudioStreamWAV = _song("fight")
	var players: Array = [AudioStreamPlayer.new(), AudioStreamPlayer2D.new(), AudioStreamPlayer3D.new()]
	for player: Variant in players:
		add_child(player)
		player.transitions = list
		player.transition_to(fight, transition)
		expect(player.transitions == list and player.stream == fight, "REQ-21: transitions and transition_to() of %s" % player.get_class())
		player.queue_free()


# REQ-6
func _test_one_line() -> void:
	var fight: AudioStreamWAV = _song("fight")
	var player: AudioStreamPlayer = _add_player(_song("calm"))
	var watch := Watch.new(player)
	var frame: int = Engine.get_process_frames()
	player.transition_to(fight, _transition(AudioStreamTransition.MODE_CROSSFADE, 0.3, 0.3))
	expect(player.is_fading() and Engine.get_process_frames() == frame, "REQ-6: one line starts the change, the script goes on in the same frame")
	await _wait_until(func() -> bool: return watch.faded > 0)
	expect(player.stream == fight and player.get_fade_gain() == 1.0, "REQ-6: the change ends without another line")
	player.queue_free()


# REQ-31
func _test_songs_by_path() -> void:
	var song_path: String = _save(_silence(0.1), "song", "res")
	var list := AudioStreamTransitions.new()
	var rule: AudioStreamTransitionRule = _rule("", "", 1.0)
	rule.from_path = song_path
	list.add_rule(rule)
	var saved: AudioStreamTransitions = ResourceLoader.load(_save(list, "songs"), "", ResourceLoader.CACHE_MODE_IGNORE)
	expect_equal(saved.rules[0].from_path, song_path, "the file of the list keeps the path of the song")
	expect(not ResourceLoader.has_cached(song_path), "REQ-31: opening the list loads no music")

	var id: int = ResourceUID.create_id()
	ResourceUID.add_id(id, "res://music/before.wav")
	rule.from_path = ResourceUID.id_to_text(id)
	expect(list.find_rule(_song("before"), null) == rule, "a rule fits by uid://")
	ResourceUID.set_id(id, "res://music/moved/after.wav")
	expect(list.find_rule(_song("moved/after"), null) == rule, "REQ-31: a song in another folder is still found")
	ResourceUID.remove_id(id)


# REQ-2, REQ-6, REQ-16
func _test_cut() -> void:
	var player: AudioStreamPlayer = _add_player(_song("calm"))
	var watch := Watch.new(player)
	var fight: AudioStreamWAV = _song("fight")
	var cut := AudioStreamTransition.new()
	cut.mode = AudioStreamTransition.MODE_CUT
	player.transition_to(fight, cut)
	expect(player.stream == fight and player.is_playing(), "REQ-2: a cut starts the new stream at once")
	expect_equal(player.get_fade_gain(), 1.0, "REQ-2: at full volume")
	expect_equal(watch.streams, [fight], "REQ-16: stream_changed comes when the new stream starts")
	await _wait_until(func() -> bool: return watch.faded > 0)
	expect_equal(watch.faded, 1, "REQ-16: fade_finished comes once")
	expect(not player.is_fading(), "REQ-2: nothing of the old stream is left")
	player.queue_free()


# REQ-3, REQ-6, REQ-16
func _test_crossfade() -> void:
	var player: AudioStreamPlayer = _add_player(_song("calm"))
	var watch := Watch.new(player)
	var fight: AudioStreamWAV = _song("fight")
	player.transition_to(fight, _transition(AudioStreamTransition.MODE_CROSSFADE, 0.5, 0.5))
	expect(player.stream == fight and player.is_playing(), "REQ-3: a crossfade starts the new stream at once")
	expect_equal(player.get_fade_gain(), 0.0, "REQ-3: silent")
	expect(player.is_fading(), "is_fading is true during the change")
	var last: float = 0.0
	var rising: bool = true
	while watch.faded == 0 and player.is_fading():
		await get_tree().process_frame
		rising = rising and player.get_fade_gain() >= last
		last = player.get_fade_gain()
	expect(rising, "REQ-3: the new stream gets loud")
	expect_equal(player.get_fade_gain(), 1.0, "REQ-3: until full volume")
	expect_equal(watch.streams, [fight], "REQ-16: stream_changed comes once")
	await _wait_until(func() -> bool: return not player.is_fading())
	expect_equal(watch.faded, 1, "REQ-16: fade_finished comes once, at full volume")
	player.queue_free()


# REQ-7
func _test_without_a_transition() -> void:
	var player: AudioStreamPlayer = _add_player(_song("calm"))
	var watch := Watch.new(player)
	var fight: AudioStreamWAV = _song("fight")
	var start: float = _time
	player.transition_to(fight)
	expect(player.stream == fight, "REQ-7: without a transition the new stream starts at once")
	expect_equal(player.get_fade_gain(), 0.0, "REQ-7: as a crossfade")
	await _wait_until(func() -> bool: return watch.faded > 0)
	var seconds: float = _time - start
	expect(seconds > 0.8 and seconds < 1.4, "REQ-7: of one second (measured %.2f)" % seconds)
	player.queue_free()


# REQ-4, REQ-5, REQ-16, REQ-25
func _test_fade_out_in() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var fight: AudioStreamWAV = _song("fight")
	var player: AudioStreamPlayer = _add_player(calm)
	var watch := Watch.new(player)
	player.transition_to(fight, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 0.5, 0.5))
	expect(player.stream == calm, "REQ-4: the old stream plays on until it is silent")
	expect(watch.streams.is_empty(), "REQ-16: no stream_changed yet")
	var last: float = 1.0
	var falling: bool = true
	var always_playing: bool = true
	while watch.streams.is_empty() and player.is_fading():
		await get_tree().process_frame
		always_playing = always_playing and player.is_playing()
		if player.stream == calm:
			falling = falling and player.get_fade_gain() <= last
			last = player.get_fade_gain()
	expect(falling and last < 0.8, "REQ-4: the old stream gets quiet first")
	expect_equal(watch.streams, [fight], "REQ-16: stream_changed comes when the new stream starts")
	expect_equal(watch.gains, [0.0], "REQ-4: the new stream starts silent")
	while watch.faded == 0 and player.is_fading():
		await get_tree().process_frame
		always_playing = always_playing and player.is_playing()
	expect(always_playing, "REQ-25: the player plays during the whole change")
	expect_equal([watch.playing_changes, watch.finished], [0, 0], "REQ-25: no playing_changed and no finished")
	expect_equal(watch.faded, 1, "REQ-16: fade_finished comes once, not for the silence")
	player.transition_to(calm, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 0.2, 0.0))
	await _wait_until(func() -> bool: return player.stream == calm)
	expect_equal(watch.gains, [0.0, 1.0], "REQ-5: with a fade in of 0 the first hit has full volume")
	player.queue_free()


# REQ-9
func _test_same_stream() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var fight: AudioStreamWAV = _song("fight")
	var player: AudioStreamPlayer = _add_player(calm)
	var watch := Watch.new(player)
	var playback: AudioStreamPlayback = player.get_stream_playback()
	player.transition_to(calm)
	expect(not player.is_fading() and player.get_stream_playback() == playback, "REQ-9: the same stream goes on")
	player.transition_to(fight)
	playback = player.get_stream_playback()
	await _wait(0.2)
	var gain: float = player.get_fade_gain()
	player.transition_to(fight)
	expect(player.get_stream_playback() == playback, "REQ-9: asked for twice, the new stream does not start twice")
	expect_equal(player.get_fade_gain(), gain, "REQ-9: and keeps its volume")
	expect_equal(watch.streams, [fight], "REQ-9: stream_changed comes once")
	player.queue_free()


# REQ-10
func _test_third_stream() -> void:
	var player: AudioStreamPlayer = _add_player(_song("calm"))
	var watch := Watch.new(player)
	var fight: AudioStreamWAV = _song("fight")
	var boss: AudioStreamWAV = _song("boss")
	var linear: AudioStreamTransition = _transition(AudioStreamTransition.MODE_CROSSFADE, 0.6, 0.6)
	player.transition_to(fight, linear)
	await _wait(0.3)
	player.transition_to(boss, linear)
	expect(player.stream == boss, "REQ-10: a third stream starts in the middle of a change")
	await _wait_until(func() -> bool: return not player.is_fading())
	expect(player.stream == boss and player.is_playing(), "REQ-10: in the end only the last stream plays")
	expect_equal(watch.streams, [fight, boss], "REQ-10: every stream started once")
	expect_equal(watch.faded, 1, "REQ-10: only the last change reached full volume")
	player.queue_free()


# REQ-10, REQ-11
func _test_turned_around() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var player: AudioStreamPlayer = _add_player(calm)
	var playback: AudioStreamPlayback = player.get_stream_playback()
	var linear: AudioStreamTransition = _transition(AudioStreamTransition.MODE_CROSSFADE, 1.0, 1.0)
	player.transition_to(_song("fight"), linear)
	await _wait(0.3)
	var heard: float = 1.0 - player.get_fade_gain() # Both fades are linear and equally long.
	player.transition_to(calm, linear)
	expect(player.stream == calm and player.get_stream_playback() == playback, "REQ-11: turned around, the old stream goes on where it is")
	expect(absf(player.get_fade_gain() - heard) < 0.05, "REQ-10: from the volume that I hear (%.2f, %.2f)" % [player.get_fade_gain(), heard])
	await _wait_until(func() -> bool: return not player.is_fading())
	expect_equal(player.get_fade_gain(), 1.0, "REQ-11: back to full volume")
	player.queue_free()


# REQ-12, REQ-37
func _test_pause() -> void:
	var fight: AudioStreamWAV = _song("fight")
	var crossfading: AudioStreamPlayer = _add_player(_song("calm"))
	var waiting: AudioStreamPlayer = _add_player(_song("calm"))
	var always: AudioStreamPlayer = _add_player(_song("calm"))
	always.process_mode = Node.PROCESS_MODE_ALWAYS
	var crossfade: AudioStreamTransition = _transition(AudioStreamTransition.MODE_CROSSFADE, 1.0, 1.0)
	crossfading.transition_to(fight, crossfade)
	always.transition_to(fight, crossfade)
	waiting.transition_to(fight, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 0.9, 0.2))
	await _wait(0.3)
	for paused_by: String in ["game", "player"]:
		if paused_by == "game":
			get_tree().paused = true
		else:
			crossfading.stream_paused = true
			waiting.stream_paused = true
		await _wait(0.15) # The mixer ends its block.
		var gains: Array[float] = [crossfading.get_fade_gain(), waiting.get_fade_gain()]
		var position: float = crossfading.get_playback_position()
		var always_position: float = always.get_playback_position()
		await _wait(0.9) # Longer than each change still needs.
		expect_equal([crossfading.get_fade_gain(), waiting.get_fade_gain()], gains, "REQ-12: a paused %s holds the volumes" % paused_by)
		expect_equal(crossfading.get_playback_position(), position, "REQ-37: a paused %s holds the position" % paused_by)
		expect(waiting.stream != fight, "REQ-37: a paused %s holds the waiting stream" % paused_by)
		expect(always.get_playback_position() > always_position, "REQ-37: a player that always runs plays on")
		get_tree().paused = false
		crossfading.stream_paused = false
		waiting.stream_paused = false
		await _wait(0.1)
		expect(crossfading.get_fade_gain() > gains[0] and crossfading.get_fade_gain() < 1.0, "REQ-12: the change goes on where it stopped")
	expect_equal(always.get_fade_gain(), 1.0, "REQ-37: the change of a player that always runs ended in the pause")
	await _wait_until(func() -> bool: return waiting.stream == fight and not waiting.is_fading() and not crossfading.is_fading())
	expect(waiting.stream == fight and waiting.is_playing(), "REQ-37: the waiting stream starts after the pause")
	expect_equal(crossfading.get_fade_gain(), 1.0, "REQ-12: the change ends at full volume")
	for player: AudioStreamPlayer in [crossfading, waiting, always]:
		player.queue_free()


# REQ-13
func _test_other_calls() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var fight: AudioStreamWAV = _song("fight")
	var boss: AudioStreamWAV = _song("boss")
	var players: Array[AudioStreamPlayer] = []
	for i: int in 4:
		players.append(_add_player(calm))
		players[i].transition_to(fight, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 0.3, 0.3))
	await get_tree().process_frame
	players[0].stop()
	players[1].play()
	players[2].stream = boss
	remove_child(players[3])
	expect(not players[0].is_playing() and not players[0].is_fading(), "REQ-13: stop() ends the change")
	expect(players[1].is_playing() and not players[1].is_fading(), "REQ-13: play() ends the change")
	expect_equal(players[1].get_fade_gain(), 1.0, "REQ-13: play() starts at full volume")
	expect(not players[2].is_playing() and not players[2].is_fading(), "REQ-13: another stream ends the change")
	await _wait(0.6)
	expect(players[0].stream == calm and players[1].stream == calm and players[2].stream == boss, "REQ-13: the waiting stream does not start any more")
	expect(players[3].stream == calm, "REQ-13: nor does it in a removed player")
	for player: AudioStreamPlayer in players:
		player.free()
	var crossfading: AudioStreamPlayer = _add_player(calm)
	crossfading.transition_to(fight)
	remove_child(crossfading)
	expect(not crossfading.is_playing(), "REQ-13: a removed player is silent")
	crossfading.free()


# REQ-14
func _test_old_stream_ends_early() -> void:
	var player: AudioStreamPlayer = _add_player(_silence(0.4))
	var watch := Watch.new(player)
	var fight: AudioStreamWAV = _song("fight")
	var start: float = _time
	player.transition_to(fight, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 6.0, 0.2))
	await _wait_until(func() -> bool: return player.stream == fight)
	expect(player.stream == fight and _time - start < 3.0, "REQ-14: if the old stream ends early, the new one starts at once")
	expect_equal([watch.finished, watch.playing_changes], [0, 0], "REQ-14: my script does not hear that the old one ended")
	player.queue_free()


# REQ-15
func _test_nothing_plays() -> void:
	var player := AudioStreamPlayer.new()
	add_child(player)
	var watch := Watch.new(player)
	var fight: AudioStreamWAV = _song("fight")
	player.transition_to(fight, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 6.0, 0.3))
	expect(player.stream == fight and player.is_playing(), "REQ-15: if nothing plays, the new stream does not wait")
	expect_equal(player.get_fade_gain(), 0.0, "REQ-15: it fades in")
	await _wait_until(func() -> bool: return watch.faded > 0)
	expect_equal(player.get_fade_gain(), 1.0, "REQ-15: to full volume")
	player.queue_free()


# REQ-17
func _test_players_at_a_place() -> void:
	for player: Variant in [AudioStreamPlayer2D.new(), AudioStreamPlayer3D.new()]:
		var type: String = player.get_class()
		var calm: AudioStreamWAV = _song("calm")
		var fight: AudioStreamWAV = _song("fight")
		player.stream = calm
		add_child(player)
		player.play()
		var watch := Watch.new(player)
		player.transition_to(fight, _transition(AudioStreamTransition.MODE_CROSSFADE, 0.3, 0.3))
		expect(player.stream == fight and player.is_fading(), "REQ-17: %s crossfades" % type)
		await _wait_until(func() -> bool: return not player.is_fading())
		expect_equal([player.get_fade_gain(), watch.faded], [1.0, 1], "REQ-17: %s reaches full volume" % type)
		player.transition_to(calm, _transition(AudioStreamTransition.MODE_FADE_OUT_IN, 0.3, 0.3))
		expect(player.stream == fight, "REQ-17: %s fades out first" % type)
		await _wait_until(func() -> bool: return watch.faded > 1)
		expect(player.stream == calm and player.is_playing(), "REQ-17: %s plays the stream that waited" % type)
		player.queue_free()


func _announce_errors(count: int, reason: String) -> void:
	for number: int in count:
		print("  expected error: %s (%d of %d)" % [reason, number + 1, count])


# REQ-20
func _test_wrong_values() -> void:
	var transition := AudioStreamTransition.new()
	var list := AudioStreamTransitions.new()
	var calm: AudioStreamWAV = _song("calm")
	var player: AudioStreamPlayer = _add_player(calm)
	var playback: AudioStreamPlayback = player.get_stream_playback()
	expect_equal(_log.take(), "", "no error until here")
	_announce_errors(8, "wrong values")
	transition.fade_out_duration = -1.0
	var fade_out_error: String = _log.take()
	transition.fade_in_duration = -1.0
	var fade_in_error: String = _log.take()
	transition.fade_in_duration = NAN
	var nan_error: String = _log.take()
	transition.set("mode", 99)
	var mode_error: String = _log.take()
	transition.set("curve", 99)
	var curve_error: String = _log.take()
	list.add_rule(null)
	var rule_error: String = _log.take()
	list.remove_rule(0)
	var index_error: String = _log.take()
	player.transition_to(null)
	var stream_error: String = _log.take()
	expect_equal(fade_out_error, "The fade out cannot take a negative time: -1 s. Nothing changed.", "REQ-20: a negative fade out is an error")
	expect_equal(fade_in_error, "The fade in cannot take a negative time: -1 s. Nothing changed.", "REQ-20: a negative fade in is an error")
	expect(not nan_error.is_empty(), "REQ-20: a time that is no number is an error")
	expect(not mode_error.is_empty(), "REQ-20: an unknown mode is an error")
	expect(not curve_error.is_empty(), "REQ-20: an unknown curve is an error")
	expect_equal([transition.fade_out_duration, transition.fade_in_duration, transition.mode, transition.curve], [1.0, 1.0, 1, 3], "REQ-20: the old values stay")
	expect(not rule_error.is_empty() and not index_error.is_empty(), "REQ-20: no rule and an index outside of the list are errors")
	expect_equal(stream_error, "Cannot change to a null stream; use fade_out() to fade to silence.", "REQ-20: no stream is an error")
	await _wait(0.1)
	expect(player.is_playing() and not player.is_fading() and player.get_stream_playback() == playback, "REQ-20: the music goes on")
	player.queue_free()


# REQ-27, REQ-28: each step takes away the transition that counted before.
func _test_order_of_the_lists() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var fight: AudioStreamWAV = _song("fight")
	var player: AudioStreamPlayer = _add_player(calm)
	var own := AudioStreamTransitions.new()
	own.default_transition = _transition(AudioStreamTransition.MODE_CROSSFADE, 8.0, 8.0)
	own.add_rule(_rule("", "fight", 2.0)) # Less close than the rule of the project.
	player.transitions = own
	var project := AudioStreamTransitions.new()
	project.default_transition = _transition(AudioStreamTransition.MODE_CROSSFADE, 16.0, 16.0)
	project.add_rule(_rule("calm", "fight", 4.0))
	project = _use_project_list(project, "order")

	expect_equal(await _seconds_of_change(player, calm, fight, _transition(AudioStreamTransition.MODE_CROSSFADE, 1.0, 1.0)), 1, "REQ-28: first the transition in the call")
	expect_equal(await _seconds_of_change(player, calm, fight), 2, "REQ-27, REQ-28: then the rule of the player")
	own.remove_rule(0)
	expect_equal(await _seconds_of_change(player, calm, fight), 4, "REQ-28: then the rule of the project")
	project.remove_rule(0)
	expect_equal(await _seconds_of_change(player, calm, fight), 8, "REQ-28: then the general transition of the player")
	player.transitions = null
	expect_equal(await _seconds_of_change(player, calm, fight), 16, "REQ-28: then the general transition of the project")
	ProjectSettings.set_setting(LIST_SETTING, "")
	player.queue_free()


# REQ-26, REQ-32
func _test_project_list() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var list := AudioStreamTransitions.new()
	list.add_rule(_rule("calm", "fight", 4.0))
	_use_project_list(list, "project")
	for player: Variant in [AudioStreamPlayer.new(), AudioStreamPlayer2D.new(), AudioStreamPlayer3D.new()]:
		player.stream = calm
		add_child(player)
		player.play()
		expect(not player.is_fading() and player.get_fade_gain() == 1.0, "REQ-32: play() of %s uses no list" % player.get_class())
		expect_equal(await _seconds_of_change(player, calm, _song("fight")), 4, "REQ-26: %s uses the list of the project" % player.get_class())
		player.queue_free()
	ProjectSettings.set_setting(LIST_SETTING, "")


# REQ-40
func _test_broken_project_list() -> void:
	var calm: AudioStreamWAV = _song("calm")
	var fight: AudioStreamWAV = _song("fight")
	var player: AudioStreamPlayer = _add_player(calm)
	var other: AudioStreamPlayer = _add_player(calm)
	ProjectSettings.set_setting(LIST_SETTING, "res://music/missing.tres")
	expect_equal(_log.take(), "", "no error until here")
	_announce_errors(1, "a missing list")
	player.transition_to(fight)
	other.transition_to(fight)
	expect_equal(_log.take(), "Cannot load the audio stream transitions \"res://music/missing.tres\" (project setting \"audio/transitions/default_list\").", "REQ-40: a missing list gives one error")
	expect(player.stream == fight and player.is_fading() and other.stream == fight, "REQ-40: the change works as without a list")
	var own := AudioStreamTransitions.new()
	own.default_transition = _transition(AudioStreamTransition.MODE_CROSSFADE, 4.0, 4.0)
	player.transitions = own
	expect_equal(await _seconds_of_change(player, calm, fight), 4, "REQ-40: the list of the player still counts")
	ProjectSettings.set_setting(LIST_SETTING, "")
	player.queue_free()
	other.queue_free()


# REQ-32, REQ-33, REQ-36: two tracks of 2 seconds, so a crossfade of 1 second starts the next one after 1 second.
func _test_playlists() -> void:
	var watches: Dictionary[String, Watch] = {}
	for kind: String in ["no list", "crossfade", "fade out and in", "shuffled"]:
		var playlist := AudioStreamPlaylist.new()
		playlist.add_stream(_song("forest", 2.0))
		playlist.add_stream(_song("river", 2.0))
		playlist.shuffle = kind == "shuffled"
		var player := AudioStreamPlayer.new()
		player.stream = playlist
		if kind != "no list":
			var mode: AudioStreamTransition.Mode = AudioStreamTransition.MODE_FADE_OUT_IN if kind == "fade out and in" else AudioStreamTransition.MODE_CROSSFADE
			player.transitions = AudioStreamTransitions.new()
			player.transitions.default_transition = _transition(mode, 1.0, 1.0)
		add_child(player)
		watches[kind] = Watch.new(player)
		player.play()
	await _wait_until(func() -> bool: return watches.values().all(func(watch: Watch) -> bool: return watch.tracks.size() >= 3), 15.0)
	var early: Watch = watches["crossfade"]
	expect_equal(watches["no list"].tracks.slice(0, 3), [0, 1, 0], "REQ-32: without a list the tracks follow each other")
	expect(watches["no list"].track_gap(0) > 1.6, "REQ-32: at the end of the old one, as before (%.2f s)" % watches["no list"].track_gap(0))
	expect_equal(early.tracks.slice(0, 3), [0, 1, 0], "REQ-33: with a list the order stays")
	expect(early.track_gap(0) > 0.6 and early.track_gap(0) < 1.4, "REQ-33: a crossfade starts the next track early (%.2f s)" % early.track_gap(0))
	expect(early.track_gap(1) > 0.6 and early.track_gap(1) < 1.4, "REQ-33: also when the playlist starts over (%.2f s)" % early.track_gap(1))
	expect(early.track_positions[1] < 0.5, "REQ-36: track_changed comes when the new track starts to sound (%.2f s)" % early.track_positions[1])
	expect(watches["fade out and in"].track_gap(0) > 1.6, "REQ-33: a fade out and in starts no track early (%.2f s)" % watches["fade out and in"].track_gap(0))
	expect(watches["shuffled"].track_gap(0) > 0.6 and watches["shuffled"].track_gap(0) < 1.4, "REQ-33: shuffled too (%.2f s)" % watches["shuffled"].track_gap(0))
	for watch: Watch in watches.values():
		watch.player.queue_free()


# REQ-41: a small game exports only its main scene, which does not name the list.
func _test_export() -> void:
	if not OS.has_feature("editor") or not OS.has_feature("pc"):
		print("  SKIP  REQ-41 needs the editor to export")
		return
	DirAccess.make_dir_recursive_absolute(GAME + "/music")
	expect_equal(ResourceSaver.save(_transition(AudioStreamTransition.MODE_CUT, 1.0, 1.0), GAME + "/music/cut.tres"), OK, "the transition of the game is saved")
	var text: String = "[gd_resource type=\"AudioStreamTransitions\" format=3]\n\n[ext_resource type=\"AudioStreamTransition\" path=\"res://music/cut.tres\" id=\"1\"]\n\n[resource]\ndefault_transition = ExtResource(\"1\")\n"
	_write(GAME + "/music/transitions.tres", text)
	_write(GAME + "/project.godot", "config_version=5\n\n[application]\n\nconfig/name=\"stream-transitions-game\"\nrun/main_scene=\"res://main.tscn\"\n\n[audio]\n\ntransitions/default_list=\"res://music/transitions.tres\"\n")
	_write(GAME + "/export_presets.cfg", "[preset.0]\n\nname=\"Game\"\nplatform=\"Windows Desktop\"\nrunnable=true\nexport_filter=\"scenes\"\nexport_files=PackedStringArray(\"res://main.tscn\")\ninclude_filter=\"\"\nexclude_filter=\"\"\nexport_path=\"\"\n\n[preset.0.options]\n")
	_write(GAME + "/main.gd", "extends Node\n\nfunc _ready() -> void:\n\tvar list = load(ProjectSettings.get_setting(\"audio/transitions/default_list\"))\n\tprint(\"MODE %d\" % list.default_transition.mode)\n")
	_write(GAME + "/main.tscn", "[gd_scene load_steps=2 format=3]\n\n[ext_resource type=\"Script\" path=\"res://main.gd\" id=\"1\"]\n\n[node name=\"Main\" type=\"Node\"]\nscript = ExtResource(\"1\")\n")
	var folder: String = ProjectSettings.globalize_path(GAME)
	var output: Array = []
	OS.execute(OS.get_executable_path(), ["--headless", "--path", folder, "--export-pack", "Game", folder + "/game.pck"], output, true)
	expect(FileAccess.file_exists(GAME + "/game.pck"), "the game is exported")
	output.clear()
	OS.execute(OS.get_executable_path(), ["--headless", "--main-pack", folder + "/game.pck", "--quit-after", "10"], output, true)
	expect("MODE 0" in str(output), "REQ-41: the exported game has the list and its transition")
	_remove_folder(GAME)


## Changes from one stream to another and returns how many seconds the linear fade in takes: 1, 2, 4, 8 or 16.
func _seconds_of_change(player: Variant, from: AudioStream, to: AudioStream, transition: AudioStreamTransition = null) -> int:
	player.stream = from
	player.play()
	var start: float = _time
	player.transition_to(to, transition)
	await _wait_until(func() -> bool: return _time - start >= LOOK_AFTER)
	var seconds: float = (_time - start) / maxf(player.get_fade_gain(), 0.001)
	return roundi(pow(2.0, roundf(log(seconds) / log(2.0))))


func _use_project_list(list: AudioStreamTransitions, list_name: String) -> AudioStreamTransitions:
	var path: String = _save(list, list_name)
	ProjectSettings.set_setting(LIST_SETTING, path)
	return load(path)


func _save(resource: Resource, file_name: String, extension: String = "tres") -> String:
	var path: String = "user://stream_transitions_gd_%s.%s" % [file_name, extension]
	expect_equal(ResourceSaver.save(resource, path), OK, "%s is saved" % path)
	_saved.append(path)
	return path


func _write(path: String, text: String) -> void:
	var file: FileAccess = FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()


func _remove_folder(path: String) -> void:
	var folder: DirAccess = DirAccess.open(path)
	folder.include_hidden = true
	for child: String in folder.get_directories():
		_remove_folder(path.path_join(child))
	for file: String in folder.get_files():
		folder.remove(file)
	DirAccess.remove_absolute(path)


func _transition(mode: AudioStreamTransition.Mode, fade_out: float, fade_in: float) -> AudioStreamTransition:
	var transition := AudioStreamTransition.new()
	transition.mode = mode
	transition.curve = AudioMixerServer.FADE_CURVE_LINEAR
	transition.fade_out_duration = fade_out
	transition.fade_in_duration = fade_in
	return transition


## A rule with a crossfade. An empty name is an empty side.
func _rule(from: String, to: String, seconds: float) -> AudioStreamTransitionRule:
	var rule := AudioStreamTransitionRule.new()
	rule.from_path = "" if from.is_empty() else _song_path(from)
	rule.to_path = "" if to.is_empty() else _song_path(to)
	rule.transition = _transition(AudioStreamTransition.MODE_CROSSFADE, seconds, seconds)
	return rule


func _song_path(song_name: String) -> String:
	return "res://music/%s.wav" % song_name


## A song with a path, for the rules. The file does not exist.
func _song(song_name: String, seconds: float = 30.0) -> AudioStreamWAV:
	var song: AudioStreamWAV = _silence(seconds)
	song.take_over_path(_song_path(song_name))
	return song


func _silence(seconds: float) -> AudioStreamWAV:
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	var data := PackedByteArray()
	data.resize(int(seconds * 44100.0) * 2)
	wav.data = data
	return wav


func _add_player(stream: AudioStream) -> AudioStreamPlayer:
	var player := AudioStreamPlayer.new()
	player.process_mode = Node.PROCESS_MODE_PAUSABLE
	player.stream = stream
	add_child(player)
	player.play()
	return player


func _wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout


func _wait_until(condition: Callable, seconds: float = 5.0) -> void:
	var end: float = _time + seconds
	while _time < end and not condition.call():
		await get_tree().process_frame
