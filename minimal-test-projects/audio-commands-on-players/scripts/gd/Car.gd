extends Node3D
## Steps 4 and 6 of the guide Audio Commands On Players: a car radio with one player and two speakers. Click the car to get in and out.

@export var commands: AudioCommands

# Step 4: fade a speaker.
func enter_car() -> void:
	$Outside.execute(commands.find_command(&"speaker_down"))
	$Inside.execute(commands.find_command(&"speaker_up"))

func leave_car() -> void:
	$Outside.execute(commands.find_command(&"speaker_up"))
	$Inside.execute(commands.find_command(&"speaker_down"))

# Step 6: change the station with a transition.
func _on_rock_pressed() -> void:
	$Radio.execute(commands.find_command(&"station_rock"))

func _ready() -> void:
	%Rock.pressed.connect(_on_rock_pressed)
	%Door.toggled.connect(_on_door_toggled)

func _on_door_toggled(inside: bool) -> void:
	if inside:
		enter_car()
	else:
		leave_car()

func _process(_delta: float) -> void:
	%OutsideBar.value = $Outside.volume_db
	%InsideBar.value = $Inside.volume_db
	%OutsideValue.text = "%d dB" % roundi($Outside.volume_db)
	%InsideValue.text = "%d dB" % roundi($Inside.volume_db)
	if $Inside.volume_db == -80.0:
		%Caption.text = "The song comes from the speaker on the roof."
	elif $Outside.volume_db == -80.0:
		%Caption.text = "The song comes from the speaker inside."
	else:
		%Caption.text = "Half way both are quiet, the song goes on."
