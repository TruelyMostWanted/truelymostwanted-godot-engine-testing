extends FeatureTest
## Full API test of Texture Paths (TexturePath2D, TexturePath3D): shape, following, colors, moving, pause, shader data, wrong numbers.
## Same tests as scripts/cs/Test.cs. The picture itself is checked by the engine unit tests and the playtest.
## REQ-17 (a live audio texture) needs AudioSpectrumTexture (#928) and is not checked here.


func _run_tests() -> void:
	_test_defaults_2d()
	_test_defaults_3d()
	await _test_band_2d_follows_the_path()
	await _test_band_3d_follows_the_path()
	await _test_box_and_band_stay_together()
	await _test_several_bands()
	await _test_color_along_the_path()
	await _test_autoscroll_and_pause()
	await _test_same_speed()
	await _test_shader_data()
	await _test_closed_path()
	_test_wrong_numbers()


func _make_path_2d(points: PackedVector2Array) -> Path2D:
	var path := Path2D.new()
	path.curve = Curve2D.new()
	for point in points:
		path.curve.add_point(point)
	add_child(path)
	return path


func _make_path_3d(points: PackedVector3Array) -> Path3D:
	var path := Path3D.new()
	path.curve = Curve3D.new()
	for point in points:
		path.curve.add_point(point)
	add_child(path)
	return path


## The mesh of a 3D band, as the renderer has it. Empty without a mesh.
func _get_mesh_arrays(band: TexturePath3D) -> Array:
	if RenderingServer.mesh_get_surface_count(band.get_base()) == 0:
		return []
	return RenderingServer.mesh_surface_get_arrays(band.get_base(), 0)


func _wait_for_draw() -> void:
	await get_tree().process_frame
	await get_tree().process_frame


func _test_defaults_2d() -> void:
	var band := TexturePath2D.new()
	expect(ClassDB.is_parent_class(&"TexturePath2D", &"Line2D"), "TexturePath2D inherits Line2D")
	expect_equal(band.scroll_offset, 0.0, "2D: scroll_offset is 0 by default")
	expect_equal(band.autoscroll, 0.0, "2D: autoscroll is 0 by default")
	expect_equal(band.texture_mode, Line2D.LINE_TEXTURE_STRETCH, "2D: the texture lies once by default")
	expect_equal(band.default_color, Color.WHITE, "2D: the texture keeps its colors by default")
	expect_equal(band.texture_repeat, CanvasItem.TEXTURE_REPEAT_ENABLED, "2D: the texture may repeat by default")
	band.scroll_offset = 12.5
	band.autoscroll = -64.0
	expect_equal(band.scroll_offset, 12.5, "2D: scroll_offset set")
	expect_equal(band.autoscroll, -64.0, "2D: autoscroll set")
	band.free()


