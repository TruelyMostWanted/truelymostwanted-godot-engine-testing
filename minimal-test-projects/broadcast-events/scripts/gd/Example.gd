extends Control
## Minimal example of Broadcast Events: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Broadcast-Events
## The arena is one script: the root holds the functions that the guide spreads over enemy, score, boss bar and quest.

var points := 0
var event_name: StringName
var left := 0
var count := 0

@onready var score: Label = $Score/Points
@onready var progress: Label = $Quest/Progress
@onready var bar: ProgressBar = $Boss/Bar
@onready var health: Label = $Boss/Health
@onready var message: Label = $Message


func _ready() -> void:
	# The senders are plain nodes, the circles on the screen stay when a sender is freed.
	var goblin: Node = $Enemies/Goblin
	var orc: Node = $Enemies/Orc
	var boss: Node = $Enemies/Troll
	var other_troll: Node = $Enemies/OtherTroll

	# Step 2: listen to an event.
	EventServer.add_listener(&"enemy/defeated", _on_enemy_defeated)

	# Step 3: listen to one sender, to one event and to everything it sends.
	EventServer.add_listener(&"boss/health_changed", _on_health_changed, boss)
	EventServer.add_sender_listener(boss, _on_boss_event)

	# Step 4: hear everything.
	EventServer.event_emitted.connect(_on_event_emitted)

	# Step 5: wait for an event from a file, here with the text of the file.
	start(JSON.parse_string('{"event": "enemy/defeated", "count": 3}'))

	# Step 1: send events. The bar ignores the other troll.
	EventServer.emit(self, &"wave/started", 1)
	await pause()
	EventServer.emit(other_troll, &"boss/health_changed", 50)
	await pause()
	EventServer.emit(boss, &"boss/health_changed", 140)
	await pause()
	die(goblin)
	await pause()
	die(orc)
	await pause()
	EventServer.emit(boss, &"boss/health_changed", 0)
	die(boss)
	await pause()

	# Step 8: send from a thread. The scene of this example stands for the level.
	EventServer.add_listener(&"level/loaded", _on_level_loaded)
	WorkerThreadPool.add_task(func() -> void:
		var level := load("res://broadcast-events/scenes/example_gd.tscn")
		EventServer.emit(null, &"level/loaded", level))


## Waits one second, so that each change can be seen. Without a window it does not wait.
func pause() -> void:
	await get_tree().create_timer(0.0 if DisplayServer.get_name() == "headless" else 1.0).timeout


# Step 1: the enemy sends its points.
func die(enemy: Node) -> void:
	EventServer.emit(enemy, &"enemy/defeated", 10)
	enemy.queue_free()


# Step 2: add the points and fade the circle of the enemy.
func _on_enemy_defeated(sender: Object, _event: StringName, payload: int) -> void:
	points += payload
	score.text = str(points)
	get_node(NodePath(sender.name)).modulate.a = 0.25


# Step 3: the bar follows its own troll.
func _on_health_changed(_sender: Object, _event: StringName, payload: int) -> void:
	bar.value = payload
	health.text = "%d / 200" % payload


func _on_boss_event(_sender: Object, event: StringName, payload: Variant) -> void:
	print("boss: ", event, " ", payload)


# Step 4: print every event and show two of them in the message line.
func _on_event_emitted(sender: Object, event: StringName, payload: Variant) -> void:
	print(event, " ", payload)
	if event == &"wave/started":
		message.text = "Wave %d" % payload
	elif event == &"enemy/defeated":
		message.text = "%s defeated, %d points" % [sender.name, payload]


# Step 5: the script does not have to know the name of the event.
func start(data: Dictionary) -> void:
	event_name = data["event"]
	left = data["count"]
	count = left
	EventServer.add_listener(event_name, _on_event)


func _on_event(_sender: Object, _event: StringName, _payload: Variant) -> void:
	left -= 1
	progress.text = "%d of %d" % [count - left, count]
	if left == 0:
		EventServer.remove_listener(event_name, _on_event)
		EventServer.emit(self, &"quest/advanced")


func _on_level_loaded(_sender: Object, _event: StringName, payload: PackedScene) -> void:
	print("main thread: ", OS.get_thread_caller_id() == OS.get_main_thread_id(), " ", payload != null)
	# Step 9: remove all listeners of an object, as for one that goes back into a pool.
	# Here all listeners belong to this node, so it removes its own. The signal of step 4 stays connected.
	print("removed: ", EventServer.remove_all_listeners(self))
	# The other troll is still there. Nobody counts its points any more.
	EventServer.emit($Enemies/OtherTroll, &"enemy/defeated", 10)
	print("points: ", points)
	if DisplayServer.get_name() == "headless":
		get_tree().quit()
