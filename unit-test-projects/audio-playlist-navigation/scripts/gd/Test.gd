extends FeatureTest
## Full API test of Audio Playlist Navigation (#1577): restart_track(), play_previous_track(), play_next_track(),
## finish_track() and play_track() of the three players and of AudioStreamPlayerServer, and loop_track of the playlist.
## Same tests as scripts/cs/Test.cs. Runs headless with the dummy audio driver: it checks signals and positions, not sound.
## A check waits for track_changed, not for a fixed time.

const RADIO_PATH := "res://resources/radio.tres"
const SONG_NAMES: Array[String] = ["forest", "river", "desert", "night"]
## Longest wait for a signal.
const TIMEOUT_MSEC := 5000


## One player in the tree and what its signals said.
class Radio extends RefCounted:
	var player: Variant
	var playlist: AudioStreamPlaylist
	var tracks: Array[int] = []
	var finished: int = 0
	## Changes where number, stream or position did not belong to the song of the signal.
	var wrong_info: int = 0

	func _init(watched: Variant, list: AudioStreamPlaylist) -> void:
		player = watched
		playlist = list
		player.stream = list
		player.track_changed.connect(_on_track_changed)
		player.finished.connect(func() -> void: finished += 1)

	func last() -> int:
		return tracks[-1] if not tracks.is_empty() else -1

	func _on_track_changed(index: int, stream: AudioStream) -> void:
		tracks.append(index)
		if player.get_current_track_index() != index or player.get_current_track_stream() != stream or player.get_track_position() >= 0.5:
			wrong_info += 1


func _run_tests() -> void:
	_test_api()
	await _test_steps(AudioStreamPlayer.new(), "")
	await _test_steps(AudioStreamPlayer2D.new(), "REQ-22: AudioStreamPlayer2D, ")
	await _test_steps(AudioStreamPlayer3D.new(), "REQ-22: AudioStreamPlayer3D, ")
	await _test_player_stays()
	await _test_ends_of_the_list()
	await _test_random_order()
	await _test_change()
	await _test_nothing_plays()
	await _test_pause()
	await _test_two_players()
	await _test_song_information()
	await _test_restart_and_finish()
	await _test_server()
	await _test_repeat_one()
	await _test_saved_list()


func _test_api() -> void:
	var calls: Array[String] = ["restart_track", "play_previous_track", "play_next_track", "finish_track", "play_track"]
	for call_name: String in calls:
		for type: String in ["AudioStreamPlayer", "AudioStreamPlayer2D", "AudioStreamPlayer3D"]:
			expect(ClassDB.class_has_method(type, call_name), "REQ-23: %s has %s()" % [type, call_name])
		expect(AudioStreamPlayerServer.has_method(call_name), "REQ-23: AudioStreamPlayerServer has %s()" % call_name)


# REQ-1, REQ-2, REQ-3, REQ-10, and with a 2D and a 3D player REQ-22
func _test_steps(node: Variant, prefix: String) -> void:
	var radio: Radio = await _start(node, _playlist(5))
	radio.player.play_next_track()
	await _wait_change(radio, 1)
	expect_equal(radio.last(), 1, prefix + "REQ-1: play_next_track() goes one song forward")
	radio.player.play_next_track(2)
	await _wait_change(radio, 2)
	expect_equal(radio.last(), 3, prefix + "REQ-1: play_next_track(2) goes two songs forward")
	radio.player.play_previous_track()
	await _wait_change(radio, 3)
	expect_equal(radio.last(), 2, prefix + "REQ-2: play_previous_track() goes one song back")
	radio.player.play_previous_track(2)
	await _wait_change(radio, 4)
	expect_equal(radio.last(), 0, prefix + "REQ-2: play_previous_track(2) goes two songs back")
	radio.player.play_track(4)
	await _wait_change(radio, 5)
	expect_equal(radio.last(), 4, prefix + "REQ-3: play_track(4) goes to the last song")
	radio.player.play_track(1)
	await _wait_change(radio, 6)
	expect_equal(radio.last(), 1, prefix + "REQ-3: play_track(1) goes to the second song")
	radio.player.play_next_track()
	radio.player.play_next_track()
	await _wait_song(radio, 3)
	expect_equal(radio.last(), 3, prefix + "REQ-10: two quick calls land two songs further")
	radio.player.free()


