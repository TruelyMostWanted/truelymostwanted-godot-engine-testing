extends Node
## Measurement of AudioSpectrumTexture: the time per drawn frame with 0, 1 and 8 textures, next to one run of AudioEffectSpectrumAnalyzer.
## Expected: at most 2 runs of the analyzer per texture and frame. Not a check, it always ends with exit code 0.
##
## Run it headless, there the frames are drawn by hand and the mixer steps have a fixed length:
##   godot --headless --path unit-test-projects/audio-spectrum-texture res://scenes/measure_gd.tscn

const MIX_RATE := 44100
const EFFECTS := 64
const MIXER_STEPS := 60
const FRAMES := 40
## One step of the mixer without a sound card has 4096 samples, one run of the analyzer with FFT_SIZE_1024 takes 2048.
const RUNS_PER_STEP := 2


func _ready() -> void:
	var player := AudioStreamPlayer.new()
	player.stream = _create_tone(1000)
	add_child(player)
	player.play()

	# Baseline first: the same number of cheap effects, so that only the work of the analyzer is left.
	var cheap := await _measure_mixer_step(AudioEffectAmplify.new())
	var analyzers := await _measure_mixer_step(AudioEffectSpectrumAnalyzer.new())
	var run := (analyzers - cheap) / (EFFECTS * RUNS_PER_STEP)

	# 8 frames per second: every drawn frame has new samples, so every texture calculates.
	Engine.max_fps = 8
	var without := await _measure_frame(0)
	print("| Case | Expected | Measured |")
	print("|---|---|---|")
	print("| One run of the analyzer | baseline | %.1f us |" % run)
	print("| Frame without a texture | baseline | %.1f us |" % without)
	for count: int in [1, 8]:
		var added := await _measure_frame(count) - without
		print("| Frame with %d textures | at most %.1f us more (2 runs each) | %.1f us more (%.2f runs each) |" % [count, 2.0 * run * count, added, added / run / count])

	var texture := AudioSpectrumTexture.new()
	for i in 16:
		await _draw_frame()
	var loudest := 0.0
	for x in texture.width:
		loudest = maxf(loudest, texture.get_image().get_pixel(x, 0).r)
	print("| Pure tone at full volume | 0.97 to 1.0 | %.3f |" % loudest)
	print("Debug build: %s, processor: %s" % [OS.is_debug_build(), OS.get_processor_name()])
	get_tree().quit()


func _create_tone(frequency: int) -> AudioStreamWAV:
	var data := PackedByteArray()
	data.resize(MIX_RATE * 2)
	for i in MIX_RATE:
		data.encode_s16(i * 2, int(sin(TAU * frequency * i / MIX_RATE) * 32767.0))
	var tone := AudioStreamWAV.new()
	tone.format = AudioStreamWAV.FORMAT_16_BITS
	tone.mix_rate = MIX_RATE
	tone.loop_mode = AudioStreamWAV.LOOP_FORWARD
	tone.loop_end = MIX_RATE
	tone.data = data
	return tone


func _draw_frame() -> int:
	await get_tree().process_frame
	var begin := Time.get_ticks_usec()
	RenderingServer.force_draw(false)
	return Time.get_ticks_usec() - begin


## Microseconds from one step of the mixer to the next. The mixer sleeps a fixed time after each step, the rest is its work.
func _measure_mixer_step(effect: AudioEffect) -> float:
	for i in EFFECTS:
		AudioServer.add_bus_effect(0, effect)
	var steps := -5 # The first ones do not count.
	var begin := 0
	var before := AudioServer.get_time_since_last_mix()
	while steps < MIXER_STEPS:
		await get_tree().process_frame
		var now := AudioServer.get_time_since_last_mix()
		if now < before:
			steps += 1
			if steps == 0:
				begin = Time.get_ticks_usec()
		before = now
	var time := float(Time.get_ticks_usec() - begin) / MIXER_STEPS
	for i in EFFECTS:
		AudioServer.remove_bus_effect(0, 0)
	return time


## Microseconds of one drawn frame, the median.
func _measure_frame(count: int) -> float:
	var textures: Array[AudioSpectrumTexture] = []
	for i in count:
		textures.append(AudioSpectrumTexture.new())
	for i in 5:
		await _draw_frame()
	var times: Array[int] = []
	for i in FRAMES:
		times.append(await _draw_frame())
	times.sort()
	return times[FRAMES >> 1]
