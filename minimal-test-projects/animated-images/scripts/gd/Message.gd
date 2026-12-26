extends HBoxContainer
## One message of the chat: the example of the wiki guide.


func _ready() -> void:
	$Request.request_completed.connect(_on_request_completed)


func _on_request_completed(result: int, code: int, headers: PackedStringArray, body: PackedByteArray) -> void:
	var emote := AnimatedImage.load_from_buffer(body)
	if emote == null:
		$Text.text = "This picture cannot be shown."
		return
	$Emote.texture = AnimatedImageTexture.create_from_animated_image(emote)