# REQ-22
func _test_player_stays() -> void:
	for node: Variant in [AudioStreamPlayer.new(), AudioStreamPlayer2D.new(), AudioStreamPlayer3D.new()]:
		var radio: Radio = await _start(node, _playlist(3))
		var type: String = node.get_class()
		var place: Variant = null
		if node is Node2D:
			node.position = Vector2(10, 20)
			place = node.position
		elif node is Node3D:
			node.position = Vector3(1, 2, 3)
			place = node.position
		node.volume_db = -6.0
		node.fade_in(30.0)
		node.play_next_track()
		await _wait_change(radio, 1)
		expect_equal(node.volume_db, -6.0, "REQ-22: %s keeps its volume at a change" % type)
		if place != null:
			expect_equal(node.position, place, "REQ-22: %s keeps its place at a change" % type)
		expect(node.is_fading(), "REQ-22: %s keeps its running fade at a change" % type)
		node.free()


# REQ-4, REQ-5
func _test_ends_of_the_list() -> void:
	var around: Radio = await _start(AudioStreamPlayer.new(), _playlist(5))
	around.player.play_track(4)
	await _wait_change(around, 1)
	around.player.play_next_track()
	await _wait_change(around, 2)
	expect_equal(around.last(), 0, "REQ-4: forward from the last song leads to the first one")
	around.player.play_previous_track()
	await _wait_change(around, 3)
	expect_equal(around.last(), 4, "REQ-4: back from the first song leads to the last one")
	around.player.play_next_track(7)
	await _wait_change(around, 4)
	expect_equal(around.last(), 1, "REQ-4: forward goes around also by more songs than the list has")
	around.player.play_previous_track(7)
	await _wait_change(around, 5)
	expect_equal(around.last(), 4, "REQ-4: back goes around also by more songs than the list has")
	around.player.free()

	var playlist: AudioStreamPlaylist = _playlist(3)
	playlist.loop = false
	playlist.fade_time = 0.2
	var once: Radio = await _start(AudioStreamPlayer.new(), playlist)
	once.player.play_track(2)
	await _wait_change(once, 1)
	once.player.play_previous_track(5)
	await _wait_change(once, 2)
	expect_equal(once.last(), 0, "REQ-5: back stops at the first song")
	once.player.play_previous_track()
	once.player.play_next_track()
	await _wait_change(once, 3)
	expect_equal(once.tracks, [0, 2, 0, 1], "REQ-5: back at the first song lets it go on")
	once.player.play_track(2)
	await _wait_change(once, 4)
	once.player.play_next_track()
	await _wait_finished(once)
	expect_equal(once.finished, 1, "REQ-5: forward from the last song ends the list and the script hears it")
	expect(not once.player.playing, "REQ-5: the player stops at the end of the list")
	once.player.free()


# REQ-6, REQ-26
func _test_random_order() -> void:
	var playlist: AudioStreamPlaylist = _playlist(4)
	playlist.shuffle = true
	var radio: Radio = await _start(AudioStreamPlayer.new(), playlist)
	for i: int in 5: # Into the second round.
		radio.player.play_next_track()
		await _wait_change(radio, radio.tracks.size())
	var heard: Array[int] = radio.tracks.duplicate()
	for i: int in 5:
		radio.player.play_previous_track()
		await _wait_change(radio, radio.tracks.size())
	var back: Array[int] = heard.slice(0, 5)
	back.reverse()
	expect_equal(radio.tracks.slice(6), back, "REQ-6: back leads to the songs heard before, also in the last round")
	for i: int in 5:
		radio.player.play_next_track()
		await _wait_change(radio, radio.tracks.size())
	expect_equal(radio.tracks.slice(11), heard.slice(1), "REQ-6: forward then plays the same songs again")

	var before: int = radio.tracks[-2]
	var current: int = radio.last()
	radio.player.restart_track()
	await _wait_change(radio, radio.tracks.size())
	expect_equal(radio.last(), current, "REQ-26: restart_track() starts the same song in a random order")
	radio.player.play_previous_track()
	await _wait_change(radio, radio.tracks.size())
	expect_equal(radio.last(), before, "REQ-26: the order of the list stays after restart_track()")
	radio.player.free()


