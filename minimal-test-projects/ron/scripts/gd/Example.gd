extends Node
## Example of RON: a Rust program wrote enemies.ron and boss.ron. The game loads them, changes `hp` and saves them,
## and the Rust program reads them again (../../rust/README.md).
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/RON

const FOLDER := "user://ron/gd/"


func _ready() -> void:
	DirAccess.make_dir_recursive_absolute(FOLDER)
	_change_plain_data()
	_change_own_class()
	_change_boss()
	_read_bevy_scene()
	print("Saved in ", ProjectSettings.globalize_path(FOLDER))
	get_tree().quit()


# Plain data: dictionaries and lists
func _change_plain_data() -> void:
	var enemies: Array = RONDeserializer.deserialize_from_file("res://ron/resources/enemies.ron")
	var orc: Dictionary = enemies[0]
	print(orc["name"], " has ", orc["hp"], " hp") # Orc has 12 hp
	print(orc["attack"]) # Fire(5) is { "$tuple": "Fire", "values": [5] }
	orc["hp"] = 15
	RONSerializer.serialize_to_file(FOLDER + "enemies_plain.ron", enemies)


# Your own class
func _change_own_class() -> void:
	var enemies: Array[RonEnemy] = []
	RONDeserializer.deserialize_from_file_into("res://ron/resources/enemies.ron", enemies)
	var orc := enemies[0]
	print(orc.name, " stands at ", orc.position, " and drops ", orc.loot[50]) # Orc stands at (4, 2) and drops Axe
	orc.hp = 15
	RONSerializer.serialize_to_file(FOLDER + "enemies_class.ron", enemies)


# A file with an extension: its first line is #![enable(unwrap_newtypes)]
func _change_boss() -> void:
	var file: RON = load("res://ron/resources/boss.ron")
	var boss: Dictionary = file.data.duplicate()
	boss["hp"] = 600
	# The new file needs the same first line, else Rust refuses it.
	var options := RONOptions.new()
	options.extensions = file.extensions
	RONSerializer.serialize_to_file(FOLDER + "boss.ron", boss, options)


# A scene of the Bevy engine: its entities have numbers as keys
func _read_bevy_scene() -> void:
	var scene: Dictionary = RONDeserializer.deserialize_from_file("res://ron/resources/bevy_scene.scn.ron")
	var components: Dictionary = scene["entities"][4294967297]["components"]
	print(components["bevy_ecs::name::Name"]) # joe
	print(components["world_serialization::ComponentA"]["y"]) # 2.0
