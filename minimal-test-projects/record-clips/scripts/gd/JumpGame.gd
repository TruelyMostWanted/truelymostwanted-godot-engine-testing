extends Node2D
## The jump game of the guide Record clips, drawn as in the mockup and shared by both examples.
## The player jumps over the gap by itself, so every clip moves and has sound. The action jump jumps at once.
## The sound is a soft tone at each jump, or the song that the environment variable CLIP_TEST_SONG names (an MP3 file).

const SIZE := Vector2(344, 194)
const LEFT := 100.0
const RIGHT := 260.0
const STANDING := 146.0
const HEIGHT := 64.0
const JUMP_SECONDS := 1.2
const REST_SECONDS := 1.0
const MIX_RATE := 22050
const BEEP_SAMPLES := 3675
## Where the song starts, in seconds: past a quiet intro.
const SONG_FROM := 30.0

var _from := LEFT
var _to := RIGHT
var _time := 0.0
var _jumping := false
var _body := StyleBoxFlat.new()


func _ready() -> void:
	# The bar below the game is dark as in the mockup: the window shows this color behind it.
	RenderingServer.set_default_clear_color(Color("1d2229"))
	_body.bg_color = Color("478cbf")
	_body.set_corner_radius_all(6)
	$Jump.stream = _make_beep()
	if $Jump.stream is AudioStreamMP3:
		$Jump.play(SONG_FROM)


func _process(delta: float) -> void:
	_time += delta
	if _jumping and _time >= JUMP_SECONDS:
		_jumping = false
		_time = 0.0
		var start := _from
		_from = _to
		_to = start
	elif not _jumping and _time >= REST_SECONDS:
		_jump()
	queue_redraw()


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("jump") and not _jumping:
		_jump()


func _draw() -> void:
	var view := get_viewport_rect().size
	var zoom := maxf(view.x / SIZE.x, view.y / SIZE.y)
	draw_set_transform(Vector2((view.x - SIZE.x * zoom) / 2.0, view.y - SIZE.y * zoom), 0.0, Vector2(zoom, zoom))
	_draw_landscape()
	_draw_arc_of_dots()
	_draw_player()


func _draw_landscape() -> void:
	var top := Color("4a76c2")
	var bottom := Color("f3b47a")
	draw_polygon([Vector2.ZERO, Vector2(SIZE.x, 0), SIZE, Vector2(0, SIZE.y)], [top, top, bottom, bottom])
	draw_circle(Vector2(270, 60), 20.0, Color("ffe9a8"), true, -1.0, true)
	draw_colored_polygon([Vector2(0, 130), Vector2(60, 90), Vector2(120, 135), Vector2(190, 75), Vector2(260, 130),
			Vector2(344, 95), SIZE, Vector2(0, SIZE.y)], Color("5a5f8f"))
	for x: float in [0.0, 232.0]:
		draw_rect(Rect2(x, 160, 112, 34), Color("3e6b3a"))
		draw_rect(Rect2(x, 160, 112, 6), Color("7cc35c"))


func _draw_arc_of_dots() -> void:
	for i: int in 10:
		var x := 120.0 + 22.0 * i
		var weight := i / 9.0
		var center := Vector2(x, 80.0 + 0.0058 * (x - 230.0) * (x - 230.0))
		draw_circle(center, lerpf(2.0, 5.0, weight), Color(1, 1, 1, lerpf(0.15, 0.7, weight)), true, -1.0, true)


func _draw_player() -> void:
	var part := _time / JUMP_SECONDS if _jumping else 0.0
	var center := Vector2(lerpf(_from, _to, part), STANDING - HEIGHT * 4.0 * part * (1.0 - part))
	draw_style_box(_body, Rect2(center - Vector2(10, 12), Vector2(20, 24)))
	for eye: Vector2 in [Vector2(-4, -4), Vector2(5, -4)]:
		draw_circle(center + eye, 3.0, Color.WHITE, true, -1.0, true)
		draw_circle(center + eye + Vector2(1, 0), 1.25, Color("222222"), true, -1.0, true)


func _jump() -> void:
	_jumping = true
	_time = 0.0
	if $Jump.stream is AudioStreamWAV:
		$Jump.play()


## The song of CLIP_TEST_SONG, else a short rising tone, made here so that the example needs no sound file.
## The player Jump makes both quiet (-24 dB).
func _make_beep() -> AudioStream:
	var path: String = OS.get_environment("CLIP_TEST_SONG")
	if FileAccess.file_exists(path):
		var song: AudioStreamMP3 = AudioStreamMP3.load_from_file(path)
		song.loop = true
		song.loop_offset = SONG_FROM
		return song
	var data := PackedByteArray()
	data.resize(BEEP_SAMPLES * 2)
	var phase := 0.0
	for i: int in BEEP_SAMPLES:
		var part := float(i) / BEEP_SAMPLES
		phase += TAU * lerpf(220.0, 440.0, part) / MIX_RATE
		data.encode_s16(i * 2, int(sin(phase) * 32000.0 * (1.0 - part)))
	var beep := AudioStreamWAV.new()
	beep.format = AudioStreamWAV.FORMAT_16_BITS
	beep.mix_rate = MIX_RATE
	beep.data = data
	return beep
