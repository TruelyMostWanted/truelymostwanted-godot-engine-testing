@tool
extends EditorProperty
## Step 10 of the guide: a row for the inspector. An EditorInspectorPlugin adds it with add_property_editor().

var edit := BitmaskEdit.new()


func _init() -> void:
	edit.names_setting = "game/targets"
	edit.names_visible = true
	edit.unnamed_bits_visible = false
	edit.columns = 2
	edit.value_changed.connect(_on_edit_value_changed)
	add_child(edit)
	add_focusable(edit)


func _update_property() -> void:
	edit.value = get_edited_object()[get_edited_property()]


func _on_edit_value_changed(value: int) -> void:
	emit_changed(get_edited_property(), value)
