extends Node
## Minimal example of Scene Notifications: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Scene-Notifications


# 1. Name your notifications: each name stands here once.
class VillageNotifications:
	static var DAY := SceneNotificationServer.register_notification(&"village/day")
	static var NIGHT := SceneNotificationServer.register_notification(&"village/night")


# Stands for the autoload of the guide.
class World:
	static var is_night := false


# 2. React in the lamp.
class Lamp extends PointLight2D:
	# 6. Build a lamp at night: it asks for the state.
	func _ready() -> void:
		enabled = World.is_night

	func _notification(what: int) -> void:
		if what == VillageNotifications.NIGHT:
			enabled = true
		elif what == VillageNotifications.DAY:
			enabled = false


class Bakery extends StaticBody2D:
	var is_open := true

	func _notification(what: int) -> void:
		if what == VillageNotifications.NIGHT:
			is_open = false
		elif what == VillageNotifications.DAY:
			is_open = true


func _ready() -> void:
	# The village of the guide.
	var market := Node2D.new()
	market.name = "Market"
	add_child(market)
	var lamp := Lamp.new()
	lamp.name = "Lamp1"
	market.add_child(lamp)
	var bakery := Bakery.new()
	bakery.name = "Bakery"
	bakery.add_to_group(&"shops")
	market.add_child(bakery)
	var music := AudioStreamPlayer.new()
	music.name = "NightMusic"
	add_child(music)
	print("Day: lamp on ", lamp.enabled, ", bakery open ", bakery.is_open)

	# 3. Tell everyone.
	sunset()
	print("Night: lamp on ", lamp.enabled, ", bakery open ", bakery.is_open)

	# 4. Tell only some of them.
	print("Subtree: ", SceneNotificationServer.send_to_subtree($Market, VillageNotifications.NIGHT))
	print("Group: ", SceneNotificationServer.send_to_group(&"shops", VillageNotifications.NIGHT))
	# The guide tells the class "Animal"; this village has no animals, an engine class works as well.
	print("Type: ", SceneNotificationServer.send_to_type("PointLight2D", VillageNotifications.NIGHT))

	# 5. Spread it over several frames. The guide tells 100 nodes per frame, this small village one.
	SceneNotificationServer.send_to_all(VillageNotifications.DAY)
	SceneNotificationServer.notification_sent.connect(_on_notification_sent)
	SceneNotificationServer.send_to_all(VillageNotifications.NIGHT, 1)
	print("First frame: lamp on ", lamp.enabled, ", bakery open ", bakery.is_open)
	await SceneNotificationServer.notification_sent
	print("All told: lamp on ", lamp.enabled, ", bakery open ", bakery.is_open)

	# 6. Build a lamp at night.
	World.is_night = true
	var new_lamp := Lamp.new()
	market.add_child(new_lamp)
	print("New lamp on: ", new_lamp.enabled)

	# 7. Save it or send it to other players.
	var text := SceneNotificationServer.get_notification_name(VillageNotifications.NIGHT)
	var number := SceneNotificationServer.register_notification(text)
	print(text, " is the same number: ", number == VillageNotifications.NIGHT)
	get_tree().quit()


func sunset() -> void:
	var told := SceneNotificationServer.send_to_all(VillageNotifications.NIGHT)
	print(told, " nodes know that it is night")


func _on_notification_sent(notification: int, node_count: int) -> void:
	if notification == VillageNotifications.NIGHT:
		$NightMusic.play()
		print("Night music starts, ", node_count, " nodes were told")
