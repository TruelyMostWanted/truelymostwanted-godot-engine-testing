extends SceneTree
## Runs inside the exported PCK: every data file of the project is packed and loads with its class; override.cfg,
## export_presets.cfg and a file named in the exclude filter are not packed. Prints PASS/FAIL like the unit tests.

var passed := 0
var failed := 0


func check(ok: bool, text: String) -> void:
	if ok:
		passed += 1
		print("  PASS  ", text)
	else:
		failed += 1
		print("  FAIL  ", text)


func _init() -> void:
	var files := DirAccess.get_files_at("res://")
	check(not files.has("override.cfg"), "override.cfg is not in the PCK")
	check(not files.has("export_presets.cfg"), "export_presets.cfg is not in the PCK")
	check(not files.has("private.xml"), "a file of the exclude filter is not in the PCK")
	var expected := {
		"a.csv": "CSV", "b.toml": "TOML", "c.cfg": "TextFile", "d.xml": "XML", "e.yaml": "YAML",
		"f.json": "JSON", "h.ini": "INI", "i.tsv": "CSV", "k.yml": "YAML", "n.md": "Markdown",
	}
	for file_name: String in expected:
		check(files.has(file_name), file_name + " is in the PCK")
		var resource: Resource = load("res://" + file_name)
		check(resource != null and resource.get_class() == expected[file_name], "%s loads as %s" % [file_name, expected[file_name]])
	check(load("res://a.csv").data[0]["hp"] == "1", "a.csv: data is one Dictionary per line")
	check(load("res://b.toml").data["items"][0]["id"] == 1, "b.toml: data is the whole file")
	check(load("res://d.xml").data["name"] == "r", "d.xml: data is the element tree")
	check(load("res://e.yaml").data is Array, "e.yaml: data is the first document")
	check(load("res://f.json").data["a"] == 1.0, "f.json: Godot's JSON")
	check(load("res://i.tsv").data[0]["b"] == "2", "i.tsv: the separator is a tab")
	check(load("res://k.yml").data["a"] == 1, "k.yml: loads")
	check(load("res://c.cfg").get_text().length() > 0, "c.cfg: the text is there")
	print("== export-smoke: %d passed, %d failed" % [passed, failed])
	quit(1 if failed > 0 else 0)
