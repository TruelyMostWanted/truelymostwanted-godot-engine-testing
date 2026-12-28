extends Node
## One test per way to pass (_passes_...) and to fail (_fails_...). The failures are wanted.
## Example.gd runs them and prints what the run says. MarkedTests.cs has the same tests in C#.

signal opened
signal never_opened

static var _first_id: int = 0

var _is_ready: bool = false
var _uses: int = 0


func _ready() -> void:
	_is_ready = true


# --- REQ-1, REQ-2, REQ-3: the mark, the name and the returned value ---

@test("True is a pass")
func _passes_true() -> bool:
	return true


@test("OK is a pass")
func _passes_ok() -> Error:
	return OK


@test
func _passes_without_name() -> bool:
	return true


@test("A static test needs no object")
static func _passes_static() -> bool:
	return true


@test("False is a failure")
func _fails_false() -> bool:
	return false


@test("An Error is a failure")
func _fails_error() -> Error:
	return ERR_FILE_CANT_OPEN


# --- REQ-4: errors of the script ---

@test("A broken rule is a failure")
func _fails_assert() -> bool:
	var size: int = 21
	assert(size == 20, "The bag has %d items, not 20." % size)
	return true


@test("An error in a called function is a failure")
func _fails_in_called_function() -> bool:
	_check_slot(99)
	return true


func _check_slot(slot: int) -> void:
	assert(slot < 20, "Slot %d is too high." % slot)


@test("A message alone is no failure")
func _passes_push_error() -> bool:
	push_error("Slot 99 does not exist.")
	return true


# --- REQ-5: waiting ---

@test("Wait for frames")
func _passes_frames() -> bool:
	var start: int = Engine.get_process_frames()
	for _i: int in 5:
		await get_tree().process_frame
	return Engine.get_process_frames() - start >= 5


@test("Wait for a signal")
func _passes_signal() -> bool:
	opened.emit.call_deferred()
	await opened
	return true


@test("Wait for a timer")
func _passes_timer() -> bool:
	var start: int = Time.get_ticks_msec()
	await get_tree().create_timer(0.1).timeout
	return Time.get_ticks_msec() > start


@test("An error after waiting is a failure")
func _fails_after_waiting() -> bool:
	await get_tree().process_frame
	assert(_uses == 1, "The door is still closed.")
	return true


# --- REQ-6: the time limit of project.godot ---

@test("Waiting too long is a failure")
func _fails_waits_too_long() -> bool:
	await never_opened
	return true


@test("The next test starts after the time limit")
func _passes_after_time_limit() -> bool:
	return true


# --- REQ-7: every test gets a new object ---

@test("The object is in the tree and ready")
func _passes_ready() -> bool:
	return _is_ready and is_inside_tree()


@test("A new object, first test")
func _passes_new_object_first() -> bool:
	_uses += 1
	_first_id = get_instance_id()
	return _uses == 1


@test("A new object, second test")
func _passes_new_object_second() -> bool:
	_uses += 1
	return _uses == 1 and _first_id != 0 and not is_instance_id_valid(_first_id)
