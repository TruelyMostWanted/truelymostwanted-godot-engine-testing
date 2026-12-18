using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace TruelyInteractive.IniModule;

/// <summary>Full API test of the INI module: IniOptions, IniReader, IniWriter, IniSerializer, IniDeserializer. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Path = "user://ini_checks.ini";
    private const string LayoutPath = "user://ini_checks_data_layout.ini";
    private GDScript _itemScript;
    private GDScript _questScript;

    protected override async Task RunTests()
    {
        TestDataFileResource();
        TestDataFileCfg();
        ResCleanup();
        _itemScript = GD.Load<GDScript>("res://scripts/gd/IniItem.gd");
        _questScript = GD.Load<GDScript>("res://scripts/gd/IniQuest.gd");
        TestFormatRules();
        TestTypedRoundTrip();
        TestNestedAndLists();
        TestOneObjectAlone();
        TestEnumsColorsEmptyValues();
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

    private Godot.Collections.Array TypedArrayOf(GDScript script, string className)
    {
        var kind = script.ResourcePath.GetFile().GetBaseName();
        var helper = GD.Load<GDScript>("res://scripts/gd/IniTypedArrays.gd").New().AsGodotObject();
        return helper.Call("make", kind).AsGodotArray();
    }

    private static IniOptions Named(string name)
    {
        var options = new IniOptions();
        options.Name = name;
        return options;
    }

    private void TestFormatRules()
    {
        var first = new Godot.Collections.Dictionary { ["id"] = "first_blood", ["tags"] = new Godot.Collections.Array { "melee", "metal" }, ["reward"] = new Godot.Collections.Dictionary { ["gold"] = 50 } };
        var records = new Godot.Collections.Array { first, new Godot.Collections.Dictionary { ["id"] = "survivor" } };
        var text = IniSerializer.Serialize(records);
        ExpectEqual(text, "[0]\nid=first_blood\ntags=melee,metal\n\n[0/reward]\ngold=50\n\n[1]\nid=survivor\n", "a list is numbered sections, a nested object a section path");
        Expect(!text.Contains("$type"), "no type marker is written");
        var back = IniDeserializer.Deserialize(text, default).AsGodotArray();
        ExpectEqual(back.Count, 2, "the file reads as two records");
        ExpectEqual((string)back[0].AsGodotDictionary()["tags"], "melee,metal", "without a type every value is text");
        var alone = new Godot.Collections.Dictionary { ["name"] = "Ada", ["position"] = new Godot.Collections.Dictionary { ["x"] = 4, ["y"] = 2 } };
        ExpectEqual(IniSerializer.Serialize(alone), "name=Ada\nposition.x=4\nposition.y=2\n", "one record alone is the top keys, parts are dotted keys");
        var quoted = IniSerializer.Serialize(new Godot.Collections.Dictionary { ["a"] = "  padded ", ["b"] = ";x", ["d"] = "plain text" });
        Expect(quoted.Contains("a=\"  padded \"") && quoted.Contains("b=\";x\"") && quoted.Contains("d=plain text"), "text is quoted only where needed");
        var commented = IniDeserializer.Deserialize("; one\n# two\n[0]\n id = a \n", default).AsGodotArray();
        ExpectEqual((string)commented[0].AsGodotDictionary()["id"], "a", "comments are skipped and spaces around the equal sign are trimmed");
        Expect(IniDeserializer.TryDeserialize("name=Ada\n", out Godot.Collections.Dictionary one, out DataResult oneResult), "TryDeserialize<T> reads one record");
        ExpectEqual((string)one["name"], "Ada", "TryDeserialize<T> returns the typed value");
        Expect(oneResult.IsOk(), "TryDeserialize<T> returns an ok DataResult");
    }

    private void TestTypedRoundTrip()
    {
        var items = new Godot.Collections.Array { MakeItem(1), MakeItem(2) };
        var text = IniSerializer.Serialize(items);
        Expect(text.Contains("[0]") && text.Contains("[1]"), "typed objects are numbered sections");
        Expect(!text.Contains("$type") && !text.Contains("$script"), "no type marker for objects");
        var back = IniDeserializer.Deserialize(text, TypedArrayOf(_itemScript, "Resource")).AsGodotArray();
        ExpectEqual(back.Count, 2, "the typed array reads back");
        var second = back[1].AsGodotObject();
        ExpectEqual((long)second.Get("id"), 2L, "an int variable reads from text");
        ExpectEqual((string)second.Get("label"), "torch", "a String variable reads back");
        ExpectEqual((Vector2I)second.Get("grid_size"), new Vector2I(2, 3), "a value with parts reads back from dotted keys");
        ExpectEqual(((string[])second.Get("tags")).Length, 2, "a list of simple values reads back from one text");
        var target = TypedArrayOf(_itemScript, "Resource");
        ExpectEqual(IniDeserializer.DeserializeInto(text, target), Error.Ok, "DeserializeInto fills a typed array");
        ExpectEqual(target.Count, 2, "the target holds both records");
    }

    private void TestNestedAndLists()
    {
        var quest = (GodotObject)_questScript.New();
        quest.Set("id", "first_blood");
        var reward = (GodotObject)GD.Load<GDScript>("res://scripts/gd/IniReward.gd").New();
        reward.Set("gold", 50);
        quest.Set("reward", reward);
        var objectiveScript = GD.Load<GDScript>("res://scripts/gd/IniObjective.gd");
        var objectives = TypedArrayOf(objectiveScript, "Resource");
        for (var i = 0; i < 2; i++)
        {
            var objective = (GodotObject)objectiveScript.New();
            objective.Set("text", "kill " + i);
            objective.Set("count", i + 1);
            objectives.Add(objective);
        }
        quest.Set("objectives", objectives);
        var text = IniSerializer.Serialize(new Godot.Collections.Array { quest });
        Expect(text.Contains("[0/reward]\ngold=50"), "a nested object is [0/reward]");
        Expect(text.Contains("[0/objectives/0]") && text.Contains("[0/objectives/1]"), "a list inside an object is numbered sections");
        var back = IniDeserializer.Deserialize(text, TypedArrayOf(_questScript, "Resource")).AsGodotArray();
        ExpectEqual(back.Count, 1, "the quest reads back");
        var restored = back[0].AsGodotObject();
        ExpectEqual((long)restored.Get("reward").AsGodotObject().Get("gold"), 50L, "the nested object reads back");
        ExpectEqual(restored.Get("objectives").AsGodotArray().Count, 2, "the list reads back");
    }

    private void TestOneObjectAlone()
    {
        var text = IniSerializer.Serialize(MakeItem(5));
        Expect(!text.Contains("[0]"), "one object alone has no section");
        Expect(text.Contains("id=5") && text.Contains("grid_size.x=2"), "its variables are top keys, parts dotted");
        var item = IniDeserializer.Deserialize(text, _itemScript).AsGodotObject();
        ExpectEqual((long)item.Get("id"), 5L, "one object alone reads back");
    }

    private void TestEnumsColorsEmptyValues()
    {
        var text = IniSerializer.Serialize(MakeItem(1));
        Expect(text.Contains("rarity=rare"), "an enum is written by name");
        Expect(text.Contains("tint=\"#ff8000ff\""), "a color is written as #rrggbbaa");
        var item = IniDeserializer.Deserialize(text, _itemScript).AsGodotObject();
        ExpectEqual((long)item.Get("rarity"), 1L, "the enum name reads back");
        Expect(((Color)item.Get("tint")).IsEqualApprox(new Color(1, 128f / 255f, 0)), "the color reads back");
        var empty = IniDeserializer.Deserialize("id=3\nlabel=\ntags=\n", _itemScript).AsGodotObject();
        ExpectEqual((long)empty.Get("id"), 3L, "a value beside empty values reads");
        ExpectEqual((string)empty.Get("label"), "", "an empty text reads as an empty String");
        var clash = IniDeserializer.Deserialize("value=9\n", _itemScript).AsGodotObject();
        ExpectEqual((long)clash.Get("value"), 9L, "a variable called value is a normal key");
    }

    private void TestNameAndOptions()
    {
        var options = Named("items");
        var stats = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { ["id"] = "kills", ["value"] = 3 },
            new Godot.Collections.Dictionary { ["id"] = "deaths", ["value"] = 1 },
        };
        var text = IniSerializer.Serialize(stats, options);
        ExpectEqual(text, "[items/0]\nid=kills\nvalue=3\n\n[items/1]\nid=deaths\nvalue=1\n", "a name gives [items/0]");
        var back = IniDeserializer.Deserialize("[video]\nx=1\n\n" + text, default, options).AsGodotArray();
        ExpectEqual(back.Count, 2, "a read with a name takes exactly that list");
        options.BlankLine = false;
        Expect(!IniSerializer.Serialize(stats, options).Contains("\n\n"), "BlankLine = false writes no empty line");
        Expect(IniOptions.CreateFromProjectSettings().BlankLine, "the project setting data_files/ini/blank_line defaults to true");
        Expect(new IniOptions().Mapping != null, "Mapping is never null");
    }

    private void TestErrors()
    {
        var missing = IniDeserializer.TryDeserialize("[items/0]\nid=a\n", default, Named("quests"));
        ExpectEqual(missing.GetError(), Error.DoesNotExist, "a name without sections fails with DoesNotExist");
        var twice = IniDeserializer.TryDeserialize("[0]\nid=a\n[0]\nid=b\n", default);
        ExpectEqual(twice.GetError(), Error.InvalidData, "a section twice fails with InvalidData");
        ExpectEqual(twice.GetErrorLine(), 3, "the error has its line");
        var orphan = IniDeserializer.TryDeserialize("[0]\nid=a\n[1]\nid=b\n[0/reward]\ngold=1\n", default);
        ExpectEqual(orphan.GetError(), Error.ParseError, "a sub-section away from its record fails with ParseError");
        var broken = IniDeserializer.TryDeserialize("[0]\nno equal sign\n", default);
        ExpectEqual(broken.GetErrorLine(), 2, "a line without an equal sign fails with its line");
        var wrongFile = IniDeserializer.TryDeserializeFromFileInto("user://ini_does_not_exist.ini", new Godot.Collections.Array());
        Expect(!wrongFile.IsOk(), "a missing file fails");
        var badValue = IniDeserializer.TryDeserialize("id=abc\n", _itemScript);
        Expect(!badValue.IsOk(), "a value that does not convert fails");
        ExpectEqual(badValue.GetErrorVariable(), "id", "the error names the variable");
        var duplicate = IniDeserializer.TryDeserialize("[0]\nid=a\nid=b\n", default);
        ExpectEqual(duplicate.GetWarnings().Length, 1, "a key twice gives a warning");
    }

    private void TestFilesAndLayout()
    {
        var items = new Godot.Collections.Array { MakeItem(7) };
        ExpectEqual(IniSerializer.SerializeToFile(Path, items), Error.Ok, "SerializeToFile writes the file");
        Expect(!FileAccess.FileExists(Path + ".tmp"), "the temp file is renamed");
        Expect(FileAccess.FileExists(LayoutPath), "the layout file is written next to the data");
        var layoutText = FileAccess.GetFileAsString(LayoutPath);
        Expect(layoutText.Contains("type=") && !layoutText.Contains("value_type"), "the layout file keeps the column key type");
        var records = IniDeserializer.DeserializeFromFile(Path, default).AsGodotArray();
        ExpectEqual((long)records[0].AsGodotDictionary()["id"], 7L, "a read without a type is typed by the layout file");
        var target = TypedArrayOf(_itemScript, "Resource");
        ExpectEqual(IniDeserializer.DeserializeFromFileInto(Path, target), Error.Ok, "DeserializeFromFileInto fills the target");
        Expect(IniDeserializer.TryDeserializeFromFileInto(Path, target).IsOk(), "TryDeserializeFromFileInto is ok");
        using (var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write))
        {
            file.StoreString("[video]\nfullscreen=true\n\n[items/0]\nid=old\n\n[audio]\nvolume=3\n");
        }
        var replacement = new Godot.Collections.Array { new Godot.Collections.Dictionary { ["id"] = "new" } };
        ExpectEqual(IniSerializer.SerializeToFile(Path, replacement, Named("items")), Error.Ok, "a named write succeeds");
        var kept = FileAccess.GetFileAsString(Path);
        Expect(kept.Contains("[video]") && kept.Contains("[audio]") && kept.Contains("id=new") && !kept.Contains("id=old"), "a named write replaces only its block");
    }

    private void TestReaderWriter()
    {
        var writer = IniWriter.Open(Path);
        var records = new Godot.Collections.Array();
        foreach (var id in new[] { "a", "b", "c" })
        {
            records.Add(new Godot.Collections.Dictionary { ["id"] = id });
        }
        ExpectEqual(writer.WriteRecords(records), Error.Ok, "WriteRecords writes");
        ExpectEqual(writer.Close(), Error.Ok, "Close renames the temp file");
        var reader = IniReader.Open(Path);
        Expect(reader.IsOpen(), "the reader is open");
        ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["id"], "a", "ReadRecord returns the first record");
        ExpectEqual(reader.ReadRecords(5).Count, 2, "ReadRecords returns the rest");
        Expect(reader.IsEof(), "IsEof after the last record");
        Expect(reader.ReadRecord().VariantType == Variant.Type.Nil, "ReadRecord returns null at the end");
        Expect(reader.GetResult().IsOk(), "the result is ok");
        reader.Close();
        var missing = IniReader.Open("user://ini_does_not_exist.ini");
        Expect(!missing.IsOpen(), "open of a missing file returns a reader that is not open");
        Expect(missing.GetResult().GetError() != Error.Ok, "and its result holds the error");
    }

    private async Task TestRequests()
    {
        var items = new Godot.Collections.Array { MakeItem(3) };
        var save = IniSerializer.RequestSerializeToFile(Path, items);
        await ToSignal(save, LoadRequest.SignalName.Finished);
        Expect(save.GetResult().IsOk(), "RequestSerializeToFile writes the file");
        var target = TypedArrayOf(_itemScript, "Resource");
        var load = IniDeserializer.RequestDeserializeFromFileInto(Path, target);
        await ToSignal(load, LoadRequest.SignalName.Finished);
        Expect(load.GetResult().IsOk(), "RequestDeserializeFromFileInto reads the file");
        ExpectEqual(target.Count, 1, "the target is filled on the main thread");
    }

    private void Cleanup()
    {
        foreach (var path in new[] { Path, LayoutPath })
        {
            if (FileAccess.FileExists(path))
            {
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    // ---- #879: the resource Ini: text, read-only data, typed export, failing files
    private const string FileDir = "user://ini_file_resource";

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
        const string sample = "; Game settings\nversion=1\n[video]\nwidth=800\nwindow.height=600\n[items/0]\nname=Axe\n[items/1]\nname=Bow\n";
        string path = ResWrite("config.ini", sample);
        var loaded = ResourceLoader.Load(path) as Ini;
        Expect(loaded != null && loaded.GetClass() == "INI", "load() of a .ini file gives a Ini");
        ExpectEqual(loaded.GetText(), sample, "the text is kept with its comments");
        ExpectEqual(loaded.Text, sample, "Text is a property");
        ExpectEqual(loaded.GetErrorLine(), 0, "a valid file has no error line");
        Expect(ClassDB.IsParentClass("INI", "TextFile"), "Ini is a TextFile");
        GDict data = loaded.Data.AsGodotDictionary();
        ExpectEqual(data["version"].AsString(), "1", "INI: a key before the first section is at the top");
        GDict video = data["video"].AsGodotDictionary();
        ExpectEqual(video["width"].AsString(), "800", "INI: every value is a String");
        ExpectEqual(video["window"].AsGodotDictionary()["height"].AsString(), "600", "INI: a dot in a key nests: window.height");
        ExpectEqual(data["items"].VariantType, Variant.Type.Array, "INI: [items/0] and [items/1] become an Array");
        ExpectEqual(data["items"].AsGodotArray()[1].AsGodotDictionary()["name"].AsString(), "Bow", "INI: the second list entry");
        Expect(video.IsReadOnly, "data is read-only at every level: a section");
        Expect(data["items"].AsGodotArray().IsReadOnly, "data is read-only at every level: a list");
        Variant before = loaded.Data;
        loaded.Set("data", new Godot.Collections.Dictionary());
        ExpectEqual(loaded.Data.ToString(), before.ToString(), "Data has no setter: assigning it changes nothing");
        string otherPath = ResWrite("other.toml", "a = 1\n");
        Expect(ResourceLoader.Load(otherPath) as Ini == null, "a field of type Ini refuses a toml file: Load() as Ini is null");
        var holder = new IniHolder { Config = loaded };
        ExpectEqual(ResourceSaver.Save(holder, FileDir + "/holder.tres"), Error.Ok, "a resource with an [Export] Ini Config saves");
        var back = ResourceLoader.Load(FileDir + "/holder.tres", "", ResourceLoader.CacheMode.Ignore) as IniHolder;
        Expect(back != null && back.Config != null && back.Config.GetClass() == "INI", "the typed [Export] property loads as a Ini");
        ExpectEqual(back.Config.GetText(), sample, "the typed property has the text");
        var again = new Ini();
        ExpectEqual(again.Load(path), Error.Ok, "Load(path) on a new Ini reads the file");
        ExpectEqual(again.GetText(), sample, "the new Ini has the text");
        var empty = new Ini();
        ExpectEqual(empty.GetText(), "", "an empty Ini has no text");
        Expect(IsEmptyValue(empty.Data), "an empty Ini has the empty value");
        var copy = ((Ini)loaded.Duplicate());
        ExpectEqual(copy.GetText(), sample, "Duplicate() keeps the text");
        string savePath = FileDir + "/saved.ini";
        ExpectEqual(loaded.Save(savePath), Error.Ok, "Save(path) writes the text");
        ExpectEqual(FileAccess.GetFileAsString(savePath), sample, "Save() writes the text unchanged");
        var missing = new Ini();
        Expect(missing.Load(FileDir + "/missing.ini") != Error.Ok, "Load() of a missing file returns an error");
        ExpectEqual(missing.GetText(), "", "text stays as it was after a missing file");
        var failing = new (string Text, int Line)[]
        {
            ("size=1\nsize.x=2\n", 2),
            ("[items/1]\nname=a\n", 1),
            ("[res://a]\nk=1\n", 1),
            ("a=1\n[x]\nlist=[1,\n  2]\n", 0),
        };
        foreach (var (text, line) in failing)
        {
            var broken = new Ini();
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

    private void TestDataFileCfg()
    {
        // A .cfg loads as a TextFile; ConfigFile reads its values.
        string path = ResWrite("game.cfg", "[player]\nname=\"Ann\"\nhp=100\n");
        var loaded = ResourceLoader.Load(path) as TextFile;
        Expect(loaded != null && loaded.GetClass() == "TextFile", "load() of a .cfg with sections gives a TextFile");
        ExpectEqual(loaded.GetText(), "[player]\nname=\"Ann\"\nhp=100\n", "the .cfg text is kept");
        var config = new ConfigFile();
        ExpectEqual(config.Load(path), Error.Ok, "ConfigFile reads the same file");
        ExpectEqual(config.GetValue("player", "hp").AsInt32(), 100, "ConfigFile gives the int");
    }
}