func _test_defaults_3d() -> void:
	var band := TexturePath3D.new()
	expect(ClassDB.is_parent_class(&"TexturePath3D", &"GeometryInstance3D"), "TexturePath3D inherits GeometryInstance3D")
	expect_equal(band.autoscroll, 0.0, "3D: autoscroll is 0 by default")
	expect_equal(band.color, Color.WHITE, "3D: color is white by default")
	expect_equal(band.color_gradient, null, "3D: no color_gradient by default")
	expect_equal(band.material, null, "3D: no own material by default")
	expect_equal(band.mesh_alignment, LineBase3D.MESH_ALIGNMENT_LOCAL, "3D: flat by default")
	expect_equal(band.scroll_offset, 0.0, "3D: scroll_offset is 0 by default")
	expect(band.shaded, "3D: lit by default")
	expect_equal(band.texture, null, "3D: no texture by default")
	expect_equal(band.tile_length, 0.0, "3D: tile_length is 0 by default")
	expect_equal(band.tiling_mode, LineBase3D.TILING_MODE_STRETCH, "3D: the texture lies once by default")
	expect_equal(band.width, 1.0, "3D: width is 1 by default")
	expect_equal(band.width_curve, null, "3D: no width_curve by default")

	var texture := PlaceholderTexture2D.new()
	var material := ShaderMaterial.new()
	var gradient := Gradient.new()
	var width_curve := Curve.new()
	band.autoscroll = -2.0
	band.color = Color.RED
	band.color_gradient = gradient
	band.material = material
	band.mesh_alignment = LineBase3D.MESH_ALIGNMENT_BILLBOARD
	band.scroll_offset = 1.5
	band.shaded = false
	band.texture = texture
	band.tile_length = 0.5
	band.tiling_mode = LineBase3D.TILING_MODE_TILE
	band.width = 2.0
	band.width_curve = width_curve
	expect_equal(band.autoscroll, -2.0, "3D: autoscroll set")
	expect_equal(band.color, Color.RED, "3D: color set")
	expect_equal(band.color_gradient, gradient, "3D: color_gradient set")
	expect_equal(band.material, material, "3D: material set")
	expect_equal(band.mesh_alignment, LineBase3D.MESH_ALIGNMENT_BILLBOARD, "3D: mesh_alignment set")
	expect_equal(band.scroll_offset, 1.5, "3D: scroll_offset set")
	expect(not band.shaded, "3D: shaded set")
	expect_equal(band.texture, texture, "3D: texture set")
	expect_equal(band.tile_length, 0.5, "3D: tile_length set")
	expect_equal(band.tiling_mode, LineBase3D.TILING_MODE_TILE, "3D: tiling_mode set")
	expect_equal(band.width, 2.0, "3D: width set")
	expect_equal(band.width_curve, width_curve, "3D: width_curve set")
	band.free()


func _test_band_2d_follows_the_path() -> void: # REQ-1, REQ-2
	var path := _make_path_2d([Vector2(0, 0), Vector2(100, 0)])
	var band := TexturePath2D.new()
	path.add_child(band)
	await _wait_for_draw()
	expect_equal(band.points, path.curve.get_baked_points(), "2D: the band has the points of the path")
	path.curve.set_point_position(1, Vector2(100, 50))
	await _wait_for_draw()
	expect_equal(band.points[-1], Vector2(100, 50), "2D: the band follows a moved point")
	var other := Curve2D.new()
	other.add_point(Vector2(0, 0))
	other.add_point(Vector2(0, 70))
	path.curve = other
	await _wait_for_draw()
	expect_equal(band.points[-1], Vector2(0, 70), "2D: the band follows another curve")
	path.free()


func _test_band_3d_follows_the_path() -> void: # REQ-1, REQ-2
	var path := _make_path_3d([Vector3(0, 0, 0), Vector3(0, 0, -10)])
	var band := TexturePath3D.new()
	band.width = 2.0
	path.add_child(band)
	await _wait_for_draw()
	expect(band.get_aabb().position.distance_to(Vector3(-1, 0, -10)) < 0.001, "3D: the band lies flat along the path (%s)" % band.get_aabb())
	path.curve.set_point_position(1, Vector3(0, 0, -20))
	await _wait_for_draw()
	expect(absf(band.get_aabb().size.z - 20.0) < 0.001, "3D: the band follows a moved point")
	path.curve = null
	await _wait_for_draw()
	expect(_get_mesh_arrays(band).is_empty(), "3D: without a curve nothing is drawn")
	path.free()


func _test_box_and_band_stay_together() -> void: # REQ-3
	var path := _make_path_2d([Vector2(0, 0), Vector2(100, 0), Vector2(100, 100)])
	var band := TexturePath2D.new()
	var box := PathFollow2D.new()
	box.cubic_interp = false
	path.add_child(band)
	path.add_child(box)
	path.curve.set_point_position(1, Vector2(150, 30))
	await _wait_for_draw()
	var largest := 0.0
	for step in 11:
		box.progress_ratio = step / 10.0
		var nearest := INF
		for i in range(1, band.points.size()):
			var point := Geometry2D.get_closest_point_to_segment(box.position, band.points[i - 1], band.points[i])
			nearest = minf(nearest, point.distance_to(box.position))
		largest = maxf(largest, nearest)
	expect(largest < 0.01, "a box is always on the band, also after a change of the path (%s)" % largest)
	path.free()


