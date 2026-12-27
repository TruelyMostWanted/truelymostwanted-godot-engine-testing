extends CanvasLayer
## Shows the chosen seconds, what changes into what, and how far it is.

const CHOSEN := Color(1.0, 0.78, 0.36)
const NOT_CHOSEN := Color(0.75, 0.78, 0.84, 0.75)

@onready var _looks: Label = $Change/Lines/Top/Looks
@onready var _time: Label = $Change/Lines/Top/Time
@onready var _bar: ProgressBar = $Change/Lines/Bar
@onready var _cause: Label = $Change/Lines/Cause


func _ready() -> void:
	show_tour(false)


func show_choice(index: int) -> void:
	for i: int in 3:
		$Seconds.get_child(i).modulate = CHOSEN if i == index else NOT_CHOSEN


## No change runs.
func show_look(title: String) -> void:
	_looks.text = title
	_time.text = ""
	_bar.value = 0.0
	_cause.text = "Space or the forest starts the next change"


func show_change(from: String, to: String, cause: String) -> void:
	_looks.text = "%s  »  %s" % [from, to]
	_cause.text = cause


func show_progress(elapsed: float, duration: float) -> void:
	_time.text = "%.1f / %.0f s" % [elapsed, duration]
	_bar.value = elapsed / duration


func show_tour(is_on: bool) -> void:
	$Tour.visible = is_on


## Black at once, until fade() takes it away.
func cover() -> void:
	$Fade.color.a = 1.0


## 1 is black, 0 is clear. Wait for it with await.
func fade(alpha: float) -> void:
	var tween := create_tween()
	tween.tween_property($Fade, "color:a", alpha, 0.5)
	await tween.finished
