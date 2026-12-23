extends ToastView
## 10. Give it your look: the carrot scene for information, the usual look for the rest. Same as scripts/cs/FarmToasts.cs.

const CARROT_TOAST = preload("res://toasts/ui/carrot_toast.tscn")


func _create_toast_control(toast: ToastMessage) -> Control:
	if toast.kind != ToastMessage.KIND_INFO:
		return null  # the usual look
	var control := CARROT_TOAST.instantiate()
	control.get_node("Text").text = toast.text
	return control
