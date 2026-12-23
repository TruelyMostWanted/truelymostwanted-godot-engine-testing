extends Node2D
## Minimal example of Node Tags: a fire tower shoots at flying or burning enemies, but never at a boss.
## This node is the tower. Its targets (flying and burning) and the tags of the enemies are picked in the inspector.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Node-Tags

@export_flags_node_tags var targets: int

var hot_or_high := Node.get_node_tag_mask(["flying", "burning"])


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
	$Knight.set_node_tag("burning", true)
	shoot()
	print("Flying and burning: ", get_tree().get_nodes_with_all_tags(targets).size())

	# 8. Save tags in a save game: names, because JSON rounds very large numbers.
	var json := JSON.stringify({"tags": Node.get_node_tag_names($Knight.node_tags)})
	print(json)
	var data: Dictionary = JSON.parse_string(json)
	$Knight.node_tags = 0
	for tag: String in data["tags"]:
		$Knight.set_node_tag(tag, true)
	print("Loaded: ", Node.get_node_tag_names($Knight.node_tags))

	get_tree().quit()


func check(enemy: Node) -> void:
	print(enemy.has_any_node_tag(hot_or_high))  # flies or burns
	print(enemy.has_all_node_tags(hot_or_high))  # flies and burns


func shoot() -> void:
	for enemy in get_tree().get_nodes_with_any_tag(targets):
		if not enemy.has_node_tag("boss"):
			fire_at(enemy)


func fire_at(enemy: Node) -> void:
	print("The tower shoots at ", enemy.name)
