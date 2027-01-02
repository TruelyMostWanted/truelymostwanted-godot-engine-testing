# Ten cars share one tuning, the green car has its own copy. Click a button and look at the cars.
# Without a window the scene goes through all buttons by itself and ends.
# Same as scripts/cs/Example.cs.
# Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Shared-Vehicle-Tuning
#
# To try in the editor:
# - Open resources/car.tscn and click "Create Vehicle Data" at the car: it drives on with the same values.
# - Click a wheel: it shows the set it drives with, and which one. "Create Wheel Data" gives it a set of its own.
# - Change resources/tuning.tres and play: all cars but the green one drive with it.
extends Node3D

const CAR: PackedScene = preload("res://shared-vehicle-tuning/resources/car.tscn") # Without data: each wheel has its own values.
const TUNING := "res://shared-vehicle-tuning/resources/tuning.tres" # Its rear set is a file of its own, rear.tres.

var tuning: VehicleData = load(TUNING)
var cars: Array[VehicleBody3D] = [] # The ten with the same tuning.
var own_car: VehicleBody3D
var lost_wheel: VehicleWheel3D
var checks := 0
var failed := 0


func _ready() -> void:
	build_ground()
	for i in 10:
		var car := add_car(CAR.instantiate(), i)
		car.vehicle_data = tuning
		cars.append(car)
	own_car = add_car(CAR.instantiate(), 10)
	own_car.vehicle_data = tuning.duplicate() # Separates the sets too, also rear.tres.
	(own_car.get_node("Body") as MeshInstance3D).material_override = color(Color.SEA_GREEN)
	build_buttons()
	if DisplayServer.get_name() == "headless":
		await go_through_all()
		print("== shared-vehicle-tuning, GDScript: %d checks, %d failed" % [checks, failed])
		get_tree().quit(1 if failed else 0)


func add_car(car: VehicleBody3D, place: int) -> VehicleBody3D:
	car.position = Vector3(4.0 * place - 20.0, 0.6, 0)
	add_child(car)
	return car


func stiffness_for_all(stiffness: float) -> void:
	tuning.wheels.suspension_stiffness = stiffness
	tuning.rear_wheels.suspension_stiffness = stiffness


func stiffness_for_own_car(stiffness: float) -> void:
	own_car.vehicle_data.wheels.suspension_stiffness = stiffness
	own_car.vehicle_data.rear_wheels.suspension_stiffness = stiffness


func drive(car: VehicleBody3D) -> void:
	car.brake = 0
	car.engine_force = 1500


func stop(car: VehicleBody3D) -> void:
	car.engine_force = 0
	car.brake = 30


# A flat: a set only for this wheel, all else of it stays as in the shared one.
func make_flat() -> void:
	var wheel: VehicleWheel3D = cars[3].get_node("FrontLeft")
	var flat: VehicleWheelData = wheel.get_used_wheel_data().duplicate()
	flat.wheel_rest_length = 0.02
	wheel.wheel_data = flat


func repair_flat() -> void:
	(cars[3].get_node("FrontLeft") as VehicleWheel3D).wheel_data = null


func lose_wheel() -> void:
	if lost_wheel == null:
		lost_wheel = cars[4].get_node("FrontLeft")
		cars[4].remove_child(lost_wheel)


func add_wheel_again() -> void:
	if lost_wheel != null:
		lost_wheel.position = Vector3(0.8, 0, 1.3)
		cars[4].add_child(lost_wheel)
		lost_wheel = null


func take_data_away() -> void:
	cars[5].vehicle_data = null


func give_data_back() -> void:
	cars[5].vehicle_data = tuning


# A car with wheels at these places, from the front to the rear. It is not driven here.
func sides(places: PackedVector2Array) -> String:
	var car := VehicleBody3D.new()
	car.vehicle_data = tuning
	for place in places:
		var wheel := VehicleWheel3D.new()
		wheel.position = Vector3(place.x, 0, place.y)
		car.add_child(wheel)
	car.position.y = 50
	add_child(car)
	var result := ""
	for wheel: VehicleWheel3D in car.get_children():
		result += "R" if wheel.get_used_wheel_data() == tuning.rear_wheels else "F"
	car.queue_free()
	return result


