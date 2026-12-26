extends SceneTree
## Measurement of Video Playlists (REQ-2, REQ-4, REQ-30, REQ-31). Prints one table row per case: Expected | Measured.
## Run it from the repository folder, with the paths of two WebM films of 1280 x 720 pixels and 24 pictures per second:
##   godot --headless --fixed-fps 60 --path unit-test-projects/video-playlists --script res://scripts/gd/measure_playlists.gd -- <film A> <film B>
## With --headless it measures the times. The headless renderer keeps no picture of a film, so the frames without a picture
## are counted in a run with a window: the same line with --audio-driver Dummy instead of --headless.
## The films are too large for the repository. They are made with ffmpeg, 8 seconds each:
##   ffmpeg -f lavfi -i testsrc2=s=1280x720:r=24 -t 8 -c:v libvpx-vp9 -b:v 2M a.webm
##   ffmpeg -f lavfi -i mandelbrot=s=1280x720:r=24 -t 8 -c:v libvpx-vp9 -b:v 5M b.webm
## The time per picture is the time of all frames, minus the same number of frames without a player, over the pictures of the films.

const PICTURES_PER_SECOND := 24.0
const FRAMES_PER_SECOND := 60.0

var _film_a: VideoStream
var _film_b: VideoStream


func _initialize() -> void:
	var paths: PackedStringArray = OS.get_cmdline_user_args()
	if paths.size() != 2:
		printerr("The measurement needs two films, see the comment in the script.")
		quit(1)
		return
	_film_a = load(paths[0])
	_film_b = load(paths[1])
	if _film_a == null or _film_b == null:
		quit(1)
		return
	var build: String = "debug" if OS.is_debug_build() else "release"
	await process_frame # The root is not in the tree before.
	print("%s, %s, %s build" % [OS.get_name(), OS.get_processor_name(), build])
	print("| Case | Expected | Measured |")
	print("|---|---|---|")
	if DisplayServer.get_name() == "headless":
		await _measure_times()
	else:
		await _measure_pictures()
	quit()


func _measure_pictures() -> void:
	print("| Frames without a picture between two films | 0 | %d |" % await _count_empty_frames(_list([_film_a, _film_b]), false, 1))
	print("| Frames without a picture when a WebM list repeats | 0 | %d |" % await _count_empty_frames(_list([_film_a, _film_b]), false, 2))
	print("| Frames without a picture when `loop` of the player repeats a film | baseline first | %d |" % await _count_empty_frames(_film_a, true, 1))
	var repeated: VideoStreamPlaylist = _list([_film_a])
	repeated.loop_track = true
	print("| Frames without a picture when one film of a list repeats | 0 | %d |" % await _count_empty_frames(repeated, false, 1))


func _measure_times() -> void:
	var time_a: float = await _measure_time(_film_a, [_film_a])
	var time_b: float = await _measure_time(_film_b, [_film_b])
	var both: VideoStreamPlaylist = _list([_film_a, _film_b])
	both.loop = false
	var time_of_list: float = await _measure_time(both, [_film_a, _film_b])
	print("| Player without a list, film A, per picture | 2.1 ms | %.2f ms |" % time_a)
	print("| Player without a list, film B, per picture | 3.0 ms | %.2f ms |" % time_b)
	print("| List that cuts, both films, per picture | at most 3.0 ms | %.2f ms |" % time_of_list)


## Looks at the frames around the end of a film. The first change is the end of the first film.
func _count_empty_frames(stream: VideoStream, loop: bool, change: int) -> int:
	var player := _add_player(stream)
	player.loop = loop
	player.play()
	await process_frame
	var empty: int = 0
	for i: int in change:
		player.stream_position = player.get_stream_length() - 1.0
		for frame: int in int(FRAMES_PER_SECOND * 2.0):
			await process_frame
			if i == change - 1 and _is_empty(player.get_video_texture()):
				empty += 1
	player.free()
	return empty


func _is_empty(texture: Texture2D) -> bool:
	var image: Image = texture.get_image() if texture != null else null
	return image == null or image.is_empty() or image.get_pixel(image.get_width() / 2, image.get_height() / 2).a < 0.99


## In ms per picture, until the player is finished.
func _measure_time(stream: VideoStream, films: Array[VideoStream]) -> float:
	var player := _add_player(stream)
	player.play()
	await process_frame
	var pictures: float = 0.0
	for film: VideoStream in films:
		pictures += _get_length(film) * PICTURES_PER_SECOND
	var frames: int = 0
	var start: int = Time.get_ticks_usec()
	while player.is_playing():
		await process_frame
		frames += 1
	var time: int = Time.get_ticks_usec() - start
	player.free()

	start = Time.get_ticks_usec()
	for i: int in frames:
		await process_frame
	time -= Time.get_ticks_usec() - start
	return time / 1000.0 / pictures


## A film tells its length only after it is opened.
func _get_length(film: VideoStream) -> float:
	var player := _add_player(film)
	var length: float = player.get_stream_length()
	player.free()
	return length


func _list(films: Array[VideoStream]) -> VideoStreamPlaylist:
	var list := VideoStreamPlaylist.new()
	list.streams = films
	return list


func _add_player(stream: VideoStream) -> VideoStreamPlayer:
	var player := VideoStreamPlayer.new()
	player.stream = stream
	root.add_child(player)
	return player