# REQ-11, REQ-14
func _test_change() -> void:
	var playlist: AudioStreamPlaylist = _playlist(2)
	playlist.fade_time = 2.0
	var radio: Radio = await _start(AudioStreamPlayer.new(), playlist)
	var start: int = Time.get_ticks_msec()
	radio.player.play_next_track()
	await _wait_change(radio, 1)
	expect(Time.get_ticks_msec() - start < 800, "REQ-11: with the fade of the list the new song starts at once")
	radio.player.free()

	var transition := AudioStreamTransition.new()
	transition.mode = AudioStreamTransition.MODE_FADE_OUT_IN
	transition.fade_out_duration = 1.5
	transition.fade_in_duration = 0.0
	var list := AudioStreamTransitions.new()
	list.default_transition = transition
	var player := AudioStreamPlayer.new()
	player.transitions = list # Read when the playlist starts.
	radio = await _start(player, playlist)
	await _wait_heard(radio)
	start = Time.get_ticks_msec()
	radio.player.play_next_track()
	await _wait_change(radio, 1)
	expect(radio.last() == 1 and Time.get_ticks_msec() - start >= 1200, "REQ-11: the transition found for the two songs is used, the new one starts after its fade out")
	radio.player.free()

	playlist = _playlist(2)
	playlist.fade_time = 10.0
	radio = await _start(AudioStreamPlayer.new(), playlist)
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.player.get_track_position() < 0.5 and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	var position: float = radio.player.get_track_position()
	radio.player.play_next_track()
	await _wait_change(radio, 1)
	radio.player.play_previous_track()
	await _wait_change(radio, 2)
	expect_equal(radio.last(), 0, "REQ-14: back to the song that can still be heard")
	expect(radio.player.get_track_position() >= position, "REQ-14: it goes on where it is and does not start again")
	radio.player.free()


# REQ-15, REQ-28
func _test_nothing_plays() -> void:
	var radio := Radio.new(AudioStreamPlayer.new(), _playlist(4))
	add_child(radio.player)
	var calls: Dictionary[String, Callable] = {
		"REQ-15: play_next_track(3)": radio.player.play_next_track.bind(3),
		"REQ-15: play_previous_track(2)": radio.player.play_previous_track.bind(2),
		"REQ-28: restart_track()": radio.player.restart_track,
		"REQ-28: finish_track()": radio.player.finish_track,
	}
	for message: String in calls:
		var count: int = radio.tracks.size()
		calls[message].call()
		await _wait_change(radio, count)
		expect_equal(radio.last(), 0, "%s starts the list with its first song if nothing plays" % message)
		expect(radio.player.playing, "%s starts the player" % message)
		radio.player.stop()
	var before: int = radio.tracks.size()
	radio.player.play_track(2)
	await _wait_change(radio, before)
	expect_equal(radio.last(), 2, "REQ-15: play_track(2) starts the list with that song if nothing plays")
	radio.player.free()


# REQ-16
func _test_pause() -> void:
	var radio: Radio = await _start(AudioStreamPlayer.new(), _playlist(3))
	radio.player.stream_paused = true
	radio.player.play_next_track()
	for i: int in 10:
		await get_tree().process_frame
	expect_equal(radio.tracks, [0], "REQ-16: in a pause the chosen song does not start yet")
	radio.player.stream_paused = false
	await _wait_change(radio, 1)
	expect_equal(radio.last(), 1, "REQ-16: the chosen song comes when the sound goes on")
	radio.player.free()