func go_through_all() -> void:
	await wait(6)
	for car in cars: # In Jolt Physics a car does not fall asleep by itself.
		car.sleeping = true
	await wait(1)
	check(cars.slice(1).all(func(car: VehicleBody3D) -> bool: return car.sleeping), "the cars are parked and sleep")
	var heights := cars.map(func(car: VehicleBody3D) -> float: return car.position.y)
	var own_height := own_car.position.y

	drive(cars[0])
	await wait(1)
	stiffness_for_all(100)
	var jump := 0.0
	for i in 60:
		var before := cars[0].position.y
		await get_tree().physics_frame
		jump = maxf(jump, absf(cars[0].position.y - before))
	check(jump < 0.02, "the car that drives changes without a jump, at most %.4f m per step" % jump)
	var risen := 0
	for i in range(1, 10):
		risen += 1 if cars[i].position.y > heights[i] + 0.02 else 0
	check(risen == 9, "%d of 9 parked cars stand higher at once" % risen)
	check(is_equal_approx(own_car.position.y, own_height), "the car with its own copy stays")
	stiffness_for_own_car(20)
	await wait(2)
	check(own_car.position.y < own_height - 0.02, "its own copy changes it")
	check(tuning.wheels.suspension_stiffness == 100 and tuning.rear_wheels.suspension_stiffness == 100, "and not the shared tuning with rear.tres")

	drive(cars[2])
	stop(cars[0])
	await wait(2)
	check(cars[0].linear_velocity.length() < 0.1 and cars[2].linear_velocity.length() > 2, "one car brakes, the other one drives on")
	stop(cars[2])

	make_flat()
	await wait(2)
	check(cars[3].global_basis.y.angle_to(Vector3.UP) > 0.02, "the car with a flat leans")
	check(sets_of(cars[3]) == "WFRR", "only the wheel with the flat has another set: " + sets_of(cars[3]))
	repair_flat()
	check(sets_of(cars[3]) == "FFRR", "the flat is repaired")

	tuning.rear_wheels = null
	check(sets_of(cars[5]) == "FFFF", "without a rear set all wheels take the same one")
	tuning.rear_wheels = load("res://shared-vehicle-tuning/resources/rear.tres")
	take_data_away()
	check(sets_of(cars[5]) == "----", "without data the wheels use their own values")
	await wait(3)
	check(cars[5].position.y < cars[6].position.y - 0.02, "and the car stands lower with them")
	give_data_back()
	check(sets_of(cars[5]) == "FFRR", "the data are back")

	lose_wheel()
	check(sets_of(cars[4]) == "FRR", "a lost wheel changes nothing for the others: " + sets_of(cars[4]))
	add_wheel_again()
	check(sets_of(cars[4]) == "FRRF", "the new wheel takes the front set: " + sets_of(cars[4]))

	check(sides([Vector2(0, 1), Vector2(0.8, -1), Vector2(-0.8, -1)]) == "FRR", "three wheels")
	check(sides([Vector2(1, 3), Vector2(-1, 3), Vector2(1, 0.001), Vector2(-1, -0.001), Vector2(1, -3), Vector2(-1, -3)]) == "FFRRRR", "six wheels, the middle axle exactly in the middle")
	check(sides([Vector2(1, 0), Vector2(-1, 0), Vector2(1, -3), Vector2(-1, -3)]) == "FFRR", "the origin at the front axle")

	var copy := PackedScene.new()
	var unchanged: VehicleBody3D = CAR.instantiate()
	var created := unchanged.create_vehicle_data()
	check(created.wheels.suspension_stiffness == 25 and created.rear_wheels == null, "create_vehicle_data() takes the values of the wheels")
	copy.pack(unchanged)
	unchanged.free()
	DirAccess.make_dir_recursive_absolute("user://shared-vehicle-tuning")
	ResourceSaver.save(copy, "user://shared-vehicle-tuning/gd_car.tscn")
	var text := FileAccess.get_file_as_string("user://shared-vehicle-tuning/gd_car.tscn")
	check(text.contains("suspension_stiffness = 25.0") and not text.contains("wheel_data") and not text.contains("wheel_axle") and not text.contains("vehicle_data"), "a car from before is saved without a new line")


# One letter per wheel: W its own set, F for all wheels, R the rear set, - its own values.
func sets_of(car: VehicleBody3D) -> String:
	var result := ""
	for child in car.get_children():
		var wheel := child as VehicleWheel3D
		if wheel == null:
			continue
		var used := wheel.get_used_wheel_data()
		if used == null:
			result += "-"
		elif used == wheel.wheel_data:
			result += "W"
		else:
			result += "R" if used == car.vehicle_data.rear_wheels else "F"
	return result


func wait(seconds: float) -> void:
	for i in int(seconds * Engine.physics_ticks_per_second):
		await get_tree().physics_frame


func check(good: bool, what: String) -> void:
	checks += 1
	failed += 0 if good else 1
	print("PASS " if good else "FAIL ", what)


func build_buttons() -> void:
	var column := VBoxContainer.new()
	column.position = Vector2(24, 24)
	add_child(column)
	var actions := {
		"All ten cars: hard springs": stiffness_for_all.bind(100.0),
		"All ten cars: soft springs": stiffness_for_all.bind(20.0),
		"Green car: hard springs": stiffness_for_own_car.bind(100.0),
		"Green car: soft springs": stiffness_for_own_car.bind(20.0),
		"Car 1: drive": func() -> void: drive(cars[0]),
		"Car 1: brake": func() -> void: stop(cars[0]),
		"Car 4: a flat": make_flat,
		"Car 4: repair it": repair_flat,
		"Car 5: lose a wheel": lose_wheel,
		"Car 5: put it on again": add_wheel_again,
		"Car 6: take the data away": take_data_away,
		"Car 6: give them back": give_data_back,
	}
	for text: String in actions:
		var button := Button.new()
		button.text = text
		button.alignment = HORIZONTAL_ALIGNMENT_LEFT
		button.pressed.connect(actions[text])
		column.add_child(button)


func build_ground() -> void:
	var ground := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	shape.shape = WorldBoundaryShape3D.new()
	ground.add_child(shape)
	var mesh := MeshInstance3D.new()
	mesh.mesh = PlaneMesh.new()
	(mesh.mesh as PlaneMesh).size = Vector2(400, 400)
	mesh.material_override = color(Color.DIM_GRAY)
	ground.add_child(mesh)
	add_child(ground)
	var light := DirectionalLight3D.new()
	light.rotation_degrees = Vector3(-50, 30, 0)
	add_child(light)
	var camera := Camera3D.new()
	add_child(camera)
	camera.look_at_from_position(Vector3(0, 9, 24), Vector3.ZERO)


func color(albedo: Color) -> StandardMaterial3D:
	var material := StandardMaterial3D.new()
	material.albedo_color = albedo
	return material
