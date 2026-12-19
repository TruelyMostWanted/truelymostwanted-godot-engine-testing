extends Node
## Minimal example of Durations: the snippets of the wiki guide, in order.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Durations

# 1. Give the chest a duration
@export var wait_time := TimeSpan.from_hours(4)


func _ready() -> void:
	var big_chest := TimeSpan(0, 1, 30, 0, 0)
	print(wait_time, " and ", big_chest)

	# 2. Count down and compare
	var left := TimeSpan.from_hours(4)
	left.subtract_seconds(0.5)
	print(left <= TimeSpan())
	left = TimeSpan(0, 1, 10, 0, 0)
	left.minutes = 90
	left.hours += 1
	print(left)

	# 3. Change the duration of another node
	var chest := self
	chest.wait_time.hours = 4
	chest.wait_time -= TimeSpan.from_minutes(10)
	print(chest.wait_time)

	# 4. Show it to the player
	left = TimeSpan.from_minutes(90)
	print(left)
	print("%d h %d min" % [left.hours, left.minutes])
	print(left.total_minutes)
	print(left.format("hh:mm"))
	print(TimeSpan(0, 0, 1, 23, 456).format("mm:ss.fff"))

	# 5. Save it as text
	var json := JSON.stringify({ "wait_time": chest.wait_time.to_text() })
	var data: Dictionary = JSON.parse_string(json)
	chest.wait_time = TimeSpan.from_text(data["wait_time"])
	print(json)

	# 6. Measure a function
	var start := Time.get_ticks_usec()
	OS.delay_msec(2)
	var took := TimeSpan.from_microseconds(Time.get_ticks_usec() - start)
	print(took.total_milliseconds >= 2.0)
	get_tree().quit()
