extends Control
## The slot of the class page of TextureRect: an icon that is in memory shows at once, else the placeholder.

@export var placeholder: Texture2D


func show_item(icon_path: String) -> void:
	if not $Icon.set_cached_texture(icon_path):
		$Icon.texture = placeholder