func _test_several_bands() -> void: # REQ-4
	var path := _make_path_3d([Vector3(0, 0, 0), Vector3(0, 0, -10)])
	var rails := TexturePath3D.new()
	var gravel := TexturePath3D.new()
	rails.position.y = 0.03
	gravel.width = 3.0
	path.add_child(rails)
	path.add_child(gravel)
	await _wait_for_draw()
	expect(not _get_mesh_arrays(rails).is_empty() and not _get_mesh_arrays(gravel).is_empty(), "one path has two bands")
	var rails_box := rails.global_transform * rails.get_aabb()
	var gravel_box := gravel.global_transform * gravel.get_aabb()
	# The height is read from the corners: the box of a flat mesh is at least 0.00001 thick.
	var rails_corners := Array(_get_mesh_arrays(rails)[Mesh.ARRAY_VERTEX])
	var gravel_corners := Array(_get_mesh_arrays(gravel)[Mesh.ARRAY_VERTEX])
	expect(is_equal_approx(rails_box.size.z, 10.0) and rails_corners.all(func(corner: Vector3) -> bool: return is_equal_approx((rails.global_transform * corner).y, 0.03)), "the picture of a band is moved up from the ground (%s)" % rails_box)
	expect(is_equal_approx(gravel_box.size.z, 10.0) and gravel_corners.all(func(corner: Vector3) -> bool: return is_zero_approx((gravel.global_transform * corner).y)), "the other band stays on the ground (%s)" % gravel_box)
	path.free()


func _test_color_along_the_path() -> void: # REQ-9
	var gradient := Gradient.new()
	gradient.set_color(0, Color.WHITE)
	gradient.set_color(1, Color.RED)
	var path := _make_path_3d([Vector3(0, 0, 0), Vector3(0, 0, -10)])
	var band := TexturePath3D.new()
	band.color_gradient = gradient
	path.add_child(band)
	await _wait_for_draw()
	var colors: PackedColorArray = _get_mesh_arrays(band)[Mesh.ARRAY_COLOR]
	expect(colors[0].is_equal_approx(Color.WHITE), "3D: the first color at the start")
	expect(colors[-1].is_equal_approx(Color.RED), "3D: the last color at the end")
	path.free()


func _test_autoscroll_and_pause() -> void: # REQ-12, REQ-15
	var path_2d := _make_path_2d([Vector2(0, 0), Vector2(100, 0)])
	var path_3d := _make_path_3d([Vector3(0, 0, 0), Vector3(0, 0, -10)])
	var belt := TexturePath2D.new()
	var rails := TexturePath3D.new()
	belt.process_mode = Node.PROCESS_MODE_PAUSABLE
	rails.process_mode = Node.PROCESS_MODE_PAUSABLE
	belt.autoscroll = 64.0
	rails.autoscroll = -2.0
	path_2d.add_child(belt)
	path_3d.add_child(rails)
	await get_tree().create_timer(0.2).timeout
	expect(belt.scroll_offset > 0.0, "2D: the belt runs forwards (%s)" % belt.scroll_offset)
	expect(rails.scroll_offset < 0.0, "3D: the texture runs backwards (%s)" % rails.scroll_offset)

	get_tree().paused = true
	var belt_offset := belt.scroll_offset
	var rails_offset := rails.scroll_offset
	await get_tree().create_timer(0.1).timeout
	expect_equal(belt.scroll_offset, belt_offset, "2D: a paused game stops the belt")
	expect_equal(rails.scroll_offset, rails_offset, "3D: a paused game stops the texture")
	get_tree().paused = false
	path_2d.free()
	path_3d.free()


func _test_same_speed() -> void: # REQ-13
	var path := _make_path_3d([Vector3(0, 0, 0), Vector3(0, 0, -10)])
	var band := TexturePath3D.new()
	var box := PathFollow3D.new()
	band.tiling_mode = LineBase3D.TILING_MODE_TILE
	band.tile_length = 4.0
	path.add_child(band)
	path.add_child(box)
	band.scroll_offset = 3.0
	box.progress = 3.0
	await _wait_for_draw()
	var uvs: PackedVector2Array = _get_mesh_arrays(band)[Mesh.ARRAY_TEX_UV]
	var u_at_box := uvs[0].x - box.position.z / 4.0
	expect(absf(u_at_box - roundf(u_at_box)) < 0.001, "the start of the texture moved with the box (%s)" % u_at_box)
	path.free()


