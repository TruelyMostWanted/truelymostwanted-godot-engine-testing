extends FeatureTest
## Test of Audio Commands On Players (#1589): execute() and execute_commands() of the three players and the three speakers,
## and the playlist moves through AudioStreamPlayerServer. Same tests as scripts/cs/Test.cs.
## Runs headless with the dummy audio driver: it checks signals and values, not sound. A check waits for a signal, not for a fixed time.

const COMMANDS_PATH := "res://resources/jukebox_commands.tres"
const RADIO_PATH := "res://resources/radio.tres"
const TONE_PATH := "res://resources/tone.tres"
const ROCK_PATH := "res://resources/station_rock.tres"
const CHANGE_PATH := "res://resources/station_change.tres"
## Longest wait for a change.
const TIMEOUT_MSEC := 5000


## One player in the tree and the songs that it named.
class Radio extends RefCounted:
	var player: Variant
	var tracks: Array[int] = []

	func _init(watched: Variant, stream: AudioStream) -> void:
		player = watched
		player.stream = stream
		player.track_changed.connect(func(index: int, _stream: AudioStream) -> void: tracks.append(index))


func _run_tests() -> void:
	_test_api()
	_test_saved_list()
	for type: String in ["AudioStreamPlayer", "AudioStreamPlayer2D", "AudioStreamPlayer3D"]:
		_test_one_player(type)
		_test_list(type)
		await _test_playlist_moves(type)
		await _test_use_transition(type)
	await _test_coin()
	await _test_same_list()
	await _test_server()
	for type: String in ["AudioSpeaker", "AudioSpeaker2D", "AudioSpeaker3D"]:
		await _test_speaker(type)


func _test_api() -> void:
	for type: String in ["AudioStreamPlayer", "AudioStreamPlayer2D", "AudioStreamPlayer3D", "AudioSpeaker", "AudioSpeaker2D", "AudioSpeaker3D"]:
		expect(ClassDB.class_has_method(type, "execute"), "REQ-22: %s has execute()" % type)
		expect(ClassDB.class_has_method(type, "execute_commands"), "REQ-22: %s has execute_commands()" % type)
	expect_equal(AudioCommand.COMMAND_RESTART_TRACK, 20, "REQ-22: the value of Restart Track")
	expect_equal(AudioCommand.COMMAND_FINISH_TRACK, 21, "REQ-22: the value of Finish Track")
	expect_equal(AudioCommand.COMMAND_USE_TRANSITION, 22, "REQ-22: the value of Use Transition")
	expect_equal(AudioCommand.new().transition_path, "", "REQ-22: transition_path is empty at first")


func _test_saved_list() -> void:
	var commands: AudioCommands = load(COMMANDS_PATH)
	expect_equal(commands.commands.size(), 6, "REQ-22: the list of the guide has six commands")
	expect_equal(commands.find_command(&"next").command, AudioCommand.COMMAND_PLAY_NEXT, "REQ-22: next is Play Next")
	expect_equal(commands.find_command(&"restart").command, AudioCommand.COMMAND_RESTART_TRACK, "REQ-22: restart is Restart Track")
	expect_equal(commands.find_command(&"speaker_down").volume_db, -80.0, "REQ-22: speaker_down goes to -80 dB")
	expect_equal(commands.find_command(&"speaker_up").fade_time, 0.5, "REQ-22: speaker_up takes half a second")
	expect_equal(commands.find_command(&"loud").volume_db, 0.0, "REQ-22: loud goes to 0 dB")
	var station: AudioCommand = commands.find_command(&"station_rock")
	expect_equal(station.command, AudioCommand.COMMAND_USE_TRANSITION, "REQ-22: station_rock is Use Transition")
	expect_equal(station.stream_path, ROCK_PATH, "REQ-22: station_rock names its playlist")
	expect_equal(station.transition_path, CHANGE_PATH, "REQ-22: station_rock names its transition")
	var change: AudioStreamTransition = load(CHANGE_PATH)
	expect_equal(change.mode, AudioStreamTransition.MODE_FADE_OUT_IN, "REQ-22: the station changes with Fade Out In")
	var radio: AudioStreamPlaylist = load(RADIO_PATH)
	expect_equal(radio.streams.size(), 4, "REQ-22: the playlist of the example has four songs")


