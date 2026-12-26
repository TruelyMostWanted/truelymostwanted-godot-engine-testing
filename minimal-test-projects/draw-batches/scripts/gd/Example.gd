extends Control
## Minimal example of Draw Batches: the star map of the wiki guide, with a switch for the batch and the number of draw calls.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Draw-Batches

var stars: PackedVector2Array = []
var dust: PackedVector2Array = []


func _ready() -> void:
	# The same map at every start.
	seed(935)
	for i in 500:
		stars.append(Vector2(20 + randf() * (size.x - 90), 20 + randf() * (size.y - 50)))
	for i in 100:
		dust.append(Vector2(randf() * size.x, randf() * size.y))
	%UseBatch.toggled.connect(func(_pressed: bool) -> void: queue_redraw())
	# With a window the map stays open to try the switch.
	if DisplayServer.get_name() == "headless":
		await draw
		print("Stars drawn without a batch: ", stars.size())
		# The signal comes while the node still draws: a redraw counts only from the next frame on.
		await get_tree().process_frame
		%UseBatch.button_pressed = true
		await draw
		print("Stars drawn with a batch: ", stars.size())
		get_tree().quit()


func _process(_delta: float) -> void:
	# 1. Look at the draw calls: the same number as "Total Draw Calls" in the tab Monitors
	%DrawCalls.text = "Draw calls: %d" % Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)


func _draw() -> void:
	# Only filled rectangles: Godot joins them already, also without a batch
	for place in dust:
		draw_rect(Rect2(place, Vector2(2, 2)), Color(1, 1, 1, 0.3))
	# 2. Put the shapes into a batch
	if %UseBatch.button_pressed:
		draw_batch_start()
	for star in stars:
		draw_circle(star, 6.0, Color.GOLD)
		# 4. Give every ring a width
		draw_circle(star, 9.0, Color.WHITE, false, 2.0)
		draw_rect(Rect2(star + Vector2(-10, 12), Vector2(20, 4)), Color.LIME_GREEN)
	if %UseBatch.button_pressed:
		draw_batch_end()
	# 3. Draw text after the shapes
	for i in stars.size():
		draw_string(ThemeDB.fallback_font, stars[i] + Vector2(12, 5), "Star %d" % i, HORIZONTAL_ALIGNMENT_LEFT, -1, 10)
