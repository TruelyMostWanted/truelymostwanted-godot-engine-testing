extends SettingsServer
## The settings of the game, with the look that the player chose. A game lists this script in
## Project Settings > Settings > General > Custom Servers, here Example.gd registers it.

# By path: the example of the settings servers has a global class of this name already.
const ResourceScript := preload("res://color-tokens/scripts/gd/game_settings_resource.gd")
const LOOK_HIGH_CONTRAST := 3


func _get_domain() -> StringName:
	return &"game"


func _create_settings() -> Resource:
	return ResourceScript.new()


func _apply(settings: Resource, names: PackedStringArray) -> void:
	if not "look" in names:
		return
	if settings.look == LOOK_HIGH_CONTRAST:
		# For this run only: the accessibility settings of the player stay as they are.
		AccessibilitySettingsServer.set_session_override(&"color_scheme", AccessibilitySettingsServer.COLOR_SCHEME_HIGH_CONTRAST_DARK)
		return
	AccessibilitySettingsServer.clear_session_override(&"color_scheme")
	ColorTokenServer.mode = settings.look