# REQ-1: the same command on the player and through the server gives the same result.
func _test_one_player(type: String) -> void:
	var direct: Variant = _add(type, "Direct")
	var served: Variant = _add(type, "Served")
	for player: Variant in [direct, served]:
		player.stream = _silence()
	var volume: AudioCommand = _command(AudioCommand.COMMAND_SET_VOLUME, &"Served")
	volume.volume_db = -6.0
	var pitch: AudioCommand = _command(AudioCommand.COMMAND_SET_PITCH, &"Served")
	pitch.pitch_scale = 1.5
	for command: AudioCommand in [volume, pitch, _command(AudioCommand.COMMAND_PLAY, &"Served")]:
		expect_equal(direct.execute(command), OK, "REQ-1: %s runs command %d" % [type, command.command])
		expect_equal(AudioStreamPlayerServer.execute(command), OK, "REQ-1: the server runs command %d on %s" % [command.command, type])
	for player: Variant in [direct, served]:
		expect_equal(player.volume_db, -6.0, "REQ-1: %s %s has the volume" % [type, player.name])
		expect_equal(player.pitch_scale, 1.5, "REQ-1: %s %s has the pitch" % [type, player.name])
		expect(player.playing, "REQ-1: %s %s plays" % [type, player.name])
	expect_equal(direct.execute(_command(AudioCommand.COMMAND_STOP)), OK, "REQ-1: %s runs Stop" % type)
	expect(not direct.playing, "REQ-1: %s stopped" % type)
	expect(served.playing, "REQ-1: the other %s still plays" % type)
	direct.free()
	served.free()


# REQ-2: the second command fails, the third one still runs.
func _test_list(type: String) -> void:
	var player: Variant = _add(type, "Jukebox")
	player.stream = load(TONE_PATH)
	var pitch: AudioCommand = _command(AudioCommand.COMMAND_SET_PITCH)
	pitch.pitch_scale = 0.5
	var volume: AudioCommand = _command(AudioCommand.COMMAND_SET_VOLUME)
	volume.volume_db = -3.0
	var last_volume: AudioCommand = _command(AudioCommand.COMMAND_SET_VOLUME)
	last_volume.volume_db = -12.0
	var commands := AudioCommands.new()
	for command: AudioCommand in [pitch, _command(AudioCommand.COMMAND_PLAY_NEXT), volume, last_volume]:
		commands.add_command(command)
	Engine.print_error_messages = false # Play Next needs a playlist: this error is expected.
	var error: Error = player.execute_commands(commands)
	Engine.print_error_messages = true
	expect_equal(error, ERR_UNAVAILABLE, "REQ-2: %s returns the first error of the list" % type)
	expect_equal(player.pitch_scale, 0.5, "REQ-2: %s ran the command before the error" % type)
	expect_equal(player.volume_db, -12.0, "REQ-2: %s ran the commands behind the error in their order" % type)
	player.free()


# REQ-4, REQ-5, REQ-6
func _test_playlist_moves(type: String) -> void:
	var radio := Radio.new(_add(type, "Radio"), _playlist(4))
	radio.player.play()
	await _wait_change(radio, 0)
	var third: AudioCommand = _command(AudioCommand.COMMAND_SET_QUEUE_INDEX)
	third.queue_index = 2
	await _expect_move(radio, _command(AudioCommand.COMMAND_PLAY_NEXT), 1, "REQ-4: %s, Play Next goes one song forward" % type)
	await _expect_move(radio, _command(AudioCommand.COMMAND_PLAY_PREVIOUS), 0, "REQ-4: %s, Play Previous goes one song back" % type)
	await _expect_move(radio, third, 2, "REQ-5: %s, Set Queue Index goes to the song with this number" % type)
	await _expect_move(radio, _command(AudioCommand.COMMAND_RESTART_TRACK), 2, "REQ-6: %s, Restart Track starts the song again" % type)
	await _expect_move(radio, _command(AudioCommand.COMMAND_FINISH_TRACK), 3, "REQ-6: %s, Finish Track ends the song, the next one comes" % type)
	radio.player.free()


# REQ-2: the coin of step 3 of the guide. The jukebox gets loud, and the next song plays.
func _test_coin() -> void:
	var jukebox := Radio.new(_add("AudioStreamPlayer3D", "Jukebox"), _playlist(4))
	jukebox.player.volume_db = -12.0
	jukebox.player.play()
	await _wait_change(jukebox, 0)
	var commands: AudioCommands = load(COMMANDS_PATH)
	var start := AudioCommands.new()
	start.add_command(commands.find_command(&"loud"))
	start.add_command(commands.find_command(&"next"))
	expect_equal(jukebox.player.execute_commands(start), OK, "REQ-2: the coin runs loud and next as one list")
	await _wait_change(jukebox, 1)
	await _wait_until(func() -> bool: return jukebox.player.volume_db == 0.0)
	expect_equal(jukebox.tracks, [0, 1], "REQ-2: the coin starts the next song")
	expect_equal(jukebox.player.volume_db, 0.0, "REQ-2: the coin makes the jukebox loud")
	jukebox.player.free()


