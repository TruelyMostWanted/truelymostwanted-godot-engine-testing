extends PanelContainer
## 10. Give it your look: one carrot message, it counts by itself. Same as scripts/cs/CarrotToast.cs.

var toast: ToastMessage


func _ready() -> void:
	ToastServer.toast_repeated.connect(_on_toast_repeated)
	toast.changed.connect(_on_toast_changed, CONNECT_DEFERRED)  # A thread may change the text.
	_on_toast_changed()


func _on_toast_changed() -> void:
	_show_count(ToastServer.get_repeat_count(toast))


func _on_toast_repeated(repeated: ToastMessage, count: int) -> void:
	if repeated == toast:
		_show_count(count)


func _show_count(count: int) -> void:
	$Text.text = toast.text if count < 2 else "%s\n+%d" % [toast.text, count]
