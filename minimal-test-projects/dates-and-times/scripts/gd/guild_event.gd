class_name GuildEvent
extends Node
## Guild event of the guide Dates and Times, steps 1 to 7: a start, a countdown and what a game does with it.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Dates-And-Times

# 1. Give the event a start
@export var starts_at := DateTime(2026, 12, 24, 18, 30, 0)

var coins: int = 0

# 5. Give a daily reward
var last_visit: DateTime  # empty on the first visit

@onready var label: Label = $Label


func _ready() -> void:
	if get_tree().current_scene != self:
		return  # The menu of steps 8 to 11 only uses the event.

	var season_end := DateTime.from_parts(2026, 12, 31, 23, 0, 0, DateTime.UTC)
	print("Season end: ", season_end)

	# 2. Compare and count down: see _process()
	await get_tree().process_frame
	await get_tree().process_frame
	print("Countdown: ", label.text)

	# 3. Show it to the player
	print(starts_at)                                        # 2026-12-24T18:30:00+01:00
	print(starts_at.hour)                                   # 18
	print(starts_at.weekday == Time.WEEKDAY_THURSDAY)       # true
	print(starts_at.format("dddd, d MMMM yyyy, HH:mm"))     # Thursday, 24 December 2026, 18:30
	print(starts_at.format("MMMM d, h:mm tt"))              # December 24, 6:30 PM
	print(starts_at.format("HH:mm", DateTime.UTC))          # 17:30

	# 4. Move it or repeat it
	starts_at.hour = 20                 # 24 December, 20:30
	starts_at.change_date(2027, 3, 31)  # 31 March 2027, 20:30
	print("Moved: ", starts_at)
	starts_at.add_days(1)    # tomorrow, 18:30, also when the clocks change
	starts_at.add_months(1)  # 31 January becomes 28 or 29 February
	starts_at += TimeSpan.from_hours(24)  # exactly 24 hours
	print("Repeated: ", starts_at)

	# 5. Give a daily reward
	give_daily_reward()
	give_daily_reward()
	print("Coins: ", coins)

	# 6. Save it as text
	var json := JSON.stringify({"starts_at": starts_at.to_text(DateTime.UTC)})  # such as {"starts_at":"2026-12-24T17:30:00Z"}
	var data: Dictionary = JSON.parse_string(json)
	starts_at = DateTime.from_text(data["starts_at"])
	print(json)

	# 7. Work with Unix time and .NET (.NET: see GuildEvent.cs)
	var file := FileAccess.open("user://save.dat", FileAccess.WRITE)
	file.store_string("saved game")
	file.close()
	var changed := DateTime.from_unix_time(FileAccess.get_modified_time("user://save.dat"))
	print(changed.unix_time)  # seconds since 1970, such as 1798133400.0
	DirAccess.remove_absolute("user://save.dat")

	# 8 to 11: the menu
	add_child((load("res://dates-and-times/scenes/event_menu_gd.tscn") as PackedScene).instantiate())
	await get_tree().process_frame
	get_tree().quit()


# 2. Compare and count down
func _process(_delta: float) -> void:
	var left := starts_at - DateTime.now()  # a TimeSpan
	if left <= TimeSpan():
		return  # The event has started.
	label.text = "%d days, %s" % [left.days, left.format("hh:mm:ss")]


# 5. Give a daily reward
func give_daily_reward() -> void:
	var today := DateTime.now().start_of_day()
	if last_visit.start_of_day() < today:
		coins += 100
	last_visit = DateTime.now()