# REQ-24, REQ-26, REQ-32: step 6 of the guide, on the player itself and through the server.
func _test_use_transition(type: String) -> void:
	var station: AudioCommand = (load(COMMANDS_PATH) as AudioCommands).find_command(&"station_rock").duplicate()
	station.channel = &"Served*"
	var players: Array[Variant] = [_add(type, "Direct"), _add(type, "Served1"), _add(type, "Served2")]
	for player: Variant in players:
		player.stream = load(RADIO_PATH)
		player.play()
	await get_tree().physics_frame
	await get_tree().process_frame
	var start: int = Time.get_ticks_msec()
	expect_equal(players[0].execute(station), OK, "REQ-32: %s runs Use Transition" % type)
	expect_equal(AudioStreamPlayerServer.execute(station), OK, "REQ-32: the server runs Use Transition on %s" % type)
	for player: Variant in players:
		expect_equal(player.stream.resource_path, RADIO_PATH, "REQ-24: %s %s fades the old station out first" % [type, player.name])
	await _wait_until(func() -> bool: return players.all(func(player: Variant) -> bool: return player.stream.resource_path == ROCK_PATH))
	expect(Time.get_ticks_msec() - start > 700, "REQ-24: %s waits for the fade out of the transition file" % type)
	await _wait_until(func() -> bool: return players.all(func(player: Variant) -> bool: return not player.is_fading()))
	for player: Variant in players:
		expect_equal(player.stream.resource_path, ROCK_PATH, "REQ-24: %s %s plays the new station" % [type, player.name])
		expect_equal(player.get_fade_gain(), 1.0, "REQ-24: %s %s is loud again" % [type, player.name])

	# The station that plays goes on.
	var playback: AudioStreamPlayback = players[0].get_stream_playback()
	var position: float = players[0].get_playback_position()
	expect(position > 0.0, "REQ-26: %s, the station has a position" % type)
	expect_equal(players[0].execute(station), OK, "REQ-26: %s, the same station again is no error" % type)
	expect(not players[0].is_fading(), "REQ-26: %s, the same station again starts no fade" % type)
	await _wait_until(func() -> bool: return players[0].get_playback_position() > position)
	expect(players[0].get_playback_position() > position, "REQ-26: %s, the position goes on" % type)
	expect(players[0].get_stream_playback() == playback, "REQ-26: %s, the station did not start again" % type)
	for player: Variant in players:
		player.free()


# REQ-3: a player does not read the channel, so one list works on the node and through the server.
func _test_same_list() -> void:
	var radio := Radio.new(_add("AudioStreamPlayer", "Jukebox"), _playlist(4))
	radio.player.play()
	await _wait_change(radio, 0)
	var commands: AudioCommands = load(COMMANDS_PATH)
	var next: AudioCommand = commands.find_command(&"next").duplicate()
	await _expect_move(radio, next, 1, "REQ-3: the player needs no channel")
	next.channel = &"Radio*"
	await _expect_move(radio, next, 2, "REQ-3: the player does not read a channel that fits another name")
	next.channel = &"Jukebox"
	var count: int = radio.tracks.size()
	expect_equal(AudioStreamPlayerServer.execute(next), OK, "REQ-3: the same command runs through the server")
	await _wait_change(radio, count)
	expect_equal(radio.tracks[-1], 3, "REQ-3: the server moves the same player")
	radio.player.free()


# REQ-7: every player that fits, the ones without a playlist are passed over.
func _test_server() -> void:
	var radios: Array[Radio] = []
	for i: int in 2:
		var radio := Radio.new(_add("AudioStreamPlayer3D", "Radio%d" % i), _playlist(4))
		radio.player.play()
		await _wait_change(radio, 0)
		radios.append(radio)
	var single: Variant = _add("AudioStreamPlayer", "RadioSong")
	single.stream = _silence()
	var other := Radio.new(_add("AudioStreamPlayer", "Jukebox"), _playlist(4))
	other.player.play()
	await _wait_change(other, 0)

	var third: AudioCommand = _command(AudioCommand.COMMAND_SET_QUEUE_INDEX, &"Radio*")
	third.queue_index = 2
	await _expect_server_move(radios, _command(AudioCommand.COMMAND_PLAY_NEXT, &"Radio*"), 1, "Play Next")
	await _expect_server_move(radios, _command(AudioCommand.COMMAND_PLAY_PREVIOUS, &"Radio*"), 0, "Play Previous")
	await _expect_server_move(radios, third, 2, "Set Queue Index")
	await _expect_server_move(radios, _command(AudioCommand.COMMAND_RESTART_TRACK, &"Radio*"), 2, "Restart Track")
	await _expect_server_move(radios, _command(AudioCommand.COMMAND_FINISH_TRACK, &"Radio*"), 3, "Finish Track")
	expect(not single.playing, "REQ-7: a player without a playlist is passed over")
	expect_equal(other.tracks, [0], "REQ-7: a player with another name does not move")
	for player: Variant in [radios[0].player, radios[1].player, single, other.player]:
		player.free()


