extends VBoxContainer
## 5. Use a scene of your own: a script of the scene asks for a value


func _ready() -> void:
	$WebIcon.visible = ScreenshotOverlayServer.get_value("os") == "Web"
