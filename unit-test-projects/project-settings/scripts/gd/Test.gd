extends FeatureTest
## Checks the project settings renamed in #756 (0.3.1): the new names are registered with their type and default, the old names are gone.
## Same tests as scripts/cs/Test.cs.

const NEW_NAMES = [
	"application/callables/declared_names",
	"filesystem/data_tables/document_limit_mb",
	"filesystem/data_tables/undo_confirm_mb",
	"filesystem/data_tables/memory_budget_mb",
	"filesystem/data_tables/memory_budget_mb.web",
	"filesystem/data_tables/memory_budget_mb.mobile",
	"audio/general/read_file_tags",
	"editor/export/convert_flow_graphs_to_binary",
	"navigation/path_graph/neighbors_data_layer",
	"settings/general/apply_on_startup",
	"settings/general/custom_servers",
	"settings/window/defaults",
	"filesystem/resources/preloads",
	"filesystem/manifests/autoload",
]
const OLD_NAMES = [
	"application/callable_server/declared_call_names",
	"application/callable_server/names",
	"application/data_tables/document_limit_mb",
	"application/data_tables/undo_confirm_mb",
	"application/data_tables/memory_budget_mb",
	"application/data_tables/memory_budget_mb.web",
	"application/data_tables/memory_budget_mb.mobile",
	"filesystem/data/schema_files",
	"filesystem/data_tables/schema_files",
	"audio/info/read_file_tags",
	"flow_graph/export/convert_text_to_binary",
	"tile_map/path_graph/neighbors_data_layer",
	"settings/startup/apply_on_startup",
	"settings/startup/custom_servers",
	"settings/defaults/window",
]


func _run_tests() -> void:
	_test_new_names_exist()
	_test_old_names_are_gone()
	_test_defaults()
	_test_types()


func _test_new_names_exist() -> void:
	for setting_name in NEW_NAMES:
		expect(ProjectSettings.has_setting(setting_name), "%s is registered" % setting_name)


func _test_old_names_are_gone() -> void:
	for setting_name in OLD_NAMES:
		expect(not ProjectSettings.has_setting(setting_name), "%s is not registered" % setting_name)


func _test_defaults() -> void:
	expect_equal(ProjectSettings.get_setting("audio/general/read_file_tags"), true, "audio/general/read_file_tags defaults to true")
	expect_equal(ProjectSettings.get_setting("editor/export/convert_flow_graphs_to_binary"), true, "convert_flow_graphs_to_binary defaults to true")
	expect_equal(ProjectSettings.get_setting("settings/general/apply_on_startup"), true, "apply_on_startup defaults to true")
	expect_equal(ProjectSettings.get_setting("filesystem/data_tables/document_limit_mb"), 4, "document_limit_mb defaults to 4")
	expect_equal(ProjectSettings.get_setting("filesystem/data_tables/undo_confirm_mb"), 32, "undo_confirm_mb defaults to 32")
	expect_equal(ProjectSettings.get_setting("filesystem/data_tables/memory_budget_mb"), 256, "memory_budget_mb defaults to 256")
	expect_equal(ProjectSettings.get_setting("filesystem/data_tables/memory_budget_mb.web"), 64, "memory_budget_mb.web defaults to 64")
	expect_equal(ProjectSettings.get_setting("filesystem/data_tables/memory_budget_mb.mobile"), 64, "memory_budget_mb.mobile defaults to 64")


func _test_types() -> void:
	expect_equal(typeof(ProjectSettings.get_setting("settings/general/custom_servers")), TYPE_PACKED_STRING_ARRAY, "custom_servers is a PackedStringArray")
	expect_equal(typeof(ProjectSettings.get_setting("filesystem/resources/preloads")), TYPE_PACKED_STRING_ARRAY, "preloads is a PackedStringArray")
	expect_equal(typeof(ProjectSettings.get_setting("filesystem/manifests/autoload")), TYPE_DICTIONARY, "manifests/autoload is a Dictionary")
