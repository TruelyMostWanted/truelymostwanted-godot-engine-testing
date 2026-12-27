using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.IniSectionTables;

/// <summary>INI section tables (engine #728): a section prefix of an INI file is a table of its own, read and written as one block of IniOptions.Name. Same tests as scripts/gd/Test.gd.
/// Ported to #879: DataTable.Load/Save of INI files and comment-keeping saves are gone (a DataTable is saved as .tres or .res only); the table names are the keys of IniDeserializer.DeserializeFromFile() without a type.</summary>
public partial class Test : FeatureTest
{
    private const string Root = "user://ini-section-tables/cs/";
    private const string Audio = "; audio\n[Audiobus/Master]\nvolume_db=0.0\n\n[Audiobus/Music]\nvolume_db=-6.0\nmuted=true\n\n[Window]\nwidth=1280\n";

    protected override Task RunTests()
    {
        DirAccess.MakeDirRecursiveAbsolute(Root);
        TestExample();
        TestTableNames();
        TestOneSection();
        TestList();
        TestTypedByName();
        TestWriteOneTable();
        DirAccess.RemoveAbsolute(Root + "audio.ini");
        DirAccess.RemoveAbsolute(Root + "items.ini");
        return Task.CompletedTask;
    }

    private static string WriteAudio()
    {
        string path = Root + "audio.ini";
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(Audio);
        return path;
    }

    private void TestExample()
    {
        string path = WriteAudio();
        var data = IniDeserializer.DeserializeFromFile(path, default, null).AsGodotDictionary();
        Expect(data.ContainsKey("Audiobus"), "the section prefix Audiobus is a key");
        var music = data["Audiobus"].AsGodotDictionary()["Music"].AsGodotDictionary();
        ExpectEqual(music["volume_db"].AsString(), "-6.0", "a nested section reads its value as text without a type");
        ExpectEqual(music["muted"].AsString(), "true", "a bool stays text without a type");
    }

    private void TestTableNames()
    {
        string path = WriteAudio();
        var data = IniDeserializer.DeserializeFromFile(path, default, null).AsGodotDictionary();
        ExpectEqual(string.Join(",", data.Keys.Select(k => k.AsString())), "Audiobus,Window", "the table names are the keys in file order");
    }

    private void TestOneSection()
    {
        string path = WriteAudio();
        var data = IniDeserializer.DeserializeFromFile(path, default, null).AsGodotDictionary();
        var window = data["Window"].AsGodotDictionary();
        ExpectEqual(window.Count, 1, "a section without a sub-section is one table with one key");
        ExpectEqual(window["width"].AsString(), "1280", "an int value reads as text without a type");
    }

    private void TestList()
    {
        string path = Root + "items.ini";
        using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
        {
            file.StoreString("[Items/0]\nname=Sword\n\n[Items/1]\nname=Shield\n");
        }
        var options = new IniOptions();
        options.Name = "Items";
        var items = IniDeserializer.DeserializeFromFile(path, default, options).AsGodotArray();
        ExpectEqual(items.Count, 2, "the list Items has two records");
        ExpectEqual(items[1].AsGodotDictionary()["name"].AsString(), "Shield", "the records keep their order");
    }

    private void TestTypedByName()
    {
        string path = WriteAudio();
        var volume = new DataLayoutColumn { Name = "volume_db", ValueType = Variant.Type.Float };
        var muted = new DataLayoutColumn { Name = "muted", ValueType = Variant.Type.Bool };
        var layout = new DataLayout { Columns = new Godot.Collections.Array<DataLayoutColumn> { volume, muted } };
        var options = new IniOptions();
        options.Name = "Audiobus";
        options.Layout = layout;
        var records = IniDeserializer.DeserializeFromFile(path, default, options).AsGodotArray();
        ExpectEqual(records.Count, 2, "typed by name: two records in file order");
        ExpectEqual(records[0].AsGodotDictionary()["volume_db"].VariantType, Variant.Type.Float, "typed by name: volume_db is a float");
        ExpectEqual(records[0].AsGodotDictionary()["volume_db"].AsDouble(), 0.0, "typed by name: the first record is Master");
        ExpectEqual(records[1].AsGodotDictionary()["volume_db"].AsDouble(), -6.0, "typed by name: the second record is Music");
        ExpectEqual(records[1].AsGodotDictionary()["muted"].VariantType, Variant.Type.Bool, "typed by name: muted is a bool");
        ExpectEqual(records[1].AsGodotDictionary()["muted"].AsBool(), true, "typed by name: muted is true");
    }

    private void TestWriteOneTable()
    {
        // A write with a list name replaces only that block: the table Window stays in the file.
        string path = Root + "items.ini";
        using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
        {
            file.StoreString("[Window]\nwidth=1280\n\n[Items/0]\nname=Sword\n\n[Items/1]\nname=Shield\n");
        }
        var options = new IniOptions();
        options.Name = "Items";
        var items = IniDeserializer.DeserializeFromFile(path, default, options).AsGodotArray();
        items[1].AsGodotDictionary()["name"] = "Axe";
        IniSerializer.SerializeToFile(path, items, options);
        string text = FileAccess.GetFileAsString(path);
        Expect(text.Contains("[Window]\nwidth=1280\n"), "the other table Window stays in the file");
        var again = IniDeserializer.DeserializeFromFile(path, default, options).AsGodotArray();
        ExpectEqual(again[1].AsGodotDictionary()["name"].AsString(), "Axe", "the written value reads back");
    }
}
