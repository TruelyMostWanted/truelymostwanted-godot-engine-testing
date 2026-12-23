extends Node
## Measures AudioStreamPad: the sound starts in the frame of the press without a file, and 16 pads against 16 players.
## The time of the players is the baseline. Expected: same frame, 0 files, at most 1.2 times.
## Expected and measured values: the Measurements section of the wiki guide and issue #929.

const PADS: int = 16
const ROUNDS: int = 300
const BANK_FILE: String = "user://measure_bank.tres"

var _pads: Array[AudioStreamPad] = []
var _players: Array[AudioStreamPlayer] = []


func _ready() -> void:
	print("engine: ", Engine.get_version_info().string, ", debug build: ", OS.is_debug_build())
	var bank: SoundBank = _load_bank_without_file()
	for _i: int in PADS:
		var pad := AudioStreamPad.new()
		pad.sound_bank = bank
		pad.sound_names = ["kick"]
		add_child(pad)
		_pads.append(pad)
		var player := AudioStreamPlayer.new()
		player.stream = bank.sounds[&"kick"]
		add_child(player)
		_players.append(player)
	await get_tree().process_frame
	_measure_start()
	await _measure_time()
	get_tree().quit()


## Saves a bank with 1 second of silence, loads it and deletes the file: a pad that reads it again cannot play.
func _load_bank_without_file() -> SoundBank:
	var data := PackedByteArray()
	data.resize(44100 * 2)
	var sound := AudioStreamWAV.new()
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.mix_rate = 44100
	sound.data = data
	var sounds: Dictionary[StringName, AudioStream] = { &"kick": sound }
	var bank := SoundBank.new()
	bank.sounds = sounds
	ResourceSaver.save(bank, BANK_FILE)
	var loaded: SoundBank = ResourceLoader.load(BANK_FILE, "", ResourceLoader.CACHE_MODE_IGNORE)
	DirAccess.remove_absolute(BANK_FILE)
	return loaded


func _measure_start() -> void:
	var frame: int = Engine.get_process_frames()
	_pads[0].press()
	print("first press: plays ", _pads[0].is_playing(), ", frames later: ", Engine.get_process_frames() - frame, ", the file of the bank exists: ", FileAccess.file_exists(BANK_FILE))
	_pads[0].stop()


## Both loops in every round, in turn first. The first round makes the players of the pads and does not count.
func _measure_time() -> void:
	var pad_times: Array[int] = []
	var player_times: Array[int] = []
	for i: int in ROUNDS + 1:
		var pads_usec: int = 0
		var players_usec: int = 0
		if i % 2 == 0:
			pads_usec = _press_pads()
			players_usec = _play_players()
		else:
			players_usec = _play_players()
			pads_usec = _press_pads()
		if i > 0:
			pad_times.append(pads_usec)
			player_times.append(players_usec)
		for pad: AudioStreamPad in _pads:
			pad.stop()
		for player: AudioStreamPlayer in _players:
			player.stop()
		await get_tree().process_frame
	pad_times.sort()
	player_times.sort()
	@warning_ignore("integer_division")
	var middle: int = ROUNDS / 2
	print("baseline, ", PADS, " calls of AudioStreamPlayer.play(): median ", player_times[middle], " us, best ", player_times[0], " us")
	print(PADS, " pads pressed in one frame: median ", pad_times[middle], " us, best ", pad_times[0], " us")
	print("ratio of the medians: ", snappedf(float(pad_times[middle]) / player_times[middle], 0.01), " (expected at most 1.2)")


func _press_pads() -> int:
	var start: int = Time.get_ticks_usec()
	for pad: AudioStreamPad in _pads:
		pad.press()
	return Time.get_ticks_usec() - start


func _play_players() -> int:
	var start: int = Time.get_ticks_usec()
	for player: AudioStreamPlayer in _players:
		player.play()
	return Time.get_ticks_usec() - start
