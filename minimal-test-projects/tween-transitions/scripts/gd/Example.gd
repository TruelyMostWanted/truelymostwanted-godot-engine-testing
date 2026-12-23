extends Node2D
## Minimal example of Tween Transitions: the house of the wiki guide. Walk to the door or the stairs with the arrow
## keys, Escape quits to the title (here: the house). Without a window it plays itself and quits.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Tween-Transitions

const TITLE := "res://tween-transitions/scenes/example_gd.tscn"

var _leaving := false


func _ready() -> void:
	if not get_tree().root.has_node(^"PlaceName"):
		get_tree().root.add_child.call_deferred(PlaceName.new())
	if has_node(^"BackDoor"):
		$BackDoor.body_entered.connect(_on_back_door_entered)
	if not has_node(^"Door"):
		return
	$Door.body_entered.connect(_on_door_entered)
	$Stairs.body_entered.connect(_on_stairs_entered.bind($Stairs))
	$StairsDown.body_entered.connect(_on_stairs_entered.bind($StairsDown))
	$Ui/Switch.button_pressed = AccessibilitySettingsServer.is_reducing_motion()
	$Ui/Switch.toggled.connect(AccessibilitySettingsServer.set_reduce_motion)
	if DisplayServer.get_name() == "headless":
		_play()


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed(&"ui_cancel") and not _leaving:
		_leaving = true
		$Player.stop()
		get_tree().paused = true
		quit_to_title()


func quit_to_title() -> void:
	var tween := get_tree().create_tween()
	tween.set_pause_mode(Tween.TWEEN_PAUSE_PROCESS)
	var step := tween.tween_transition_screen(TITLE)
	step.set_covered_callback(end_pause)
	tween.tween_callback(_on_leave_ended.bind(step))


func end_pause() -> void:
	get_tree().paused = false


## After an error (another transition runs, the scene cannot be loaded) the player is still here: the game goes on.
func _on_leave_ended(step: TransitionScreenTweener) -> void:
	if step.get_error() != OK:
		end_pause()
		_leaving = false


func _on_door_entered(_body: Node2D) -> void:
	if not _leaving:
		_leaving = true
		$Player.stop()
		var step: TransitionScreenTweener = $Door.leave_house()
		await step.finished # Not reached after a scene change: this node is gone then.
		_on_leave_ended(step)


func _on_stairs_entered(_body: Node2D, stairs: Node) -> void:
	$Player.stop()
	stairs.climb()


func _on_back_door_entered(_body: Node2D) -> void:
	if _leaving:
		return
	_leaving = true
	$Player.stop()
	var tween := get_tree().create_tween()
	var step := tween.tween_transition_screen(TITLE)
	tween.tween_callback(func() -> void:
		PlaceName.show_name("House" if step.get_error() == OK else "The door is stuck."))
	tween.tween_callback(_on_leave_ended.bind(step))


func _play() -> void:
	await get_tree().create_timer(0.2).timeout
	$Stairs.climb()
	await get_tree().create_timer(1.5).timeout
	$Door.leave_house()
