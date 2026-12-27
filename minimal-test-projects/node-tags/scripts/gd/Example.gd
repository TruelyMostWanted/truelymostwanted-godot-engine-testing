extends Node2D
## Minimal example of Node Tags: a fire tower shoots at flying or burning enemies, but never at a boss.
## This node is the tower. Its targets (flying and burning) and the tags of the enemies are picked in the inspector.
## In a window it shows the game in three pictures, again and again. Without a window it prints and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Node-Tags

## How long one picture stays.
const SECONDS := 3.0

@export_flags_node_tags var targets: int

var hot_or_high := Node.get_node_tag_mask(["flying", "burning"])
var shots: Array[Node2D] = []
var bold := FontVariation.new()


func _ready() -> void:
	# 3. Check one tag.
	for enemy: Node in get_children():
		if enemy.has_node_tag("boss"):
			print(enemy.name, ": This one is tough.")

	# 4. Check several tags at once.
	check($Bat)

	# 6. Find all targets.
	shoot()

	# 7. Change a tag in the game: the knight catches fire.
	var knight: Node = $Knight
	knight.set_node_tag("burning", true)
	shoot()
	print("Flying and burning: ", get_tree().get_nodes_with_all_tags(targets).size())

	# 8. Save tags in a save game: names, because JSON rounds very large numbers.
	var json := JSON.stringify({"tags": Node.get_node_tag_names(knight.node_tags)})  # {"tags":["enemy","burning"]}
	print(json)
	var data: Dictionary = JSON.parse_string(json)
	knight.node_tags = 0
	for tag: String in data["tags"]:
		knight.set_node_tag(tag, true)
	print("Loaded: ", Node.get_node_tag_names(knight.node_tags))

	if DisplayServer.get_name() == "headless":
		get_tree().quit()
	else:
		play()


# The three pictures of the game. The third one has no targets chosen.
func play() -> void:
	var chosen := targets
	while true:
		await picture(chosen, false)
		await picture(chosen, true)
		await picture(0, false)


func picture(picked: int, burning: bool) -> void:
	targets = picked
	$Knight.set_node_tag("burning", burning)
	shots.clear()
	shoot()
	queue_redraw()
	await get_tree().create_timer(SECONDS).timeout


func _draw() -> void:
	bold.base_font = ThemeDB.fallback_font
	bold.variation_embolden = 0.6
	var orb := Vector2(480, 492)
	draw_rect(Rect2(-2000, -2000, 5000, 5000), Color("4a5d45"))
	draw_rect(Rect2(-2000, 92, 5000, 300), Color("6f624e"))
	for enemy: Node2D in get_children():
		var at := enemy.position
		var radius := 60.0 if enemy.has_node_tag("boss") else 40.0
		if enemy.has_node_tag("flying"):
			for side: int in [-1, 1]:
				draw_colored_polygon([at + Vector2(side * (radius + 40), -36), at + Vector2(side * (radius + 32), 12), at + Vector2(side * (radius - 2), 0)], enemy.self_modulate)
		draw_circle(at, radius, enemy.self_modulate, true, -1.0, true)
		draw_circle(at + Vector2(-12, -6), 6, Color("111111"), true, -1.0, true)
		draw_circle(at + Vector2(12, -6), 6, Color("111111"), true, -1.0, true)
		if enemy in shots:
			for i in 16:
				draw_arc(at, radius + 15, TAU * i / 16, TAU * (i + 0.55) / 16, 6, Color("ffb13d"), 7.0, true)
		if enemy.has_node_tag("burning"):
			var flame: PackedVector2Array = [Vector2(-18, -32), Vector2(-18, -58), Vector2(-5, -81), Vector2(-2, -63), Vector2(16, -49), Vector2(17, -32)]
			draw_colored_polygon(Transform2D(0.0, at) * flame, Color("ff8a3c"))
		write(enemy.name, at.x, at.y + radius + 48, 30, Color.WHITE, bold)
		write(", ".join(Node.get_node_tag_names(enemy.node_tags)), at.x, at.y + radius + 82, 25, Color("e0e6dc"))
	for enemy in shots:
		draw_line(orb, Vector2(lerpf(enemy.position.x, orb.x, 0.125), 362), Color("db8d3e"), 8.0, true)
	draw_rect(Rect2(432, 528, 96, 68), Color("7c7468"))
	draw_rect(Rect2(416, 500, 128, 32), Color("968c7d"))
	draw_circle(orb, 22, Color("ff8a3c"), true, -1.0, true)
	write(name, orb.x, 636, 30, Color.WHITE, bold)


func write(text: String, x: float, y: float, size: int, color: Color, font: Font = ThemeDB.fallback_font) -> void:
	draw_string(font, Vector2(x - 150, y), text, HORIZONTAL_ALIGNMENT_CENTER, 300, size, color)


func check(enemy: Node) -> void:
	print(enemy.has_any_node_tag(hot_or_high))   # flies or burns
	print(enemy.has_all_node_tags(hot_or_high))  # flies and burns


func shoot() -> void:
	for enemy in get_tree().get_nodes_with_any_tag(targets):
		if not enemy.has_node_tag("boss"):
			fire_at(enemy)


func fire_at(enemy: Node) -> void:
	print("The tower shoots at ", enemy.name)
	shots.append(enemy)
