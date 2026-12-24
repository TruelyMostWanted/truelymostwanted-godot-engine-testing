using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array<TruelyInteractive.BackgroundDataFiles.Item>;
using ItemsByName = Godot.Collections.Dictionary<string, TruelyInteractive.BackgroundDataFiles.Item>;

namespace TruelyInteractive.BackgroundDataFiles;

/// <summary>
/// Loading data files in the background, in every format: records, progress, cancel, failure. Same tests as scripts/gd/Test.gd.
/// The name of each check starts with its requirement of issue #866.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Dir = "user://background_data_files";
    private const ulong MaxWaitMsec = 60000;

    private static readonly string[] Formats = ["json", "csv", "yaml", "toml", "ini", "xml", "bin", "sqlite"];

    /// <summary>The formats that keep nested objects without a layout of their own.</summary>
    private static readonly string[] RuleFormats = ["json", "csv", "yaml", "toml", "ini", "xml"];

    /// <summary>A file whose third line (binary: third record) is broken. SQLite has no text that could break.</summary>
    private static readonly Dictionary<string, string> Broken = new()
    {
        ["json"] = "[\n{ \"id\": 1 },\n{ \"id\": }\n]",
        ["csv"] = "id,name\n1,a\n2,\"b\n",
        ["yaml"] = "- id: 1\n- id: 2\n- id: *missing\n",
        ["toml"] = "[[items]]\nid = 1\nno equal sign\n",
        ["ini"] = "[0]\nid=1\nno equal sign\n",
        ["xml"] = "<a>\n<b>\n</a>",
    };

    private readonly int _count = OS.HasFeature("web") ? 10000 : 100000;
    private readonly SQLiteDatabase _db = new();
    private readonly List<string> _ended = [];
    private GDScript _ruleScript;
    private GDScript _partScript;

    protected override async Task RunTests()
    {
        _ruleScript = GD.Load<GDScript>("res://scripts/gd/rule_item.gd");
        _partScript = GD.Load<GDScript>("res://scripts/gd/item.gd");
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        ExpectEqual(_db.Open(Dir + "/data.db"), Error.Ok, "the database opens");
        WriteFiles();
        await TestLoad();
        await TestCancel();
        await TestFailure();
        await TestOneObject();
        await TestBrokenLine();
        await TestHints();
        TestIniText();
        await TestValueRules();
        await TestResourceRequest();
        await TestSceneChange();
        await TestFreedTarget();
        _db.Close();
        foreach (string file in DirAccess.GetFilesAt(Dir))
        {
            DirAccess.RemoveAbsolute($"{Dir}/{file}");
        }
        DirAccess.RemoveAbsolute(Dir);
    }

    private static Item MakeItem(int id) => new() { Id = id, Name = $"Item {id}", Price = id % 100 };

    private static bool IsFirst(Item item) => item.Id == 1 && item.Name == "Item 1" && item.Price == 1;

    private static string PathOf(string format, string file) => $"{Dir}/{file}.{format}";

    private void WriteFiles()
    {
        var items = new Items();
        for (int id = 0; id < _count; id++)
        {
            items.Add(MakeItem(id));
        }
        var byName = new ItemsByName { ["a"] = MakeItem(1), ["b/c"] = MakeItem(2) };
        foreach (string format in Formats)
        {
            Save(format, "items", items);
            Save(format, "by_name", byName);
            Save(format, "one", MakeItem(5));
            // The first values fit, the last one does not.
            Save(format, "bad_item", new GDict { ["id"] = 5, ["name"] = "new", ["price"] = "many" });
            Save(format, "node", new GDict { ["process_priority"] = 5, ["process_physics_priority"] = 6 });
            Save(format, "bad_node", new GDict { ["process_priority"] = 5, ["process_physics_priority"] = "many" });
        }
    }

    private static void WriteText(string path, string text)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    /// <summary>The fields of the records in a file: a dictionary has a key, the last value of a bad record is a text.</summary>
    private static BinaryLayout MakeLayout(string file)
    {
        var layout = new BinaryLayout();
        var lastKind = file.StartsWith("bad") ? BinaryLayout.FieldKind.Text : BinaryLayout.FieldKind.Int32;
        if (file.EndsWith("node"))
        {
            layout.AddField("process_priority", BinaryLayout.FieldKind.Int32);
            layout.AddField("process_physics_priority", lastKind, 8);
            return layout;
        }
        if (file == "by_name")
        {
            layout.AddField("key", BinaryLayout.FieldKind.Text, 8);
        }
        layout.AddField("id", BinaryLayout.FieldKind.Int32);
        layout.AddField("name", BinaryLayout.FieldKind.Text, 32);
        layout.AddField("price", lastKind, 8);
        return layout;
    }

    private void Save(string format, string file, Variant value, GodotObject options = null)
    {
        string path = PathOf(format, file);
        Error error = format switch
        {
            "json" => JsonSerializer.SerializeToFile(path, value, (JsonOptions)options),
            "csv" => CsvSerializer.SerializeToFile(path, value, (CsvOptions)options),
            "yaml" => YamlSerializer.SerializeToFile(path, value, (YamlOptions)options),
            "toml" => TomlSerializer.SerializeToFile(path, value, (TomlOptions)options),
            "ini" => IniSerializer.SerializeToFile(path, value, (IniOptions)options),
            "xml" => XmlSerializer.SerializeToFile(path, value, (XmlOptions)options),
            "bin" => BinaryRecordSerializer.SerializeToFile(path, value, MakeLayout(file)),
            _ => SQLiteSerializer.SerializeToTable(_db, file, value),
        };
        if (error != Error.Ok)
        {
            Expect(false, $"{path} is written: {error}");
        }
    }

    private LoadRequest Load(string format, string file, Variant target, GodotObject options = null)
    {
        string path = PathOf(format, file);
        return format switch
        {
            "json" => JsonDeserializer.RequestDeserializeFromFileInto(path, target, (JsonOptions)options),
            "csv" => CsvDeserializer.RequestDeserializeFromFileInto(path, target, (CsvOptions)options),
            "yaml" => YamlDeserializer.RequestDeserializeFromFileInto(path, target, (YamlOptions)options),
            "toml" => TomlDeserializer.RequestDeserializeFromFileInto(path, target, (TomlOptions)options),
            "ini" => IniDeserializer.RequestDeserializeFromFileInto(path, target, (IniOptions)options),
            "xml" => XmlDeserializer.RequestDeserializeFromFileInto(path, target, (XmlOptions)options),
            "bin" => BinaryRecordDeserializer.RequestDeserializeFromFileInto(path, target, MakeLayout(file)),
            _ => SQLiteDeserializer.RequestDeserializeTableInto(_db, file, target),
        };
    }

    private SignalAwaiter NextFrame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>Waits for the end of the request, or with untilBuilt for its first records. Returns how often the progress rose before 100 %.</summary>
    private async Task<int> Wait(LoadRequest request, bool untilBuilt = false)
    {
        _ended.Clear();
        request.Finished += () => _ended.Add("finished");
        request.Failed += _ => _ended.Add("failed");
        int rises = 0;
        float ratio = (float)request.GetRatio();
        ulong start = Time.GetTicksMsec();
        while (request.IsRunning() && Time.GetTicksMsec() - start < MaxWaitMsec)
        {
            if (untilBuilt && request.GetCompletedCount() > 0)
            {
                break;
            }
            await NextFrame();
            if (request.IsRunning() && (float)request.GetRatio() > ratio)
            {
                ratio = (float)request.GetRatio();
                rises++;
            }
        }
        return rises;
    }

    /// <summary>Cancels the request and waits until it would have come to its end.</summary>
    private async Task Cancel(LoadRequest request)
    {
        request.Cancel();
        for (int frame = 0; frame < 5; frame++)
        {
            await NextFrame();
        }
    }

    /// <summary>Waits for the request and returns its error, Ok when it did not fail.</summary>
    private async Task<Error> ErrorOf(LoadRequest request)
    {
        await Wait(request);
        return request.GetError();
    }

    private bool IsComplete(Items items)
        => items.Count == _count && items.Select((item, id) => item.Id == id && item.Name == $"Item {id}" && item.Price == id % 100).All(fits => fits);

    private async Task TestLoad()
    {
        bool isWeb = OS.HasFeature("web");
        if (!isWeb)
        {
            GD.Print("  SKIP  REQ-29 and REQ-30 count only in the web export");
        }
        foreach (string format in Formats)
        {
            var items = new Items();
            var request = Load(format, "items", items);
            Expect(items.Count == 0, $"REQ-12: {format}, the list is empty while the load runs");
            int rises = await Wait(request);
            Expect(request.IsFinished() && IsComplete(items), $"REQ-12: {format}, all {_count} records in file order");
            Expect(rises > 1, $"REQ-13: {format}, the progress rises in several steps ({rises})");
            if (isWeb)
            {
                Expect(IsComplete(items), $"REQ-29: {format}, the load finishes in the web export");
            }
            if (isWeb && (format is "yaml" or "toml"))
            {
                Expect(IsComplete(items), $"REQ-30: {format}, a large file loads completely");
            }
        }
    }

    private async Task TestCancel()
    {
        foreach (string format in Formats)
        {
            var old = MakeItem(-1);
            var items = new Items { old };
            var request = Load(format, "items", items);
            request.FrameBudgetMsec = 1;
            await Wait(request, untilBuilt: true);
            Expect(request.IsRunning(), $"REQ-18: {format}, the cancel comes while records are built");
            await Cancel(request);
            var byName = new ItemsByName { ["old"] = old };
            await Cancel(Load(format, "by_name", byName));
            ExpectEqual(request.GetState(), LoadRequest.State.Canceled, $"REQ-18: {format}, the load is canceled");
            Expect(items.Count == 1 && items[0] == old, $"REQ-18: {format}, the list is as before");
            Expect(byName.Count == 1 && byName.ContainsKey("old") && byName["old"] == old, $"REQ-18: {format}, the dictionary is as before");
            Expect(_ended.Count == 0, $"REQ-18: {format}, neither finished nor failed comes");
        }
    }

    private async Task TestFailure()
    {
        foreach (string format in Formats)
        {
            var old = MakeItem(-1);
            var items = new Items { old };
            var byName = new ItemsByName { ["old"] = old };
            ExpectEqual(await ErrorOf(Load(format, "missing", items)), Error.FileNotFound, $"REQ-19: {format}, a missing file");
            Expect(await ErrorOf(Load(format, "missing", byName)) != Error.Ok, $"REQ-19: {format}, a missing file for a dictionary");
            Expect(await ErrorOf(Load(format, "bad_item", items)) != Error.Ok, $"REQ-19: {format}, a value that does not fit");
            if (Broken.TryGetValue(format, out string text))
            {
                WriteText(PathOf(format, "broken"), text);
                Expect(await ErrorOf(Load(format, "broken", items)) != Error.Ok, $"REQ-19: {format}, a broken file");
                Expect(await ErrorOf(Load(format, "broken", byName)) != Error.Ok, $"REQ-19: {format}, a broken file for a dictionary");
                DirAccess.MakeDirAbsolute(PathOf(format, "folder"));
                Expect(await ErrorOf(Load(format, "folder", items)) != Error.Ok, $"REQ-19: {format}, a path that cannot be opened as a file");
                DirAccess.RemoveAbsolute(PathOf(format, "folder"));
            }
            Expect(items.Count == 1 && items[0] == old, $"REQ-19: {format}, the list is as before");
            Expect(byName.Count == 1 && byName.ContainsKey("old") && byName["old"] == old, $"REQ-19: {format}, the dictionary is as before");
        }
    }

    private async Task TestOneObject()
    {
        foreach (string format in Formats)
        {
            var item = MakeItem(1);
            var node = new Node();
            await Cancel(Load(format, "one", item));
            await Cancel(Load(format, "node", node));
            Expect(IsFirst(item), $"REQ-43: {format}, an object is as before after a cancel");
            Expect(node.ProcessPriority == 0 && node.ProcessPhysicsPriority == 0, $"REQ-43: {format}, a node is as before after a cancel");
            ExpectEqual(await ErrorOf(Load(format, "bad_item", item)), Error.InvalidData, $"REQ-43: {format}, the price does not fit");
            Expect(IsFirst(item), $"REQ-43: {format}, an object is as before after an error");
            ExpectEqual(await ErrorOf(Load(format, "bad_node", node)), Error.InvalidData, $"REQ-43: {format}, the priority does not fit");
            Expect(node.ProcessPriority == 0 && node.ProcessPhysicsPriority == 0, $"REQ-43: {format}, a node is as before after an error");
            node.Free();
        }
    }

    private async Task TestBrokenLine()
    {
        foreach (string format in Broken.Keys)
        {
            var request = Load(format, "broken", new GArray());
            await Wait(request);
            ExpectEqual(request.GetResult().GetErrorLine(), 3, $"REQ-28: {format}, the error names the line");
            Expect(request.GetResult().GetErrorMessage() != "", $"REQ-28: {format}, the error has a text");
        }
        // A bool is the byte 0 or 1.
        using (var file = FileAccess.Open(PathOf("bin", "broken"), FileAccess.ModeFlags.Write))
        {
            file.StoreBuffer([0, 1, 7]);
        }
        var layout = new BinaryLayout();
        layout.AddField("flag", BinaryLayout.FieldKind.Bool);
        var binary = BinaryRecordDeserializer.RequestDeserializeFromFileInto(PathOf("bin", "broken"), new GArray(), layout);
        await Wait(binary);
        ExpectEqual(binary.GetResult().GetErrorLine(), 3, "REQ-28: bin, the error names the record");
    }

    private async Task TestHints()
    {
        var list = Load("json", "items", MakeItem(1));
        await Wait(list);
        Expect(list.GetResult() != null && list.GetResult().GetErrorMessage().Contains("holds a list"), "REQ-36: the error says that the file holds a list");
        WriteText(PathOf("csv", "twice"), "id,price,price\n1,2,3\n");
        var twice = Load("csv", "twice", new GArray());
        await Wait(twice);
        ExpectEqual(twice.GetError(), Error.DuplicateSymbol, "REQ-37: the same column name twice is an error");
        Expect(twice.GetResult().GetErrorMessage().Contains("\"price\""), "REQ-37: the error names the column");
    }

    private void TestIniText()
    {
        const string text = "[0]\nid=7\nname=axe\n";
        var item = IniDeserializer.Deserialize(text, GD.Load<CSharpScript>("res://scripts/cs/Item.cs")).As<Item>();
        Expect(item is { Id: 7, Name: "axe" }, "REQ-38: one record with a type is that object");
        Variant plain = IniDeserializer.Deserialize(text, default(Variant));
        Variant record = plain.VariantType == Variant.Type.Array ? plain.AsGodotArray()[0] : plain;
        Expect(record.VariantType == Variant.Type.Dictionary && record.AsGodotDictionary()["id"].ToString() == "7", "REQ-39: without a type it is a dictionary");
    }

    /// <summary>The rules of the wiki that say which values come back. V-1, V-2, V-4, V-6 to V-8, V-10 and V-13 are about writing, errors or the build.</summary>
    private async Task TestValueRules()
    {
        // The class with a variable of every kind is the one of the GDScript test.
        GArray list = _ruleScript.Call("make_list").AsGodotArray();
        foreach (string format in RuleFormats)
        {
            Save(format, "rules", list);
            await ExpectSame(format, "rules", list, "V-3, V-5, V-11, T1 and T2: a list with inner objects and lists");
            Save(format, "rule", list[0]);
            var one = _ruleScript.New().AsGodotObject();
            await Wait(Load(format, "rule", one));
            ExpectEqual(AsText(one), AsText(list[0]), $"REQ-40: {format}, T4: one object");
            var byName = new ItemsByName();
            await Wait(Load(format, "by_name", byName));
            Expect(byName.Keys.SequenceEqual(["a", "b/c"]) && byName["b/c"].Name == "Item 2", $"REQ-40: {format}, T3: a dictionary of objects");
            var node = new Node();
            await Wait(Load(format, "node", node));
            Expect(node.ProcessPriority == 5 && node.ProcessPhysicsPriority == 6, $"REQ-40: {format}, T5: a node");
            node.Free();

            var options = ClassDB.Instantiate(format.ToUpperInvariant() + "Options").AsGodotObject();
            var mapping = options.Get("mapping").As<DataMapperOptions>();
            mapping.EnumForm = DataMapperOptions.EnumStyle.Number;
            mapping.ColorForm = DataMapperOptions.ColorStyle.Parts;
            mapping.NameCase = DataMapperOptions.NameStyle.Camel;
            Save(format, "forms", list, options);
            await ExpectSame(format, "forms", list, "V-14: other forms of names, enums and colors");
            if (format != "csv") // A CSV file is one table without a name.
            {
                await TestNamedList(format, list);
            }

            Godot.DataMapper.RegisterConverter(_partScript, Callable.From<GodotObject, string>(PartToText), Callable.From<string, GodotObject>(TextToPart));
            Save(format, "converted", list);
            await ExpectSame(format, "converted", list, "V-9: a converter of a class");
            Godot.DataMapper.UnregisterConverter(_partScript);
        }
    }

    private async Task TestNamedList(string format, GArray list)
    {
        var options = ClassDB.Instantiate(format.ToUpperInvariant() + "Options").AsGodotObject();
        options.Set("name", "things");
        Save(format, "named", list, options);
        await ExpectSame(format, "named", list, "V-12: a list with a name", options);
        options.Set("name", "other");
        var back = _ruleScript.Call("make_empty_list");
        Expect(await ErrorOf(Load(format, "named", back, options)) != Error.Ok, $"REQ-40: {format}, V-15: another name is an error");
    }

    private static string AsText(Variant item) => item.AsGodotObject().Call("as_text").AsString();

    private async Task ExpectSame(string format, string file, GArray list, string message, GodotObject options = null)
    {
        GArray back = _ruleScript.Call("make_empty_list").AsGodotArray();
        await Wait(Load(format, file, back, options));
        Expect(back.Select(AsText).SequenceEqual(list.Select(AsText)), $"REQ-40: {format}, {message}");
    }

    private static string PartToText(GodotObject part) => $"{part.Get("id")}:{part.Get("name")}:{part.Get("price")}";

    private GodotObject TextToPart(string text)
    {
        string[] values = text.Split(':');
        var part = _partScript.New().AsGodotObject();
        part.Set("id", values[0].ToInt());
        part.Set("name", values[1]);
        part.Set("price", values[2].ToInt());
        return part;
    }

    /// <summary>A resource request, watched as in unit-test-projects/load-requests/.</summary>
    private async Task TestResourceRequest()
    {
        const string path = Dir + "/gradient.tres";
        ResourceSaver.Save(new Gradient(), path);
        var request = new LoadRequest();
        var step = request.AddResource(path);
        int started = 0;
        int changed = 0;
        request.Started += () => started++;
        request.Changed += () => changed++;
        request.Start();
        await Wait(request);
        Expect(_ended.SequenceEqual(["finished"]), "REQ-41: finished comes once");
        Expect(started == 1 && changed > 0, "REQ-41: started and changed come");
        ExpectEqual(step.GetKind(), LoadRequest.Kind.Resource, "REQ-41: the kind of the step");
        Expect(request.GetResource(path) is Gradient, "REQ-41: the resource is there");
        ExpectEqual((double)request.GetRatio(), 1.0, "REQ-41: the progress is complete");
    }

    private async Task TestSceneChange()
    {
        // The test leaves the current scene, so that it survives the change.
        var level = new Node();
        GetTree().Root.AddChild(level);
        GetTree().CurrentScene = level;
        var next = new PackedScene();
        var nextRoot = new Node();
        next.Pack(nextRoot);
        nextRoot.Free();
        var items = new Items();
        Load("json", "items", items); // No variable holds the request.
        ExpectEqual(GetTree().ChangeSceneToPacked(next), Error.Ok, "REQ-46: the scene changes");
        ulong start = Time.GetTicksMsec();
        while (items.Count == 0 && Time.GetTicksMsec() - start < MaxWaitMsec)
        {
            await NextFrame();
        }
        Expect(!IsInstanceValid(level), "REQ-46: the old scene is gone");
        Expect(IsComplete(items), "REQ-46: the load goes on after the scene changed");
    }

    private async Task TestFreedTarget()
    {
        foreach (string format in Formats)
        {
            var node = new Node();
            var request = Load(format, "node", node);
            node.Free();
            ExpectEqual(await ErrorOf(request), Error.DoesNotExist, $"REQ-46: {format}, a freed target fails");
        }
    }
}
