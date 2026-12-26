extends Node2D
## Example of Device Notifications: steps 2 to 5 of the wiki guide in one farm.
## Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Device-Notifications


# Step 2, "Plant"
func plant_carrots() -> void:
	if not DeviceNotificationServer.is_scheduling_supported():
		return

	if DeviceNotificationServer.get_permission_state() == DeviceNotificationServer.PERMISSION_STATE_NOT_ASKED:
		DeviceNotificationServer.request_permission()
		await DeviceNotificationServer.permission_answered

	var error := DeviceNotificationServer.schedule_notification(
			"farm/carrots", tr("Your carrots are ripe"), tr("12 plants are waiting."), TimeSpan.from_hours(4))
	if error == ERR_UNAUTHORIZED:
		$HUD/Hint.text = tr("Switch on messages in the settings of your phone.")


# Step 3, "Harvest"
func harvest() -> void:
	DeviceNotificationServer.cancel_notification("farm/carrots")


func start_new_game() -> void:
	DeviceNotificationServer.cancel_all_notifications()


func print_planned() -> void:
	for id in DeviceNotificationServer.get_scheduled_ids():
		print(id) # farm/carrots


# Step 4
func _ready() -> void:
	DeviceNotificationServer.notification_opened.connect(_on_notification_opened)
	# Step 5: the market opens as soon as the player looks at another window.
	get_window().focus_exited.connect(open_market)
	if DisplayServer.get_name() == "headless":
		play_without_window()


func _on_notification_opened(id: String) -> void:
	$HUD/Tapped.text = "Tapped: %s" % id
	if id == "farm/carrots":
		$Camera2D.position = $CarrotField.position


# Step 5
func open_market() -> void:
	if DeviceNotificationServer.is_supported() and not get_window().has_focus():
		DeviceNotificationServer.show_notification("farm/market", "The market opens", "Sell your carrots for the next 10 minutes.")


# Without a window nothing is sent: call every step once.
func play_without_window() -> void:
	print("Messages are supported: ", DeviceNotificationServer.is_supported())
	plant_carrots()
	print_planned()
	open_market()
	harvest()
	start_new_game()
	get_tree().quit()