# REQ-19
func _test_two_players() -> void:
	var playlist: AudioStreamPlaylist = _playlist(4)
	var first: Radio = await _start(AudioStreamPlayer.new(), playlist)
	var second: Radio = await _start(AudioStreamPlayer.new(), playlist)
	first.player.play_next_track()
	await _wait_change(first, 1)
	second.player.play_track(3)
	await _wait_change(second, 1)
	expect_equal([first.player.get_current_track_index(), second.player.get_current_track_index()], [1, 3], "REQ-19: two players with the same list stand at different songs")
	first.player.free()
	second.player.free()


# REQ-21
func _test_song_information() -> void:
	var radio: Radio = await _start(AudioStreamPlayer.new(), _playlist(3))
	radio.player.play_next_track()
	await _wait_change(radio, 1)
	radio.player.play_previous_track()
	await _wait_change(radio, 2)
	expect_equal(radio.tracks, [0, 1, 0], "REQ-21: the script hears which song starts")
	expect_equal(radio.wrong_info, 0, "REQ-21: number, stream and position belong to that song")
	radio.player.free()


# REQ-24, REQ-26, REQ-27
func _test_restart_and_finish() -> void:
	var radio: Radio = await _start(AudioStreamPlayer.new(), _playlist(2))
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.player.get_track_position() < 1.0 and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
	radio.player.restart_track()
	await _wait_change(radio, 1)
	expect_equal(radio.tracks, [0, 0], "REQ-26: restart_track() starts the song again and the script hears it")
	expect(radio.player.get_track_position() < 0.5, "REQ-26: the song starts from its start")
	radio.player.finish_track()
	await _wait_change(radio, 2)
	expect_equal(radio.last(), 1, "REQ-27: finish_track() goes on as at the end of the song")
	radio.player.finish_track()
	await _wait_change(radio, 3)
	expect_equal(radio.last(), 0, "REQ-27: with a list that repeats, the first song comes after the last one")
	expect_equal(radio.last(), 0, "REQ-24: a change runs on %s" % OS.get_name())
	radio.player.free()

	var playlist: AudioStreamPlaylist = _playlist(2)
	playlist.loop = false
	playlist.fade_time = 0.2
	radio = await _start(AudioStreamPlayer.new(), playlist)
	radio.player.play_track(1)
	await _wait_change(radio, 1)
	radio.player.finish_track()
	await _wait_finished(radio)
	expect_equal(radio.finished, 1, "REQ-27: ending the last song ends a list that does not repeat")
	radio.player.free()


# REQ-30
func _test_server() -> void:
	var radios: Array[Radio] = []
	var houses: Array[Node] = []
	for i: int in 3:
		var house := Node.new()
		house.name = "House%d" % i
		add_child(house)
		houses.append(house)
	for i: int in 2:
		var radio := Radio.new(AudioStreamPlayer.new(), _playlist(4))
		radio.player.name = "Radio"
		houses[i].add_child(radio.player)
		radio.player.play()
		await _wait_change(radio, 0)
		radios.append(radio)
	var single := AudioStreamPlayer.new() # No playlist: passed over.
	single.name = "Radio"
	single.stream = _silence(30.0)
	houses[2].add_child(single)

	expect_equal(AudioStreamPlayerServer.play_next_track("*/Radio"), 2, "REQ-30: play_next_track() reaches the players with a list")
	await _expect_all(radios, 1, 1, "REQ-30: every radio goes forward")
	expect_equal(AudioStreamPlayerServer.play_previous_track("*/Radio"), 2, "REQ-30: play_previous_track() reaches them")
	await _expect_all(radios, 2, 0, "REQ-30: every radio goes back")
	expect_equal(AudioStreamPlayerServer.play_track("*/Radio", 2), 2, "REQ-30: play_track() reaches them")
	await _expect_all(radios, 3, 2, "REQ-30: every radio goes to the song")
	expect_equal(AudioStreamPlayerServer.restart_track("*/Radio"), 2, "REQ-30: restart_track() reaches them")
	await _expect_all(radios, 4, 2, "REQ-30: every radio starts its song again")
	expect_equal(AudioStreamPlayerServer.finish_track("*/Radio"), 2, "REQ-30: finish_track() reaches them")
	await _expect_all(radios, 5, 3, "REQ-30: every radio ends its song")
	expect_equal(AudioStreamPlayerServer.play_next_track("*/NoRadio"), 0, "REQ-30: a pattern that fits no player reaches 0")
	for house: Node in houses:
		house.free()