func _test_shader_data() -> void: # REQ-16
	var path := _make_path_3d([Vector3(0, 0, 0), Vector3(0, 0, -10)])
	var band := TexturePath3D.new()
	band.material = ShaderMaterial.new()
	band.mesh_alignment = LineBase3D.MESH_ALIGNMENT_BILLBOARD
	path.add_child(band)
	await _wait_for_draw()
	var arrays := _get_mesh_arrays(band)
	var uvs: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV]
	expect(uvs[0].is_equal_approx(Vector2(0, 0)), "without a texture, UV starts at (0, 0)")
	expect(uvs[-1].is_equal_approx(Vector2(1, 1)), "without a texture, UV ends at (1, 1)")
	var custom: PackedFloat32Array = arrays[Mesh.ARRAY_CUSTOM0]
	expect(Vector3(custom[0], custom[1], custom[2]).is_equal_approx(Vector3(0, 0, -1)), "CUSTOM0 has the direction of the path")
	expect(is_equal_approx(absf(custom[3]), 0.5), "CUSTOM0 has the distance to the side")
	path.free()


func _test_closed_path() -> void:
	var path_2d := _make_path_2d([Vector2(0, 0), Vector2(100, 0), Vector2(100, 100), Vector2(0, 0)])
	var belt := TexturePath2D.new()
	path_2d.add_child(belt)
	var path_3d := _make_path_3d([Vector3(0, 0, 0), Vector3(10, 0, 0), Vector3(10, 0, 10), Vector3(0, 0, 0)])
	var rails := TexturePath3D.new()
	rails.tiling_mode = LineBase3D.TILING_MODE_TILE
	path_3d.add_child(rails)
	await _wait_for_draw()
	expect(belt.closed, "2D: a closed path closes the band")
	var uvs: PackedVector2Array = _get_mesh_arrays(rails)[Mesh.ARRAY_TEX_UV]
	var repeats := uvs[-1].x - uvs[0].x
	expect(absf(repeats - roundf(repeats)) < 0.001, "3D: a whole number of tiles on a closed path (%s)" % repeats)
	path_2d.free()
	path_3d.free()


func _test_wrong_numbers() -> void: # REQ-22
	print("  (the next errors are expected: numbers that are not finite)")
	var belt := TexturePath2D.new()
	belt.scroll_offset = 1.0
	belt.autoscroll = 2.0
	belt.scroll_offset = NAN
	belt.autoscroll = INF
	expect_equal(belt.scroll_offset, 1.0, "2D: scroll_offset keeps the old value")
	expect_equal(belt.autoscroll, 2.0, "2D: autoscroll keeps the old value")
	belt.width = -5.0
	expect_equal(belt.width, 0.0, "2D: a negative width counts as 0")
	belt.free()

	var rails := TexturePath3D.new()
	rails.width = 3.0
	rails.tile_length = 4.0
	rails.scroll_offset = 1.0
	rails.autoscroll = 2.0
	rails.width = NAN
	rails.tile_length = INF
	rails.scroll_offset = -INF
	rails.autoscroll = NAN
	rails.color = Color(NAN, 1.0, 1.0)
	expect_equal(rails.width, 3.0, "3D: width keeps the old value")
	expect_equal(rails.tile_length, 4.0, "3D: tile_length keeps the old value")
	expect_equal(rails.scroll_offset, 1.0, "3D: scroll_offset keeps the old value")
	expect_equal(rails.autoscroll, 2.0, "3D: autoscroll keeps the old value")
	expect_equal(rails.color, Color.WHITE, "3D: color keeps the old value")
	rails.width = -1.0
	rails.tile_length = -1.0
	expect_equal(rails.width, 0.0, "3D: a negative width counts as 0")
	expect_equal(rails.tile_length, 0.0, "3D: a negative tile_length counts as 0")
	rails.free()
