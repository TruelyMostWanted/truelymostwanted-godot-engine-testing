extends Node
## Minimal example of Skill Trees Quests And Recipes: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Skill-Trees-Quests-And-Recipes

var playback := FlowGraphPlayback.new()


func _ready() -> void:
	# Skill tree
	var skills := load_needs("res://skill-trees-quests-and-recipes/data/skills.json")
	var learned: Array[String] = ["strike"]
	print("Missing for Fortress: ", ", ".join(Needs.get_missing(skills, "fortress", learned)))
	print("Skills to learn now: ", ", ".join(Needs.get_open(skills, learned)))

	# Which quests are open
	var quests := load_needs("res://skill-trees-quests-and-recipes/data/quests.json")
	print("Open after the sword: ", ", ".join(Needs.get_open(quests, ["find_sword"])))
	print("Open after sword and tournament: ", ", ".join(Needs.get_open(quests, ["find_sword", "win_tournament"])))

	# Steps inside one quest
	playback.node_waiting.connect(_on_step)
	playback.finished.connect(_on_finished)
	playback.start(load("res://skill-trees-quests-and-recipes/data/royal_sword.tres"))
	playback.advance_to_exit("done") # The sword is found.

	# Save the quest
	ResourceSaver.save(playback.get_state(), "user://royal_sword.tres")
	playback.set_state(load("user://royal_sword.tres"))
	playback.advance_to_exit("thief")
	DirAccess.remove_absolute("user://royal_sword.tres")

	# Crafting recipe
	var list: Array[Recipe] = []
	JSONDeserializer.deserialize_from_file_into("res://skill-trees-quests-and-recipes/data/recipes.json", list)
	var recipes := {}
	for recipe in list:
		recipes[recipe.id] = recipe.materials
	print("Mistake in the recipes: ", Needs.find_mistake(recipes)) # Nothing, all is well.
	var amounts := Recipe.get_amounts(recipes, "sword", 2)
	for item in amounts:
		print("Two swords take ", item, ": ", amounts[item])
	print("Order of the work: ", ", ".join(Needs.get_missing(recipes, "sword")))

	# Star map
	var jumps: Array[Jump] = []
	JSONDeserializer.deserialize_from_file_into("res://skill-trees-quests-and-recipes/data/jumps.json", jumps)
	var map := StarMap.new()
	for jump in jumps:
		map.add_jump(jump.from, jump.to, jump.fuel)
	print("Cheapest way: ", ", ".join(map.get_route("Sol", "Deneb")))
	map.remove_jump("Vega", "Rigel") # A closed gate, the file stays as it is.
	print("Way with the closed gate: ", ", ".join(map.get_route("Sol", "Deneb")))

	# When something goes wrong
	print("A circle: ", Needs.find_mistake({ "strike": ["charge"], "charge": ["strike"] }))
	print("A wrong id: ", Needs.find_mistake({ "fortress": ["chrage"] }))
	get_tree().quit()


# The shared script: load a file and check it at once
func load_needs(path: String) -> Dictionary:
	var entries: Array[Unlockable] = []
	JSONDeserializer.deserialize_from_file_into(path, entries)
	var needs := {}
	for entry in entries:
		needs[entry.id] = entry.needs
	var mistake := Needs.find_mistake(needs)
	if mistake:
		push_error(path, ": ", mistake)
		return {}
	return needs


func _on_step(_node_id: int, step: FlowNode) -> void:
	print("Quest step: ", step.text, " ", ", ".join(step.exits))


func _on_finished(_end_node_id: int) -> void:
	print("The quest is over.")