# REQ-31, REQ-32, REQ-33
func _test_repeat_one() -> void:
	var playlist: AudioStreamPlaylist = _playlist(3, 1.0)
	playlist.loop_track = true
	var radio: Radio = await _start(AudioStreamPlayer.new(), playlist)
	await _wait_change(radio, 1)
	expect_equal(radio.tracks, [0, 0], "REQ-31: at its end the song starts again and the script hears it")
	radio.player.play_next_track()
	await _wait_change(radio, 2)
	expect_equal(radio.last(), 1, "REQ-32: forward still goes to another song")
	radio.player.play_previous_track()
	await _wait_change(radio, 3)
	expect_equal(radio.last(), 0, "REQ-32: back still goes to another song")
	radio.player.play_track(2)
	await _wait_change(radio, 4)
	expect_equal(radio.last(), 2, "REQ-32: a number still goes to another song")
	await _wait_change(radio, 5)
	expect_equal(radio.last(), 2, "REQ-32: that song then repeats")
	radio.player.finish_track()
	await _wait_change(radio, 6)
	expect_equal(radio.last(), 2, "REQ-33: ending a repeating song starts it again")
	radio.player.restart_track()
	await _wait_change(radio, 7)
	expect_equal(radio.last(), 2, "REQ-33: starting again works as before")
	playlist.loop_track = false
	await _wait_change(radio, 8)
	expect_equal(radio.last(), 0, "REQ-31: turned off, the list goes on at the end of the song")
	radio.player.free()


# REQ-37
func _test_saved_list() -> void:
	expect(not AudioStreamPlaylist.new().loop_track, "REQ-37: repeating one song is off at first")
	var playlist: AudioStreamPlaylist = load(RADIO_PATH)
	expect(not playlist.loop_track, "REQ-37: a list saved without the setting loads with it off")
	var names: Array[String] = []
	for i: int in playlist.streams.size():
		names.append(playlist.get_stream_name(i))
	expect_equal(names, SONG_NAMES, "REQ-37: it loads its four songs")
	var radio: Radio = await _start(AudioStreamPlayer.new(), playlist)
	await _wait_change(radio, 1)
	expect_equal(radio.last(), 1, "REQ-37: at the end of the first song the second one comes, as before")
	radio.player.free()


## Adds the player to the tree, plays the list and waits for the first song.
func _start(node: Variant, playlist: AudioStreamPlaylist) -> Radio:
	var radio := Radio.new(node, playlist)
	add_child(node)
	node.play()
	await _wait_change(radio, 0)
	return radio


## A list of silent songs that changes without a fade.
func _playlist(songs: int, seconds: float = 30.0) -> AudioStreamPlaylist:
	var playlist := AudioStreamPlaylist.new()
	playlist.fade_time = 0.0
	for i: int in songs:
		playlist.add_stream(_silence(seconds))
	return playlist


func _silence(seconds: float) -> AudioStreamWAV:
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	var data := PackedByteArray()
	data.resize(int(seconds * 44100.0) * 2)
	wav.data = data
	return wav


## Waits until track_changed came more than count times.
func _wait_change(radio: Radio, count: int) -> void:
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.tracks.size() <= count and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame


## Waits until the first song sounds. Before that a call has nothing to fade out.
func _wait_heard(radio: Radio) -> void:
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.player.get_track_position() <= 0.0 and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame


## Waits until the last track_changed named this song.
func _wait_song(radio: Radio, index: int) -> void:
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.last() != index and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame


func _wait_finished(radio: Radio) -> void:
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.finished == 0 and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame


func _expect_all(radios: Array[Radio], count: int, index: int, message: String) -> void:
	for radio: Radio in radios:
		await _wait_change(radio, count)
		expect_equal(radio.last(), index, message)
