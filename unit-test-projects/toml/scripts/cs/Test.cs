using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace TruelyInteractive.TomlModule;

/// <summary>Full API test of the TOML module: TomlOptions, TomlReader, TomlWriter, TomlSerializer, TomlDeserializer. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Path = "user://toml_checks.toml";
    private const string LayoutPath = "user://toml_checks_data_layout.toml";
    private GDScript _itemScript;
    private GDScript _questScript;

    protected override async Task RunTests()
    {
        TestDataFileResource();
        ResCleanup();
        _itemScript = GD.Load<GDScript>("res://scripts/gd/TomlItem.gd");
        _questScript = GD.Load<GDScript>("res://scripts/gd/TomlQuest.gd");
        TestFormatRules();
        TestTypedRoundTrip();
        TestNestedAndLists();
        TestOneObjectAlone();
        TestEmptyValuesAndNull();
        TestReadForms();
        TestNameAndOptions();
        TestErrors();
        TestFilesAndLayout();
        TestReaderWriter();
        await TestRequests();
        Cleanup();
    }

    private GodotObject MakeItem(long id)
    {
        var item = (GodotObject)_itemScript.New();
        item.Set("id", id);
        item.Set("rarity", 1);
        item.Set("tags", new string[] { "melee", "metal" });
        return item;
    }

    private Godot.Collections.Array TypedArrayOf(GDScript script)
    {
        var kind = script.ResourcePath.GetFile().GetBaseName();
        var helper = GD.Load<GDScript>("res://scripts/gd/TomlTypedArrays.gd").New().AsGodotObject();
        return helper.Call("make", kind).AsGodotArray();
    }

    private static TomlOptions Named(string name)
    {
        var options = new TomlOptions();
        options.Name = name;
        return options;
    }

    private void TestFormatRules()
    {
        var first = new Godot.Collections.Dictionary { ["id"] = "first_blood", ["tags"] = new Godot.Collections.Array { "melee", "metal" }, ["reward"] = new Godot.Collections.Dictionary { ["gold"] = 50 } };
        var records = new Godot.Collections.Array { first, new Godot.Collections.Dictionary { ["id"] = "survivor" } };
        var text = TomlSerializer.Serialize(records);
        ExpectEqual(text, "[[records]]\nid = \"first_blood\"\ntags = [\"melee\", \"metal\"]\n\n[records.reward]\ngold = 50\n\n[[records]]\nid = \"survivor\"\n", "a list is [[records]] tables without a name, a nested object a [records.reward] table");
        Expect(!text.Contains("$type"), "no type marker is written");
        var back = TomlDeserializer.Deserialize(text, default).AsGodotArray();
        ExpectEqual(back.Count, 2, "the file reads as two records");
        ExpectEqual(back[0].AsGodotDictionary()["tags"].AsGodotArray().Count, 2, "a list of values reads as an array");
        ExpectEqual((long)back[0].AsGodotDictionary()["reward"].AsGodotDictionary()["gold"], 50L, "a number stays a number and a nested object reads as a dictionary");
        Expect(TomlSerializer.Serialize(records, Named("quests")).StartsWith("[[quests]]\n"), "options.Name is the name of the list");
        var noBlank = new TomlOptions();
        noBlank.BlankLine = false;
        Expect(!TomlSerializer.Serialize(records, noBlank).Contains("\n\n"), "BlankLine false writes no empty line");
        var floats = TomlSerializer.Serialize(new Godot.Collections.Dictionary { ["a"] = 3.5, ["b"] = 128.0, ["c"] = double.PositiveInfinity, ["d"] = double.NegativeInfinity });
        ExpectEqual(floats, "a = 3.5\nb = 128.0\nc = inf\nd = -inf\n", "a float always has a decimal point, inf and -inf are written as words");
        Expect(TomlDeserializer.TryDeserialize("# one\n[[a]]\nid = 1 # two\n", default).IsOk(), "comments are skipped");
        Expect(TomlDeserializer.TryDeserialize("name = \"Ada\"\n", out Godot.Collections.Dictionary one, out DataResult oneResult), "TryDeserialize<T> reads one record");
        ExpectEqual((string)one["name"], "Ada", "TryDeserialize<T> returns the typed value");
        Expect(oneResult.IsOk(), "TryDeserialize<T> returns an ok DataResult");
    }

    private void TestTypedRoundTrip()
    {
        var items = new Godot.Collections.Array { MakeItem(1), MakeItem(2) };
        var text = TomlSerializer.Serialize(items);
        Expect(text.Contains("[[records]]") && text.Contains("[records.grid_size]"), "typed objects are [[records]] tables, a value with parts a table");
        Expect(text.Contains("rarity = \"rare\""), "an enum is its lower-case name");
        Expect(!text.Contains("$type") && !text.Contains("$script"), "no type marker for objects");
        var back = TomlDeserializer.Deserialize(text, TypedArrayOf(_itemScript)).AsGodotArray();
        ExpectEqual(back.Count, 2, "the typed array reads back");
        var second = back[1].AsGodotObject();
        ExpectEqual((long)second.Get("id"), 2L, "an int variable reads back");
        ExpectEqual((string)second.Get("label"), "torch", "a String variable reads back");
        ExpectEqual((long)second.Get("rarity"), 1L, "an enum reads back from its name");
        ExpectEqual((Vector2I)second.Get("grid_size"), new Vector2I(2, 3), "a value with parts reads back from its table");
        ExpectEqual(((string[])second.Get("tags")).Length, 2, "a list of simple values reads back");
        var target = TypedArrayOf(_itemScript);
        ExpectEqual(TomlDeserializer.DeserializeInto(text, target), Error.Ok, "DeserializeInto fills a typed array");
        ExpectEqual(target.Count, 2, "the target holds both records");
    }

    private void TestNestedAndLists()
    {
        var quest = (GodotObject)_questScript.New();
        quest.Set("id", "first_blood");
        var reward = (GodotObject)GD.Load<GDScript>("res://scripts/gd/TomlReward.gd").New();
        reward.Set("gold", 50);
        quest.Set("reward", reward);
        var objectives = TypedArrayOf(GD.Load<GDScript>("res://scripts/gd/TomlObjective.gd"));
        for (var i = 0; i < 2; i++)
        {
            var objective = (GodotObject)GD.Load<GDScript>("res://scripts/gd/TomlObjective.gd").New();
            objective.Set("text", $"kill {i}");
            objective.Set("count", i + 1);
            objectives.Add(objective);
        }
        quest.Set("objectives", objectives);
        var text = TomlSerializer.Serialize(new Godot.Collections.Array { quest }, Named("quests"));
        Expect(text.Contains("[quests.reward]\ngold = 50"), "a nested object is a [quests.reward] table");
        Expect(text.Contains("[[quests.objectives]]"), "a list inside an object is [[quests.objectives]] tables");
        var back = TomlDeserializer.Deserialize(text, TypedArrayOf(_questScript), Named("quests")).AsGodotArray();
        ExpectEqual(back.Count, 1, "the quest reads back");
        var read = back[0].AsGodotObject();
        ExpectEqual((long)read.Get("reward").AsGodotObject().Get("gold"), 50L, "the nested object reads back");
        ExpectEqual(read.Get("objectives").AsGodotArray().Count, 2, "the list of objects reads back");
        var inline = new Godot.Collections.Dictionary
        {
            ["grid"] = new Godot.Collections.Array
            {
                new Godot.Collections.Array { new Godot.Collections.Dictionary { ["x"] = 1 }, new Godot.Collections.Dictionary { ["x"] = 2 } },
                new Godot.Collections.Array { new Godot.Collections.Dictionary { ["x"] = 3 } },
            },
        };
        ExpectEqual(TomlSerializer.Serialize(inline), "grid = [[{ x = 1 }, { x = 2 }], [{ x = 3 }]]\n", "a list of lists of records is written inline");
    }

    private void TestOneObjectAlone()
    {
        var value = new Godot.Collections.Dictionary { ["name"] = "Ada", ["position"] = new Godot.Collections.Dictionary { ["x"] = 4, ["y"] = 2 } };
        var alone = TomlSerializer.Serialize(value);
        ExpectEqual(alone, "name = \"Ada\"\n\n[position]\nx = 4\ny = 2\n", "one record alone is the values at the top");
        var profile = TomlSerializer.Serialize(value, Named("profile"));
        ExpectEqual(profile, "[profile]\nname = \"Ada\"\n\n[profile.position]\nx = 4\ny = 2\n", "with a name it is under [profile]");
        var back = TomlDeserializer.Deserialize(alone, default).AsGodotDictionary();
        ExpectEqual((string)back["name"], "Ada", "the top table reads as one dictionary");
        var named = TomlDeserializer.Deserialize(profile, default, Named("profile")).AsGodotDictionary();
        ExpectEqual((long)named["position"].AsGodotDictionary()["y"], 2L, "the named table reads as one dictionary");
    }

    private void TestEmptyValuesAndNull()
    {
        var value = new Godot.Collections.Dictionary { ["items"] = new Godot.Collections.Array(), ["label"] = "", ["gone"] = default(Variant), ["n"] = 1 };
        ExpectEqual(TomlSerializer.Serialize(value), "items = []\nlabel = \"\"\nn = 1\n", "an empty list is [], empty text is \"\", null leaves the name out");
        var withNull = TomlSerializer.TrySerialize(new Godot.Collections.Dictionary { ["list"] = new Godot.Collections.Array { 1, default(Variant) } });
        ExpectEqual(withNull.GetError(), Error.InvalidData, "a null element of a list fails with InvalidData");
        ExpectEqual(TomlSerializer.Serialize(new Godot.Collections.Array(), Named("items")), "items = []\n", "an empty list with a name is items = []");
        ExpectEqual(TomlSerializer.Serialize(new Godot.Collections.Array()), "", "an empty list without a name is an empty text");
    }

    private void TestReadForms()
    {
        var text = "when = 2026-12-11\nclock = 07:32:00\npos = { x = 1, y = 2 }\nbig = 1_000\nhex = 0xFF\nflag = true\n";
        var data = TomlDeserializer.Deserialize(text, default).AsGodotDictionary();
        ExpectEqual((string)data["when"], "2026-12-11", "a date reads as text in the form of the file");
        ExpectEqual((string)data["clock"], "07:32:00", "a time reads as text");
        ExpectEqual((long)data["pos"].AsGodotDictionary()["x"], 1L, "an inline table reads as a dictionary");
        ExpectEqual((long)data["big"], 1000L, "an integer with _ reads");
        ExpectEqual((long)data["hex"], 255L, "a hex integer reads");
        ExpectEqual((bool)data["flag"], true, "a bool reads");
    }

    private void TestNameAndOptions()
    {
        var options = TomlOptions.CreateFromProjectSettings();
        ExpectEqual(options.BlankLine, (bool)ProjectSettings.GetSetting("data_files/toml/blank_line"), "CreateFromProjectSettings reads data_files/toml/blank_line");
        ExpectEqual(options.Name, "", "the name has no setting");
        ExpectEqual(TomlSerializer.SerializeToFile(Path, new Godot.Collections.Dictionary { ["a"] = 1 }, Named("first")), Error.Ok, "a named write creates the file");
        ExpectEqual(TomlSerializer.SerializeToFile(Path, new Godot.Collections.Dictionary { ["b"] = 2 }, Named("second")), Error.Ok, "a second name is appended");
        ExpectEqual(TomlSerializer.SerializeToFile(Path, new Godot.Collections.Dictionary { ["a"] = 5 }, Named("first")), Error.Ok, "the first name is replaced");
        ExpectEqual(FileAccess.GetFileAsString(Path), "[first]\na = 5\n\n[second]\nb = 2\n", "the other entry is copied and the named one replaced in place");
        var second = TomlDeserializer.DeserializeFromFile(Path, default, Named("second")).AsGodotDictionary();
        ExpectEqual((long)second["b"], 2L, "a named read takes exactly that entry");
        Cleanup();
    }

    private void TestErrors()
    {
        var missing = TomlDeserializer.TryDeserialize("[[items]]\nid = \"a\"\n", default, Named("quests"));
        ExpectEqual(missing.GetError(), Error.DoesNotExist, "a name without an entry fails with DoesNotExist");
        var broken = TomlDeserializer.TryDeserialize("id = 1\nno equal sign\n", default);
        ExpectEqual(broken.GetError(), Error.ParseError, "a line without an equal sign fails with ParseError");
        ExpectEqual(broken.GetErrorLine(), 2, "the error has its line");
        var twice = TomlDeserializer.TryDeserialize("a = 1\na = 2\n", default);
        ExpectEqual(twice.GetError(), Error.ParseError, "a key twice fails with ParseError");
        Expect(!TomlDeserializer.TryDeserialize("n = 9223372036854775808\n", default).IsOk(), "an integer outside int64 fails");
        Expect(!TomlDeserializer.TryDeserializeFromFileInto("user://toml_does_not_exist.toml", new Godot.Collections.Array()).IsOk(), "a missing file fails");
        Expect(!TomlDeserializer.TryDeserialize("id = \"abc\"\n", _itemScript).IsOk(), "a value that does not convert fails");
        using (var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write))
        {
            file.StoreString("not = = valid\n");
        }
        var before = FileAccess.GetFileAsString(Path);
        ExpectEqual(TomlSerializer.TrySerializeToFile(Path, new Godot.Collections.Dictionary { ["a"] = 1 }, Named("first")).GetError(), Error.InvalidData, "a named write over an invalid file fails with InvalidData");
        ExpectEqual(FileAccess.GetFileAsString(Path), before, "the old file stays as it was");
        Cleanup();
    }

    private void TestFilesAndLayout()
    {
        var items = new Godot.Collections.Array { MakeItem(1), MakeItem(2) };
        ExpectEqual(TomlSerializer.SerializeToFile(Path, items), Error.Ok, "SerializeToFile writes the file");
        Expect(FileAccess.FileExists(LayoutPath), "typed objects write the layout file next to the data");
        Expect(FileAccess.GetFileAsString(Path).StartsWith("[[toml_checks]]"), "without a name the list is named after the file");
        var plain = TomlDeserializer.DeserializeFromFile(Path, default).AsGodotArray();
        ExpectEqual(plain.Count, 2, "the file reads without a type");
        var target = TypedArrayOf(_itemScript);
        var result = TomlDeserializer.TryDeserializeFromFileInto(Path, target);
        Expect(result.IsOk(), "TryDeserializeFromFileInto returns an ok result");
        ExpectEqual(target.Count, 2, "and fills the target");
        Cleanup();
    }

    private void TestReaderWriter()
    {
        var writer = TomlWriter.Open(Path);
        var records = new Godot.Collections.Array();
        foreach (var id in new[] { "a", "b", "c" })
        {
            records.Add(new Godot.Collections.Dictionary { ["id"] = id });
        }
        ExpectEqual(writer.WriteRecords(records), Error.Ok, "WriteRecords writes");
        ExpectEqual(writer.Close(), Error.Ok, "Close renames the temp file");
        var reader = TomlReader.Open(Path);
        Expect(reader.IsOpen(), "the reader is open");
        ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["id"], "a", "ReadRecord returns the first record");
        ExpectEqual(reader.ReadRecords(5).Count, 2, "ReadRecords returns the rest");
        Expect(reader.IsEof(), "IsEof after the last record");
        Expect(reader.ReadRecord().VariantType == Variant.Type.Nil, "ReadRecord returns null at the end");
        Expect(reader.GetResult().IsOk(), "the result is ok");
        reader.Close();
        var missing = TomlReader.Open("user://toml_does_not_exist.toml");
        Expect(!missing.IsOpen(), "open of a missing file returns a reader that is not open");
        Expect(missing.GetResult().GetError() != Error.Ok, "and its result holds the error");
        Cleanup();
    }

    private async Task TestRequests()
    {
        var items = new Godot.Collections.Array { MakeItem(3) };
        var save = TomlSerializer.RequestSerializeToFile(Path, items);
        await ToSignal(save, LoadRequest.SignalName.Finished);
        Expect(save.GetResult().IsOk(), "RequestSerializeToFile writes the file");
        var target = TypedArrayOf(_itemScript);
        var load = TomlDeserializer.RequestDeserializeFromFileInto(Path, target);
        await ToSignal(load, LoadRequest.SignalName.Finished);
        Expect(load.GetResult().IsOk(), "RequestDeserializeFromFileInto reads the file");
        ExpectEqual(target.Count, 1, "the target is filled on the main thread");
    }

    private void Cleanup()
    {
        foreach (var path in new[] { Path, LayoutPath, Path + ".tmp" })
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    // ---- #879: the resource Toml: text, read-only data, typed export, failing files
    private const string FileDir = "user://toml_file_resource";

    private static string ResWrite(string fileName, string text)
    {
        DirAccess.MakeDirRecursiveAbsolute(FileDir);
        string path = FileDir + "/" + fileName;
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
        return path;
    }

    private static void ResCleanup()
    {
        foreach (string fileName in DirAccess.GetFilesAt(FileDir))
        {
            DirAccess.RemoveAbsolute(FileDir + "/" + fileName);
        }
        DirAccess.RemoveAbsolute(FileDir);
    }

    private static bool IsEmptyValue(Variant value)
    {
        return value.VariantType == Variant.Type.Nil
            || (value.VariantType == Variant.Type.Dictionary && value.AsGodotDictionary().Count == 0)
            || (value.VariantType == Variant.Type.Array && value.AsGodotArray().Count == 0);
    }

    private void TestDataFileResource()
    {
        const string sample = "title = \"Arena\"\n[server]\nport = 8080\n[[maps]]\nname = \"Forest\"\n[[maps]]\nname = \"Desert\"\n";
        string path = ResWrite("config.toml", sample);
        var loaded = ResourceLoader.Load(path) as Toml;
        Expect(loaded != null && loaded.GetClass() == "TOML", "load() of a .toml file gives a Toml");
        ExpectEqual(loaded.GetText(), sample, "the text is kept with its comments");
        ExpectEqual(loaded.Text, sample, "Text is a property");
        ExpectEqual(loaded.GetErrorLine(), 0, "a valid file has no error line");
        Expect(ClassDB.IsParentClass("TOML", "TextFile"), "Toml is a TextFile");
        GDict data = loaded.Data.AsGodotDictionary();
        ExpectEqual(data["title"].AsString(), "Arena", "TOML: data is the whole file");
        GDict server = data["server"].AsGodotDictionary();
        ExpectEqual(server["port"].AsInt32(), 8080, "TOML: a number stays an int");
        GArray maps = data["maps"].AsGodotArray();
        ExpectEqual(maps.Count, 2, "TOML: [[maps]] is an Array of tables");
        ExpectEqual(maps[1].AsGodotDictionary()["name"].AsString(), "Desert", "TOML: the second table");
        Expect(server.IsReadOnly, "data is read-only at every level: a table");
        Expect(maps.IsReadOnly, "data is read-only at every level: a list");
        Variant before = loaded.Data;
        loaded.Set("data", new Godot.Collections.Dictionary());
        ExpectEqual(loaded.Data.ToString(), before.ToString(), "Data has no setter: assigning it changes nothing");
        string otherPath = ResWrite("other.yaml", "a: 1\n");
        Expect(ResourceLoader.Load(otherPath) as Toml == null, "a field of type Toml refuses a yaml file: Load() as Toml is null");
        var holder = new TomlHolder { Config = loaded };
        ExpectEqual(ResourceSaver.Save(holder, FileDir + "/holder.tres"), Error.Ok, "a resource with an [Export] Toml Config saves");
        var back = ResourceLoader.Load(FileDir + "/holder.tres", "", ResourceLoader.CacheMode.Ignore) as TomlHolder;
        Expect(back != null && back.Config != null && back.Config.GetClass() == "TOML", "the typed [Export] property loads as a Toml");
        ExpectEqual(back.Config.GetText(), sample, "the typed property has the text");
        var again = new Toml();
        ExpectEqual(again.Load(path), Error.Ok, "Load(path) on a new Toml reads the file");
        ExpectEqual(again.GetText(), sample, "the new Toml has the text");
        var empty = new Toml();
        ExpectEqual(empty.GetText(), "", "an empty Toml has no text");
        Expect(IsEmptyValue(empty.Data), "an empty Toml has the empty value");
        var copy = ((Toml)loaded.Duplicate());
        ExpectEqual(copy.GetText(), sample, "Duplicate() keeps the text");
        string savePath = FileDir + "/saved.toml";
        ExpectEqual(loaded.Save(savePath), Error.Ok, "Save(path) writes the text");
        ExpectEqual(FileAccess.GetFileAsString(savePath), sample, "Save() writes the text unchanged");
        var missing = new Toml();
        Expect(missing.Load(FileDir + "/missing.toml") != Error.Ok, "Load() of a missing file returns an error");
        ExpectEqual(missing.GetText(), "", "text stays as it was after a missing file");
        var failing = new (string Text, int Line)[]
        {
            ("a = 1\nb = \n", 2),
            ("[a]\nx = 1\n[a]\ny = 2\n", 3),
        };
        foreach (var (text, line) in failing)
        {
            var broken = new Toml();
            broken.SetText(text);
            string label = text.CEscape();
            Expect(broken.GetErrorMessage() != "", $"failing file {label}: has an error message");
            if (line > 0)
            {
                ExpectEqual(broken.GetErrorLine(), line, $"failing file {label}: the error line");
            }
            else
            {
                Expect(broken.GetErrorLine() > 0, $"failing file {label}: has an error line");
            }
            Expect(IsEmptyValue(broken.Data), $"failing file {label}: data is the empty value");
            ExpectEqual(broken.GetText(), text, $"failing file {label}: the text is kept");
        }
    }
}
