using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace TruelyInteractive.YamlModule;

/// <summary>Full API test of the YAML module: YamlOptions, YamlReader, YamlWriter, YamlSerializer, YamlDeserializer. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Dir = "user://yaml_checks";
    private const int MaxFrames = 600;

    private GDScript _itemScript;

    protected override async Task RunTests()
    {
        TestDataFileResource();
        ResCleanup();
        _itemScript = GD.Load<GDScript>("res://scripts/gd/Item.gd");
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        TestScalars();
        TestReader();
        TestDocuments();
        TestRefused();
        TestRoundTrip();
        TestOneObjectAndValues();
        TestNamedEntry();
        TestWriter();
        TestOptions();
        TestLayoutFiles();
        await TestRequest();
        Cleanup();
    }

    private static void Write(string path, string text)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    private static string Read(string path) => FileAccess.GetFileAsString(path);

    private GodotObject Factory() => (GodotObject)_itemScript.New();

    private Godot.Collections.Array Items() => Factory().Call("make_items").AsGodotArray();

    private Variant TypedArray() => Factory().Call("make_typed_array");

    private static YamlOptions Named(string entry) => new YamlOptions { Name = entry };

    private void TestScalars()
    {
        string text = "a: true\nb: yes\nc: ~\nd: 0x1F\ne: 3.0\nf: 2001-12-14\ng: 'it''s'\nh: |\n  line1\n  line2\n";
        var record = YamlDeserializer.Deserialize(text).AsGodotDictionary();
        ExpectEqual(record["a"].VariantType, Variant.Type.Bool, "only true and false are booleans");
        ExpectEqual((string)record["b"], "yes", "yes is text");
        ExpectEqual(record["c"].VariantType, Variant.Type.Nil, "~ is null");
        ExpectEqual((long)record["d"], 31L, "a hex number is an int");
        ExpectEqual(record["e"].VariantType, Variant.Type.Float, "a number with a point is a float");
        ExpectEqual((string)record["f"], "2001-12-14", "a date is text");
        ExpectEqual((string)record["g"], "it's", "a single-quoted text");
        ExpectEqual((string)record["h"], "line1\nline2\n", "a block text keeps its line breaks");
    }

    private void TestReader()
    {
        string path = Dir + "/stream.yaml";
        Write(path, "- id: 1\n- id: 2\r\n- id: 3\n");
        var reader = YamlReader.Open(path);
        Expect(reader.IsOpen(), "YAMLReader.Open opens the file");
        long sum = 0;
        int count = 0;
        while (!reader.IsEof())
        {
            var record = reader.ReadRecord().AsGodotDictionary();
            sum += (long)record["id"];
            count++;
        }
        ExpectEqual(count, 3, "the reader gives every record");
        ExpectEqual(sum, 6L, "the records come in order");
        Expect(reader.GetResult().IsOk(), "no error after the last record");
        ExpectEqual(reader.ReadRecord().VariantType, Variant.Type.Nil, "ReadRecord returns null at the end");
        reader.Close();
        Expect(!reader.IsOpen(), "Close ends the reader");

        var again = YamlReader.Open(path);
        ExpectEqual(again.ReadRecords(2).Count, 2, "ReadRecords reads up to count records");
        again.Close();

        var missing = YamlReader.Open(Dir + "/missing.yaml");
        Expect(!missing.IsOpen(), "a failed open leaves the reader closed");
        ExpectEqual(missing.GetResult().GetError(), Error.FileNotFound, "the result holds the open error");
        Expect(missing.IsEof(), "a failed reader is at its end");

        string anchors = Dir + "/anchors.yaml";
        Write(anchors, "base: &b {hp: 10, speed: 2}\nunit:\n  <<: *b\n  hp: 20\ncopy: *b\n");
        var anchorReader = YamlReader.Open(anchors);
        var anchored = anchorReader.ReadRecord().AsGodotDictionary();
        var unit = (Godot.Collections.Dictionary)anchored["unit"];
        ExpectEqual((long)unit["hp"], 20L, "an own key wins over a merge key");
        ExpectEqual((long)unit["speed"], 2L, "a merge key adds the anchored keys");
        ExpectEqual((long)((Godot.Collections.Dictionary)anchored["copy"])["hp"], 10L, "an alias is a copy of the anchored value");
        anchorReader.Close();
    }

    private void TestDocuments()
    {
        string path = Dir + "/documents.yaml";
        Write(path, "- 1\n---\n- 2\n");
        var reader = YamlReader.Open(path);
        ExpectEqual(reader.ReadRecords(10).Count, 1, "only the first document is read");
        ExpectEqual(reader.GetResult().GetWarnings().Length, 1, "the reader says that more documents follow");
        reader.Close();
        var all = YamlReader.Open(path);
        ExpectEqual(all.ReadDocuments().Count, 2, "ReadDocuments gives every document");
        Expect(all.IsEof(), "the reader is at its end afterwards");
        all.Close();
        var late = YamlReader.Open(path);
        late.ReadRecord();
        ExpectEqual(late.ReadDocuments().Count, 0, "ReadDocuments after a read gives nothing");
        ExpectEqual(late.GetResult().GetError(), Error.Unavailable, "the result holds ERR_UNAVAILABLE");
        late.Close();
    }

    private void TestRefused()
    {
        var indent = YamlDeserializer.TryDeserialize("a:\n  b: 1\n c: 2\n");
        Expect(!indent.IsOk(), "a wrong indent is refused");
        ExpectEqual(indent.GetError(), Error.ParseError, "a wrong indent is a parse error");
        ExpectEqual(indent.GetErrorLine(), 3, "the error names the line");
        Expect(indent.GetErrorColumn() > 0, "the error names the column");
        ExpectEqual(indent.GetValue().VariantType, Variant.Type.Nil, "an error result has no value");
        ExpectEqual(YamlDeserializer.TryDeserialize("a: *nothing\n").GetError(), Error.ParseError, "an unknown alias is a parse error");
        ExpectEqual(YamlDeserializer.TryDeserializeFromFile(Dir + "/none.yaml").GetError(), Error.FileNotFound, "a missing file is ERR_FILE_NOT_FOUND");
    }

    private void TestRoundTrip()
    {
        string path = Dir + "/items.yaml";
        var items = Items();
        ExpectEqual(YamlSerializer.SerializeToFile(path, items), Error.Ok, "SerializeToFile writes the array");
        string text = Read(path);
        Expect(!text.Contains("$type"), "no type marker is written");
        Expect(text.StartsWith("- id: 1\n"), "records are written as a block sequence");
        var back = TypedArray();
        ExpectEqual(YamlDeserializer.DeserializeFromFileInto(path, back), Error.Ok, "DeserializeFromFileInto reads the typed array");
        var list = back.AsGodotArray();
        ExpectEqual(list.Count, 2, "both records come back");
        var first = (GodotObject)list[0];
        ExpectEqual((long)first.Get("id"), 1L, "the id");
        ExpectEqual((long)first.Get("rarity"), 1L, "the enum");
        Expect(((Color)first.Get("tint")).IsEqualApprox(new Color(1, 128f / 255f, 0)), "the color, stored as 8-bit hex");
        ExpectEqual(((string[])first.Get("tags")).Length, 2, "the packed array");
        ExpectEqual((long)((GodotObject)first.Get("child")).Get("id"), 10L, "the nested object");
        var second = (GodotObject)list[1];
        ExpectEqual((string)second.Get("label"), "bow", "the second record");
        Expect(second.Get("child").Obj == null, "a null object stays null");

        var tryText = YamlSerializer.TrySerialize(items);
        Expect(tryText.IsOk(), "TrySerialize is ok");
        ExpectEqual(tryText.GetValue().VariantType, Variant.Type.String, "TrySerialize returns the text");
        Expect(YamlSerializer.TrySerializeToFile(path, items).IsOk(), "TrySerializeToFile is ok");
        Expect(YamlDeserializer.TryDeserializeFromFileInto(path, TypedArray()).IsOk(), "TryDeserializeFromFileInto is ok");
        var backThree = TypedArray();
        Expect(YamlDeserializer.TryDeserializeInto(YamlSerializer.Serialize(items), backThree).IsOk(), "TryDeserializeInto is ok");
        ExpectEqual(backThree.AsGodotArray().Count, 2, "the text form reads the typed array too");
        ExpectEqual(YamlDeserializer.DeserializeFromFile(path).AsGodotArray().Count, 2, "without a type the plain values come back");
        ExpectEqual(YamlDeserializer.TryDeserializeFromFile(path).GetValue().AsGodotArray().Count, 2, "TryDeserializeFromFile returns the plain values");
        ExpectEqual(YamlSerializer.Serialize(new Godot.Collections.Array()), "[]\n", "an empty list is []");
    }

    private void TestOneObjectAndValues()
    {
        var item = Items()[0];
        string text = YamlSerializer.Serialize(item);
        Expect(!text.StartsWith("-"), "one object is one mapping");
        var back = (GodotObject)YamlDeserializer.Deserialize(text, _itemScript);
        ExpectEqual((long)back.Get("id"), 1L, "Deserialize builds the object from a script");
        var into = Factory();
        ExpectEqual(YamlDeserializer.DeserializeInto(text, into), Error.Ok, "DeserializeInto fills an object");
        ExpectEqual((long)((GodotObject)into.Get("child")).Get("id"), 10L, "DeserializeInto reads the nested object");
        var document = new Godot.Collections.Dictionary
        {
            ["list"] = new Godot.Collections.Array { new Godot.Collections.Array { 1, 2 }, new Godot.Collections.Array(), new Godot.Collections.Dictionary() },
            ["text"] = "",
            ["flag"] = true,
            ["word"] = "yes",
            ["number"] = "3",
        };
        var backDocument = YamlDeserializer.Deserialize(YamlSerializer.Serialize(document)).AsGodotDictionary();
        ExpectEqual(backDocument.Count, 5, "every key round-trips");
        ExpectEqual(((Godot.Collections.Array)backDocument["list"]).Count, 3, "the nested lists round-trip");
        ExpectEqual((string)backDocument["word"], "yes", "a text like a word for true stays text");
        ExpectEqual(backDocument["number"].VariantType, Variant.Type.String, "a text like a number stays text");
        ExpectEqual((long)((Godot.Collections.Array)((Godot.Collections.Array)backDocument["list"])[0])[1], 2L, "an int stays an int");
    }

    private void TestNamedEntry()
    {
        string path = Dir + "/named.yaml";
        Write(path, "# header\ntitle: Game # inline\n# the list\nitems:\n  - id: old\n# tail comment\nother:\n  a: 1\n");
        var options = Named("items");
        ExpectEqual(YamlSerializer.SerializeToFile(path, Items(), options), Error.Ok, "a named write succeeds");
        string text = Read(path);
        Expect(text.StartsWith("# header\ntitle: Game # inline\n# the list\nitems:\n"), "the entries and comments before are kept");
        Expect(text.Contains("# tail comment\nother:\n  a: 1\n"), "the entry after is kept with its comment");
        Expect(!text.Contains("old"), "the named entry is replaced");
        var back = TypedArray();
        ExpectEqual(YamlDeserializer.DeserializeFromFileInto(path, back, options), Error.Ok, "a named read takes that entry");
        ExpectEqual(back.AsGodotArray().Count, 2, "both records of the entry");
        ExpectEqual(YamlDeserializer.TryDeserializeFromFile(path, default(Variant), Named("nothing")).GetError(), Error.DoesNotExist, "a missing entry is ERR_DOES_NOT_EXIST");
        var reader = YamlReader.Open(path, options);
        ExpectEqual(reader.ReadRecords(10).Count, 2, "YAMLReader takes the named entry");
        reader.Close();
        string fresh = Dir + "/named_new.yaml";
        YamlSerializer.SerializeToFile(fresh, Items(), options);
        Expect(Read(fresh).StartsWith("items:\n  - id: 1\n"), "a new file puts the list under the entry");
    }

    private void TestWriter()
    {
        string path = Dir + "/writer.yaml";
        var writer = YamlWriter.Open(path);
        ExpectEqual(writer.WriteRecord(new Godot.Collections.Dictionary { ["id"] = "kills", ["value"] = 3 }), Error.Ok, "WriteRecord");
        var more = new Godot.Collections.Array { new Godot.Collections.Dictionary { ["id"] = "no", ["tags"] = new Godot.Collections.Array { "a" } } };
        ExpectEqual(writer.WriteRecords(more), Error.Ok, "WriteRecords");
        ExpectEqual(writer.Close(), Error.Ok, "Close finishes the file");
        ExpectEqual(Read(path), "- id: kills\n  value: 3\n- id: \"no\"\n  tags:\n    - a\n", "block style, and a text like a boolean is quoted");
        Expect(!FileAccess.FileExists(path + ".tmp"), "the temp file is gone after Close");
        var reader = YamlReader.Open(path);
        var record = reader.ReadRecord().AsGodotDictionary();
        ExpectEqual(record["value"].VariantType, Variant.Type.Int, "value reads back as int");
        reader.Close();
        Write(path, "a: [1\n");
        var bad = YamlWriter.Open(path, Named("a"));
        bad.WriteRecord(new Godot.Collections.Dictionary { ["id"] = 1 });
        ExpectEqual(bad.Close(), Error.InvalidData, "a named write into invalid YAML is refused");
        ExpectEqual(Read(path), "a: [1\n", "the old file stays untouched");
    }

    private void TestOptions()
    {
        var options = new YamlOptions();
        ExpectEqual(options.IndentWidth, 2, "the default indent width is 2");
        ExpectEqual(options.Quotes, YamlOptions.QuoteStyle.Double, "the default quote style is double");
        ExpectEqual(options.Name, "", "the default name is empty");
        Expect(options.Layout == null, "the default layout is null");
        Expect(!options.BuildOnWorker, "BuildOnWorker is off");
        Expect(options.Mapping != null, "Mapping is never null");
        options.Mapping = null;
        Expect(options.Mapping != null, "setting Mapping to null gives a fresh one");
        ExpectEqual(YamlOptions.CreateFromProjectSettings().IndentWidth, 2, "CreateFromProjectSettings uses the project setting");
        options.IndentWidth = 4;
        options.Quotes = YamlOptions.QuoteStyle.Single;
        var record = new Godot.Collections.Dictionary { ["a"] = "3", ["b"] = "line\nbreak", ["c"] = new Godot.Collections.Array { 1, 2 } };
        string text = YamlSerializer.Serialize(record, options);
        Expect(text.Contains("a: '3'\n"), "single quotes are applied");
        Expect(text.Contains("b: \"line\\nbreak\"\n"), "a text with a line break stays double-quoted");
        Expect(text.Contains("c:\n    - 1\n"), "the indent width is applied");

        options.Name = "items";
        options.BuildOnWorker = true;
        options.Mapping.Set("name_case", 2);
        string path = Dir + "/options.tres";
        ExpectEqual(ResourceSaver.Save(options, path), Error.Ok, "YAMLOptions saves as .tres");
        var loaded = GD.Load<YamlOptions>(path);
        ExpectEqual(loaded.IndentWidth, 4, "indent_width is saved");
        ExpectEqual(loaded.Quotes, YamlOptions.QuoteStyle.Single, "quotes is saved");
        ExpectEqual(loaded.Name, "items", "name is saved");
        Expect(loaded.BuildOnWorker, "BuildOnWorker is saved");
        ExpectEqual((long)loaded.Mapping.Get("name_case"), 2L, "the mapping sub-resource is saved");
    }

    private void TestLayoutFiles()
    {
        var id = new DataLayoutColumn { Name = "id", ValueType = Variant.Type.String };
        var grid = new DataLayoutColumn { Name = "grid_size", ValueType = Variant.Type.Vector2I };
        var layout = new DataLayout { Columns = new Godot.Collections.Array<DataLayoutColumn> { id, grid } };
        string path = Dir + "/stats.yaml";
        ExpectEqual(YamlSerializer.GetLayoutPath(path), Dir + "/stats_data_layout.yaml", "the layout file sits next to the data");
        ExpectEqual(YamlSerializer.GetLayoutPath(path, "objectives"), Dir + "/stats.objectives_data_layout.yaml", "one layout file per table");
        ExpectEqual(YamlSerializer.SaveLayout(path, layout), Error.Ok, "SaveLayout writes the layout file");
        string text = Read(YamlSerializer.GetLayoutPath(path));
        Expect(text.Contains("type: vector2i"), "the column key stays type");
        Expect(!text.Contains("value_type"), "value_type is not written");
        var loaded = YamlDeserializer.LoadLayout(path);
        ExpectEqual(loaded.Columns.Count, 2, "LoadLayout reads both columns");
        ExpectEqual(loaded.Columns[1].ValueType, Variant.Type.Vector2I, "type: vector2i loads into ValueType");
        ExpectEqual((string)loaded.Columns[1].Name, "grid_size", "the name");
        Expect(YamlSerializer.TrySaveLayout(path, layout, "objectives").IsOk(), "TrySaveLayout is ok");
        Expect(YamlDeserializer.TryLoadLayout(path, "objectives").IsOk(), "TryLoadLayout is ok");
        ExpectEqual(YamlDeserializer.TryLoadLayout(Dir + "/none.yaml").GetError(), Error.FileNotFound, "a missing layout file is ERR_FILE_NOT_FOUND");
    }

    private async Task Wait(LoadRequest request)
    {
        int frames = 0;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        while (request.GetState() == LoadRequest.State.Running && frames < MaxFrames)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            frames++;
        }
    }

    private async Task TestRequest()
    {
        string path = Dir + "/request.yaml";
        var writeRequest = YamlSerializer.RequestSerializeToFile(path, Items());
        await Wait(writeRequest);
        ExpectEqual(writeRequest.GetState(), LoadRequest.State.Finished, "RequestSerializeToFile finishes");
        Expect(writeRequest.GetResult().IsOk(), "the write result is ok");
        var back = TypedArray();
        var request = YamlDeserializer.RequestDeserializeFromFileInto(path, back);
        await Wait(request);
        ExpectEqual(request.GetState(), LoadRequest.State.Finished, "RequestDeserializeFromFileInto finishes");
        Expect(request.GetResult().IsOk(), "the read result is ok");
        ExpectEqual(back.AsGodotArray().Count, 2, "the request filled the typed array");
        var failed = YamlDeserializer.RequestDeserializeFromFileInto(Dir + "/gone.yaml", TypedArray());
        await Wait(failed);
        ExpectEqual(failed.GetState(), LoadRequest.State.Failed, "a missing file fails the request");
        ExpectEqual(failed.GetResult().GetError(), Error.FileNotFound, "the result holds the error");
    }

    private static void Cleanup()
    {
        using var dir = DirAccess.Open(Dir);
        foreach (string file in dir.GetFiles())
        {
            dir.Remove(file);
        }
        DirAccess.RemoveAbsolute(Dir);
    }

    // ---- #879: the resource Yaml: text, read-only data, typed export, failing files
    private const string FileDir = "user://yaml_file_resource";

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
        const string sample = "name: Axe\ntags:\n  - sharp\n  - metal\n---\nname: second\n";
        string path = ResWrite("config.yaml", sample);
        var loaded = ResourceLoader.Load(path) as Yaml;
        Expect(loaded != null && loaded.GetClass() == "YAML", "load() of a .yaml file gives a Yaml");
        ExpectEqual(loaded.GetText(), sample, "the text is kept with its comments");
        ExpectEqual(loaded.Text, sample, "Text is a property");
        ExpectEqual(loaded.GetErrorLine(), 0, "a valid file has no error line");
        Expect(ClassDB.IsParentClass("YAML", "TextFile"), "Yaml is a TextFile");
        GDict data = loaded.Data.AsGodotDictionary();
        ExpectEqual(data["name"].AsString(), "Axe", "YAML: data is the first document");
        ExpectEqual(data.Count, 2, "YAML: the second document is not in data");
        GArray tags = data["tags"].AsGodotArray();
        ExpectEqual(tags.Count, 2, "YAML: a list");
        ExpectEqual(tags[1].AsString(), "metal", "YAML: the second entry of the list");
        Expect(tags.IsReadOnly, "data is read-only at every level: a list");
        Variant before = loaded.Data;
        loaded.Set("data", new Godot.Collections.Dictionary());
        ExpectEqual(loaded.Data.ToString(), before.ToString(), "Data has no setter: assigning it changes nothing");
        string otherPath = ResWrite("other.ini", "a=1\n");
        Expect(ResourceLoader.Load(otherPath) as Yaml == null, "a field of type Yaml refuses a ini file: Load() as Yaml is null");
        var holder = new YamlHolder { Config = loaded };
        ExpectEqual(ResourceSaver.Save(holder, FileDir + "/holder.tres"), Error.Ok, "a resource with an [Export] Yaml Config saves");
        var back = ResourceLoader.Load(FileDir + "/holder.tres", "", ResourceLoader.CacheMode.Ignore) as YamlHolder;
        Expect(back != null && back.Config != null && back.Config.GetClass() == "YAML", "the typed [Export] property loads as a Yaml");
        ExpectEqual(back.Config.GetText(), sample, "the typed property has the text");
        var again = new Yaml();
        ExpectEqual(again.Load(path), Error.Ok, "Load(path) on a new Yaml reads the file");
        ExpectEqual(again.GetText(), sample, "the new Yaml has the text");
        var empty = new Yaml();
        ExpectEqual(empty.GetText(), "", "an empty Yaml has no text");
        Expect(IsEmptyValue(empty.Data), "an empty Yaml has the empty value");
        var copy = ((Yaml)loaded.Duplicate());
        ExpectEqual(copy.GetText(), sample, "Duplicate() keeps the text");
        string savePath = FileDir + "/saved.yaml";
        ExpectEqual(loaded.Save(savePath), Error.Ok, "Save(path) writes the text");
        ExpectEqual(FileAccess.GetFileAsString(savePath), sample, "Save() writes the text unchanged");
        var missing = new Yaml();
        Expect(missing.Load(FileDir + "/missing.yaml") != Error.Ok, "Load() of a missing file returns an error");
        ExpectEqual(missing.GetText(), "", "text stays as it was after a missing file");
        var failing = new (string Text, int Line)[]
        {
            ("a: 1\nb: [1, 2\n", 0),
            ("a:\n\t- x\n", 0),
        };
        foreach (var (text, line) in failing)
        {
            var broken = new Yaml();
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
