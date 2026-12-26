extends CheckBox
## 8. Let the player decide


func _ready() -> void:
	button_pressed = ScreenshotOverlayServer.enabled
	toggled.connect(func(on: bool): ScreenshotOverlayServer.enabled = on)
