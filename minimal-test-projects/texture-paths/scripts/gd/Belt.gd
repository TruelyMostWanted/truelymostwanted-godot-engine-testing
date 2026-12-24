extends Path2D
## The code of step 2 of the wiki guide: a box that moves with the belt.

@export var start := 120.0
@onready var band: TexturePath2D = $Band
@onready var box: PathFollow2D = $Box

func _process(_delta: float) -> void:
	box.progress = start + band.scroll_offset
