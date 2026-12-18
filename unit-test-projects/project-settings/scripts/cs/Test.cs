using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ProjectSettingsGuide;

/// <summary>Checks the project settings renamed in #756 (0.3.1). Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private static readonly string[] NewNames =
    {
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
    };

    private static readonly string[] OldNames =
    {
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
    };

    protected override Task RunTests()
    {
        TestNewNamesExist();
        TestOldNamesAreGone();
        TestDefaults();
        TestTypes();
        return Task.CompletedTask;
    }

    private void TestNewNamesExist()
    {
        foreach (var settingName in NewNames)
        {
            Expect(ProjectSettings.HasSetting(settingName), $"{settingName} is registered");
        }
    }

    private void TestOldNamesAreGone()
    {
        foreach (var settingName in OldNames)
        {
            Expect(!ProjectSettings.HasSetting(settingName), $"{settingName} is not registered");
        }
    }

    private void TestDefaults()
    {
        ExpectEqual((bool)ProjectSettings.GetSetting("audio/general/read_file_tags"), true, "audio/general/read_file_tags defaults to true");
        ExpectEqual((bool)ProjectSettings.GetSetting("editor/export/convert_flow_graphs_to_binary"), true, "convert_flow_graphs_to_binary defaults to true");
        ExpectEqual((bool)ProjectSettings.GetSetting("settings/general/apply_on_startup"), true, "apply_on_startup defaults to true");
        ExpectEqual((int)ProjectSettings.GetSetting("filesystem/data_tables/document_limit_mb"), 4, "document_limit_mb defaults to 4");
        ExpectEqual((int)ProjectSettings.GetSetting("filesystem/data_tables/undo_confirm_mb"), 32, "undo_confirm_mb defaults to 32");
        ExpectEqual((int)ProjectSettings.GetSetting("filesystem/data_tables/memory_budget_mb"), 256, "memory_budget_mb defaults to 256");
        ExpectEqual((int)ProjectSettings.GetSetting("filesystem/data_tables/memory_budget_mb.web"), 64, "memory_budget_mb.web defaults to 64");
        ExpectEqual((int)ProjectSettings.GetSetting("filesystem/data_tables/memory_budget_mb.mobile"), 64, "memory_budget_mb.mobile defaults to 64");
    }

    private void TestTypes()
    {
        ExpectEqual(ProjectSettings.GetSetting("settings/general/custom_servers").VariantType, Variant.Type.PackedStringArray, "custom_servers is a PackedStringArray");
        ExpectEqual(ProjectSettings.GetSetting("filesystem/resources/preloads").VariantType, Variant.Type.PackedStringArray, "preloads is a PackedStringArray");
        ExpectEqual(ProjectSettings.GetSetting("filesystem/manifests/autoload").VariantType, Variant.Type.Dictionary, "manifests/autoload is a Dictionary");
    }
}