# REQ-13, REQ-23
func _test_speaker(type: String) -> void:
	var speaker: Variant = _add(type, "Outside")
	speaker.bus = &"Radio"
	expect(not speaker.is_processing_internal(), "REQ-23: %s costs no time per frame while nothing moves" % type)
	var volume: AudioCommand = _command(AudioCommand.COMMAND_SET_VOLUME)
	volume.volume_db = -10.0
	expect_equal(speaker.execute(volume), OK, "REQ-13: %s runs Set Volume" % type)
	expect_equal(speaker.volume_db, -10.0, "REQ-13: %s, a negative time sets the volume at once" % type)

	volume.volume_db = -40.0
	volume.fade_time = 0.3
	expect_equal(speaker.execute(volume), OK, "REQ-13: %s runs Set Volume with a time" % type)
	expect_equal(speaker.volume_db, -10.0, "REQ-13: %s, the move starts where the volume stands" % type)
	var between: bool = false
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while speaker.volume_db != -40.0 and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
		between = between or (speaker.volume_db < -10.0 and speaker.volume_db > -40.0)
	expect(between, "REQ-13: %s, the volume goes over the values in between" % type)
	expect_equal(speaker.volume_db, -40.0, "REQ-13: %s, the move ends at the volume of the command" % type)
	expect(not speaker.is_processing_internal(), "REQ-23: %s costs no time per frame after the move" % type)

	volume.volume_db = 0.0
	volume.fade_time = -1.0
	var commands := AudioCommands.new()
	commands.add_command(volume)
	expect_equal(speaker.execute_commands(commands), OK, "REQ-13: %s runs a list" % type)
	expect_equal(speaker.volume_db, 0.0, "REQ-13: %s has the volume of the list" % type)
	speaker.free()


func _expect_move(radio: Radio, command: AudioCommand, index: int, message: String) -> void:
	var count: int = radio.tracks.size()
	expect_equal(radio.player.execute(command), OK, message + ", returns OK")
	await _wait_change(radio, count)
	expect_equal(radio.tracks.slice(count), [index], message)


func _expect_server_move(radios: Array[Radio], command: AudioCommand, index: int, label: String) -> void:
	var count: int = radios[0].tracks.size()
	expect_equal(AudioStreamPlayerServer.execute(command), OK, "REQ-7: the server runs %s" % label)
	for radio: Radio in radios:
		await _wait_change(radio, count)
		expect_equal(radio.tracks.slice(count), [index], "REQ-7: %s moves %s" % [label, radio.player.name])


func _add(type: String, node_name: String) -> Variant:
	var node: Node = ClassDB.instantiate(type)
	node.name = node_name
	add_child(node)
	return node


func _command(type: AudioCommand.Command, channel: StringName = &"") -> AudioCommand:
	var command := AudioCommand.new()
	command.command = type
	command.channel = channel
	return command


## A list of silent songs that changes without a fade.
func _playlist(songs: int) -> AudioStreamPlaylist:
	var playlist := AudioStreamPlaylist.new()
	playlist.fade_time = 0.0
	for i: int in songs:
		playlist.add_stream(_silence())
	return playlist


## 30 seconds, so that no song ends by itself during a check.
func _silence() -> AudioStreamWAV:
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 44100
	var data := PackedByteArray()
	data.resize(30 * 44100 * 2)
	wav.data = data
	return wav


## Waits until the condition is true.
func _wait_until(condition: Callable) -> void:
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while not condition.call() and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame


## Waits until track_changed came more than count times.
func _wait_change(radio: Radio, count: int) -> void:
	var deadline: int = Time.get_ticks_msec() + TIMEOUT_MSEC
	while radio.tracks.size() <= count and Time.get_ticks_msec() < deadline:
		await get_tree().process_frame
