extends SceneTree
## Writes the invented town resources/town.osm and resources/broken.osm (the same file with a cut end).
## Run: godot --headless --path unit-test-projects/city-maps -s res://tools/make_town.gd
## town.osm.pbf is the same town: osmium cat resources/town.osm -o resources/town.osm.pbf --overwrite
## No real data. 40 streets, 200 houses, a lake with an island, two schools (place and area), a park, a bakery.
## Coordinates are integers in units of 1e-7 degrees: the file is the same on every computer.

# The town hall is at 47.0, 9.0. One meter is about 90 units to the north and 132 units to the east.
const LATITUDE: int = 470000000
const LONGITUDE: int = 90000000
const NORTH: int = 90
const EAST: int = 132
const GRID: int = 20
const SPACING: int = 60
const WEST: int = -600
const HOUSES: int = 200

var _nodes: PackedStringArray = []
var _ways: PackedStringArray = []


func _init() -> void:
	for row: int in GRID:
		for column: int in GRID:
			_node(WEST + column * SPACING, WEST + row * SPACING)
	_node(0, 0, {"amenity": "townhall", "name": "Town Hall"})
	_node(210, 150, {"amenity": "school", "name": "Hill School"})
	_node(-90, 30, {"shop": "bakery", "name": "Corner Bakery"})
	_streets()
	_area(-52, -52, 44, 44, {"amenity": "school", "name": "Lake School"})
	_area(8, 8, 44, 44, {"leisure": "park", "name": "Town Park"})
	_houses()
	var outer := _ring([[620, -80], [660, -160], [840, -160], [900, -80], [900, 80], [840, 160], [660, 160], [620, 80]])
	var inner := _ring([[730, -20], [740, -40], [780, -40], [800, -20], [800, 20], [780, 40], [740, 40], [730, 20]])
	_save(outer, inner)
	quit()


func _streets() -> void:
	for row: int in GRID:
		var tags := {"highway": "residential", "name": "Alder Street %02d" % row}
		if row == 10:
			tags = {"highway": "primary", "name": "Main Street"}
		elif row == 11:
			tags = {"highway": "pedestrian", "name": "Market Lane"}
		elif row % 5 == 3:
			tags = {"highway": "footway", "name": "Path %02d" % row}
		var refs: Array[int] = []
		for column: int in GRID:
			refs.append(row * GRID + column + 1)
		_way(refs, tags)
	for column: int in GRID:
		var tags := {"highway": "residential", "name": "Cross Street %02d" % column}
		if column == 10:
			tags = {"highway": "primary", "name": "Station Road"}
		elif column % 5 == 3:
			tags = {"highway": "footway", "name": "Walk %02d" % column}
		var refs: Array[int] = []
		for row: int in GRID:
			refs.append(row * GRID + column + 1)
		_way(refs, tags)


# Two houses in every block around the center, except the blocks of the school and the park.
func _houses() -> void:
	var count: int = 0
	for row: int in range(4, 15):
		for column: int in range(4, 15):
			if (column == 9 and row == 9) or (column == 10 and row == 10):
				continue
			var x: int = WEST + column * SPACING
			var y: int = WEST + row * SPACING
			for offset: Vector2i in [Vector2i(10, 12), Vector2i(34, 34)]:
				if count == HOUSES:
					return
				count += 1
				var street := "Main Street" if row == 10 else "Market Lane" if row == 11 else "Alder Street %02d" % row
				_area(x + offset.x, y + offset.y, 16, 12, {"building": "yes", "addr:street": street, "addr:housenumber": str(count)})


func _node(x: int, y: int, tags: Dictionary = {}) -> int:
	var id := _nodes.size() + 1
	var head := ' <node id="%d" lat="%s" lon="%s"' % [id, _degrees(LATITUDE + y * NORTH), _degrees(LONGITUDE + x * EAST)]
	_nodes.append(head + ("/>" if tags.is_empty() else ">\n%s </node>" % _tags(tags)))
	return id


func _way(refs: Array[int], tags: Dictionary = {}) -> int:
	var id := 10001 + _ways.size()
	var text := ' <way id="%d">\n' % id
	for ref: int in refs:
		text += '  <nd ref="%d"/>\n' % ref
	_ways.append(text + _tags(tags) + " </way>")
	return id


func _area(x: int, y: int, width: int, height: int, tags: Dictionary) -> void:
	_way(_closed([[x, y], [x + width, y], [x + width, y + height], [x, y + height]]), tags)


func _ring(corners: Array) -> int:
	return _way(_closed(corners))


func _closed(corners: Array) -> Array[int]:
	var refs: Array[int] = []
	for corner: Array in corners:
		refs.append(_node(corner[0], corner[1]))
	refs.append(refs[0])
	return refs


func _tags(tags: Dictionary) -> String:
	var text := ""
	for key: String in tags:
		text += '  <tag k="%s" v="%s"/>\n' % [key, tags[key]]
	return text


func _degrees(units: int) -> String:
	@warning_ignore("integer_division")
	return "%d.%07d" % [units / 10000000, units % 10000000]


func _save(outer: int, inner: int) -> void:
	var lines: PackedStringArray = [
		'<?xml version="1.0" encoding="UTF-8"?>',
		'<osm version="0.6" generator="make_town.gd">',
		' <bounds minlat="%s" minlon="%s" maxlat="%s" maxlon="%s"/>' % [_degrees(LATITUDE - 600 * NORTH), _degrees(LONGITUDE - 600 * EAST), _degrees(LATITUDE + 540 * NORTH), _degrees(LONGITUDE + 900 * EAST)],
	]
	lines.append_array(_nodes)
	lines.append_array(_ways)
	lines.append(' <relation id="20001">')
	lines.append('  <member type="way" ref="%d" role="outer"/>' % outer)
	lines.append('  <member type="way" ref="%d" role="inner"/>' % inner)
	lines.append(_tags({"type": "multipolygon", "natural": "water", "name": "Mirror Lake"}) + " </relation>")
	lines.append("</osm>")
	var text := "\n".join(lines) + "\n"
	_write("res://resources/town.osm", text)
	# The cut end: the file stops in the middle.
	_write("res://resources/broken.osm", text.left(text.length() * 3 / 5))


func _write(path: String, text: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string(text)
	file.close()
