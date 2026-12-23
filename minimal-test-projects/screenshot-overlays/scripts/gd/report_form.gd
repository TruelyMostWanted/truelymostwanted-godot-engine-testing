extends PanelContainer
## 7. Show the lines in a bug form


func open() -> void:
	var image := ScreenshotServer.capture_viewport()
	if image == null:
		return
	ScreenshotOverlayServer.draw_overlay(image)
	$Rows/Frame/Picture.texture = ImageTexture.create_from_image(image)
	$Rows/Info.text = ScreenshotOverlayServer.make_overlay_text()
	show()
