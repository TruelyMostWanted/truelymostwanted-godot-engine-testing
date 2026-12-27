# quest_step.gd
@tool
class_name QuestStep extends FlowNode
## A step of a quest. It waits until the game continues through one of its exits.

@export var text: String
@export var exits: PackedStringArray = PackedStringArray(["done"]):
	set(value):
		exits = value
		notify_ports_changed()


func _get_title() -> String:
	return text


func _get_input_ports() -> Array[FlowPort]:
	return [_port("in")]


func _get_output_ports() -> Array[FlowPort]:
	var ports: Array[FlowPort] = []
	for exit in exits:
		ports.append(_port(exit))
	return ports


func _enter(_playback: FlowGraphPlayback) -> FlowGraphPlayback.EnterResult:
	return FlowGraphPlayback.ENTER_RESULT_WAIT


func _port(port_name: String) -> FlowPort:
	var port := FlowPort.new()
	port.name = port_name
	port.kind = FlowPort.PORT_KIND_FLOW
	return port
