extends Label
## A scene for the overlay with a script that asks for the values itself.


func _ready() -> void:
	text = "%s, %s" % [ScreenshotOverlayServer.get_value("Level"), ScreenshotOverlayServer.get_value("project")]
