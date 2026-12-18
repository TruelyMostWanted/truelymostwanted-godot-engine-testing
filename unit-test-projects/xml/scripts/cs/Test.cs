using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace TruelyInteractive.XmlModule;

/// <summary>Full API test of the XML module: XmlOptions, XmlReader, XmlWriter, XmlSerializer, XmlDeserializer. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Path = "user://xml_checks.xml";
    private const string LayoutPath = "user://xml_checks_data_layout.xml";
    private const string Declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n";
    private GDScript _itemScript;
    private GDScript _questScript;
    private GDScript _keyedScript;

    protected override async Task RunTests()
    {
        TestDataFileResource();
        ResCleanup();
        _itemScript = GD.Load<GDScript>("res://scripts/gd/XmlItem.gd");
        _questScript = GD.Load<GDScript>("res://scripts/gd/XmlQuest.gd");
        _keyedScript = GD.Load<GDScript>("res://scripts/gd/XmlKeyed.gd");
        TestFormatRules();
        TestTypedRoundTrip();
        TestNestedAndLists();
        TestOneObjectAlone();
        TestEnumsColorsEmptyValues();
        TestNameAndOptions();
        TestForeignFiles();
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

    private Godot.Collections.Array TypedArrayOf(string kind)
    {
        var helper = GD.Load<GDScript>("res://scripts/gd/XmlTypedArrays.gd").New().AsGodotObject();
        return helper.Call("make", kind).AsGodotArray();
    }

    private static XmlOptions Named(string name)
    {
        var options = new XmlOptions();
        options.Name = name;
        return options;
    }

    private void TestFormatRules()
    {
        var first = new Godot.Collections.Dictionary { ["id"] = "first_blood", ["tags"] = new Godot.Collections.Array { "melee", "metal" }, ["reward"] = new Godot.Collections.Dictionary { ["gold"] = 50 } };
        var records = new Godot.Collections.Array { first, new Godot.Collections.Dictionary { ["id"] = "survivor" } };
        var text = XmlSerializer.Serialize(records);
        ExpectEqual(text, Declaration + "<records>\n\t<record id=\"first_blood\" tags=\"melee,metal\">\n\t\t<reward gold=\"50\"/>\n\t</record>\n\t<record id=\"survivor\"/>\n</records>\n", "values are attributes, a nested object is a child element");
        Expect(!text.Contains("$type"), "no type marker is written");
        var back = XmlDeserializer.Deserialize(text, default).AsGodotArray();
        ExpectEqual(back.Count, 2, "the file reads as two records");
        ExpectEqual((string)back[0].AsGodotDictionary()["tags"], "melee,metal", "without a type every value is text");
        var alone = new Godot.Collections.Dictionary { ["name"] = "Ada", ["position"] = new Godot.Collections.Dictionary { ["x"] = 4, ["y"] = 2 } };
        ExpectEqual(XmlSerializer.Serialize(alone), Declaration + "<records name=\"Ada\">\n\t<position x=\"4\" y=\"2\"/>\n</records>\n", "one record alone is the top element with its attributes");
        var escaped = XmlSerializer.Serialize(new Godot.Collections.Array { new Godot.Collections.Dictionary { ["a"] = "x & <y>\n\"q\"", ["b"] = new Godot.Collections.Array { "a,b", "c" } } });
        Expect(escaped.Contains("a=\"x &amp; &lt;y>&#10;&quot;q&quot;\""), "an attribute escapes & < quotes and line breaks");
        Expect(escaped.Contains("b=\"&quot;a,b&quot;,c\""), "a list of simple values is one text, an element with a comma is quoted");
        var both = XmlDeserializer.Deserialize("<items><record><id>a</id></record><record id=\"b\"/></items>", default).AsGodotArray();
        ExpectEqual((string)both[0].AsGodotDictionary()["id"], "a", "a child element with only text reads as a value");
        ExpectEqual((string)both[1].AsGodotDictionary()["id"], "b", "an attribute reads as a value");
        var compact = new XmlOptions();
        compact.Indent = "";
        var one = new Godot.Collections.Array { new Godot.Collections.Dictionary { ["id"] = "a" } };
        ExpectEqual(XmlSerializer.Serialize(one, compact), Declaration + "<records><record id=\"a\"/></records>\n", "an empty indent writes one line");
        ExpectEqual(XmlSerializer.Serialize(new Godot.Collections.Array()), Declaration + "<records/>\n", "an empty list is an empty top element");
        Expect(XmlDeserializer.TryDeserialize("<records name=\"Ada\"/>", out Godot.Collections.Dictionary single, out DataResult singleResult), "TryDeserialize<T> reads one record");
        ExpectEqual((string)single["name"], "Ada", "TryDeserialize<T> returns the typed value");
        Expect(singleResult.IsOk(), "TryDeserialize<T> returns an ok DataResult");
    }

    private void TestTypedRoundTrip()
    {
        var items = new Godot.Collections.Array { MakeItem(1), MakeItem(2) };
        var text = XmlSerializer.Serialize(items);
        Expect(text.Contains("<record id=\"1\"") && text.Contains("<record id=\"2\""), "typed objects are record elements");
        Expect(!text.Contains("$type") && !text.Contains("$script") && !text.Contains("XmlItem"), "no type marker and no class name");
        var back = XmlDeserializer.Deserialize(text, TypedArrayOf("XmlItem")).AsGodotArray();
        ExpectEqual(back.Count, 2, "the typed array reads back");
        var second = back[1].AsGodotObject();
        ExpectEqual((long)second.Get("id"), 2L, "an int variable reads from text");
        ExpectEqual((string)second.Get("label"), "torch", "a String variable reads back");
        ExpectEqual((Vector2I)second.Get("grid_size"), new Vector2I(2, 3), "a value with parts reads back from a child element");
        ExpectEqual(((string[])second.Get("tags")).Length, 2, "a list of simple values reads back from one text");
        var target = TypedArrayOf("XmlItem");
        ExpectEqual(XmlDeserializer.DeserializeInto(text, target), Error.Ok, "DeserializeInto fills a typed array");
        ExpectEqual(target.Count, 2, "the target holds both records");
        var numbers = new Godot.Collections.Array<long> { 3, 5 };
        var numbersText = XmlSerializer.Serialize(numbers);
        ExpectEqual(numbersText, Declaration + "<records>\n\t<record value=\"3\"/>\n\t<record value=\"5\"/>\n</records>\n", "a simple value is the attribute value");
        var numbersBack = XmlDeserializer.Deserialize(numbersText, new Godot.Collections.Array<long>()).AsGodotArray();
        ExpectEqual((long)numbersBack[1], 5L, "a typed array of simple values reads back");
        var prices = new Godot.Collections.Dictionary<string, long> { ["sword"] = 12, ["shield"] = 3 };
        var pricesText = XmlSerializer.Serialize(prices);
        ExpectEqual(pricesText, Declaration + "<records>\n\t<record key=\"sword\" value=\"12\"/>\n\t<record key=\"shield\" value=\"3\"/>\n</records>\n", "a dictionary is entries with the attribute key");
        var pricesBack = XmlDeserializer.Deserialize(pricesText, new Godot.Collections.Dictionary<string, long>()).AsGodotDictionary();
        ExpectEqual((long)pricesBack["sword"], 12L, "a typed dictionary reads back");
    }

    private void TestNestedAndLists()
    {
        var quest = (GodotObject)_questScript.New();
        quest.Set("id", "first_blood");
        var reward = (GodotObject)GD.Load<GDScript>("res://scripts/gd/XmlReward.gd").New();
        reward.Set("gold", 50);
        quest.Set("reward", reward);
        var objectiveScript = GD.Load<GDScript>("res://scripts/gd/XmlObjective.gd");
        var objectives = TypedArrayOf("XmlObjective");
        for (var i = 0; i < 2; i++)
        {
            var objective = (GodotObject)objectiveScript.New();
            objective.Set("text", "kill " + i);
            objective.Set("count", i + 1);
            objectives.Add(objective);
        }
        quest.Set("objectives", objectives);
        var text = XmlSerializer.Serialize(new Godot.Collections.Array { quest });
        Expect(text.Contains("<reward gold=\"50\""), "a nested object is a child element");
        Expect(text.Contains("<objectives>") && text.Contains("<record text=\"kill 1\" count=\"2\"/>"), "a list inside an object is record elements below the variable");
        var back = XmlDeserializer.Deserialize(text, TypedArrayOf("XmlQuest")).AsGodotArray();
        ExpectEqual(back.Count, 1, "the quest reads back");
        var restored = back[0].AsGodotObject();
        ExpectEqual((long)restored.Get("reward").AsGodotObject().Get("gold"), 50L, "the nested object reads back");
        ExpectEqual(restored.Get("objectives").AsGodotArray().Count, 2, "the list reads back");
    }

    private void TestOneObjectAlone()
    {
        var text = XmlSerializer.Serialize(MakeItem(5));
        Expect(text.Contains("<records id=\"5\""), "one object alone is the top element with its attributes");
        Expect(text.Contains("<grid_size x=\"2\" y=\"3\"/>"), "its value with parts is a child element");
        var item = XmlDeserializer.Deserialize(text, _itemScript).AsGodotObject();
        ExpectEqual((long)item.Get("id"), 5L, "one object alone reads back");
        var target = (GodotObject)_itemScript.New();
        ExpectEqual(XmlDeserializer.DeserializeInto(text, target), Error.Ok, "DeserializeInto fills an object");
        ExpectEqual((long)target.Get("id"), 5L, "the object is filled");
    }

    private void TestEnumsColorsEmptyValues()
    {
        var text = XmlSerializer.Serialize(MakeItem(1));
        Expect(text.Contains("rarity=\"rare\""), "an enum is written by name");
        Expect(text.Contains("tint=\"#ff8000ff\""), "a color is written as #rrggbbaa");
        var item = XmlDeserializer.Deserialize(text, _itemScript).AsGodotObject();
        ExpectEqual((long)item.Get("rarity"), 1L, "the enum name reads back");
        Expect(((Color)item.Get("tint")).IsEqualApprox(new Color(1, 128f / 255f, 0)), "the color reads back");
        var empty = XmlDeserializer.Deserialize("<records id=\"3\" label=\"\" tags=\"\"/>", _itemScript).AsGodotObject();
        ExpectEqual((long)empty.Get("id"), 3L, "a value beside empty values reads");
        ExpectEqual((string)empty.Get("label"), "", "an empty text reads as an empty String");
        var clash = XmlDeserializer.Deserialize("<records value=\"9\"/>", _itemScript).AsGodotObject();
        ExpectEqual((long)clash.Get("value"), 9L, "a variable called value is a normal attribute");
    }

    private void TestNameAndOptions()
    {
        var options = Named("items");
        var stats = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { ["id"] = "kills", ["value"] = 3 },
            new Godot.Collections.Dictionary { ["id"] = "deaths", ["value"] = 1 },
        };
        var text = XmlSerializer.Serialize(stats, options);
        ExpectEqual(text, Declaration + "<items>\n\t<record id=\"kills\" value=\"3\"/>\n\t<record id=\"deaths\" value=\"1\"/>\n</items>\n", "a name gives the top element");
        var back = XmlDeserializer.Deserialize(text, default, options).AsGodotArray();
        ExpectEqual(back.Count, 2, "a read with a name takes exactly that element");
        var entries = new XmlOptions();
        entries.RecordName = "stat";
        Expect(XmlSerializer.Serialize(stats, entries).Contains("<stat id=\"kills\" value=\"3\"/>"), "RecordName names the entries");
        ExpectEqual(XmlDeserializer.Deserialize(XmlSerializer.Serialize(stats, entries), default).AsGodotArray().Count, 2, "a read ignores the names of the entries");
        ExpectEqual(XmlOptions.CreateFromProjectSettings().Indent, "\t", "the project setting data_files/xml/indent defaults to a tab");
        ExpectEqual(new XmlOptions().RecordName, "record", "the entries are record elements by default");
        Expect(new XmlOptions().Mapping != null, "Mapping is never null");
    }

    private void TestForeignFiles()
    {
        var text = "<?xml version=\"1.0\"?>\n<!DOCTYPE root [<!ENTITY e \"x\">]>\n<!-- c -->\n<root xmlns:a=\"urn:a\">\n<a:item id=\"1\">hello<![CDATA[ <b> ]]></a:item>\n<a:item id=\"2\"/>\n</root>";
        var result = XmlDeserializer.TryDeserialize(text, default);
        Expect(result.IsOk(), "a foreign file reads");
        ExpectEqual(result.GetWarnings().Length, 1, "a DOCTYPE is skipped with a warning");
        var root = result.GetValue().AsGodotDictionary();
        ExpectEqual((string)root["xmlns:a"], "urn:a", "a top element with an attribute is one record");
        var items = root["a:item"].AsGodotArray();
        ExpectEqual(items.Count, 2, "a name used twice is a list, a namespace prefix stays in the name");
        ExpectEqual((string)items[0].AsGodotDictionary()["text"], "hello <b>", "text and CDATA are read as the value text");
        var decoded = XmlDeserializer.Deserialize("<l><record>a&amp;b&#65;</record></l>", default).AsGodotArray();
        ExpectEqual((string)decoded[0], "a&bA", "entities and character numbers are decoded");
    }

    private void TestErrors()
    {
        var missing = XmlDeserializer.TryDeserialize(XmlSerializer.Serialize(new Godot.Collections.Array { new Godot.Collections.Dictionary { ["id"] = "a" } }, Named("items")), default, Named("quests"));
        ExpectEqual(missing.GetError(), Error.DoesNotExist, "a name that is not the top element fails with DoesNotExist");
        var mismatch = XmlDeserializer.TryDeserialize("<a>\n<b>\n</a>", default);
        ExpectEqual(mismatch.GetError(), Error.ParseError, "a wrong end tag fails with ParseError");
        ExpectEqual(mismatch.GetErrorLine(), 3, "the error has its line");
        Expect(mismatch.GetValue().VariantType == Variant.Type.Nil, "an error carries no value");
        ExpectEqual(XmlDeserializer.TryDeserialize("", default).GetError(), Error.ParseError, "a text without an element fails");
        ExpectEqual(XmlDeserializer.TryDeserialize("<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?><a/>", default).GetError(), Error.InvalidData, "another encoding than UTF-8 fails with InvalidData");
        var wrongFile = XmlDeserializer.TryDeserializeFromFileInto("user://xml_does_not_exist.xml", new Godot.Collections.Array());
        Expect(!wrongFile.IsOk(), "a missing file fails");
        var badValue = XmlDeserializer.TryDeserialize("<records id=\"abc\"/>", _itemScript);
        Expect(!badValue.IsOk(), "a value that does not convert fails");
        ExpectEqual(badValue.GetErrorVariable(), "id", "the error names the variable");
        var invalid = XmlSerializer.TrySerialize(new Godot.Collections.Array { new Godot.Collections.Dictionary { ["v"] = "\u0001" } });
        ExpectEqual(invalid.GetError(), Error.InvalidData, "a character XML cannot hold fails with InvalidData");
        ExpectEqual(invalid.GetErrorVariable(), "v", "the error names the variable");
        var clash = XmlSerializer.TrySerialize(new Godot.Collections.Dictionary { ["a"] = (GodotObject)_keyedScript.New() });
        ExpectEqual(clash.GetError(), Error.DuplicateSymbol, "a variable called key in a dictionary entry fails with DuplicateSymbol");
        var keyed = new Godot.Collections.Array { (GodotObject)_keyedScript.New() };
        Expect(XmlSerializer.TrySerialize(keyed).IsOk(), "the same class in an array is written");
    }

    private void TestFilesAndLayout()
    {
        var items = new Godot.Collections.Array { MakeItem(7) };
        ExpectEqual(XmlSerializer.SerializeToFile(Path, items), Error.Ok, "SerializeToFile writes the file");
        Expect(!FileAccess.FileExists(Path + ".tmp"), "the temp file is renamed");
        Expect(FileAccess.GetFileAsString(Path).Contains("<xml_checks>"), "the file name is the top element");
        Expect(FileAccess.FileExists(LayoutPath), "the layout file is written next to the data");
        var layoutText = FileAccess.GetFileAsString(LayoutPath);
        Expect(layoutText.Contains("type=") && !layoutText.Contains("value_type"), "the layout file keeps the column key type");
        var records = XmlDeserializer.DeserializeFromFile(Path, default).AsGodotArray();
        ExpectEqual((long)records[0].AsGodotDictionary()["id"], 7L, "a read without a type is typed by the layout file");
        var typed = XmlDeserializer.DeserializeFromFile(Path, TypedArrayOf("XmlItem")).AsGodotArray();
        ExpectEqual((long)typed[0].AsGodotObject().Get("id"), 7L, "DeserializeFromFile reads typed objects");
        var target = TypedArrayOf("XmlItem");
        ExpectEqual(XmlDeserializer.DeserializeFromFileInto(Path, target), Error.Ok, "DeserializeFromFileInto fills the target");
        Expect(XmlDeserializer.TryDeserializeFromFileInto(Path, target).IsOk(), "TryDeserializeFromFileInto is ok");
        var replacement = new Godot.Collections.Array { new Godot.Collections.Dictionary { ["id"] = "new" } };
        ExpectEqual(XmlSerializer.SerializeToFile(Path, replacement, Named("other")), Error.Ok, "a write replaces the whole file");
        var written = FileAccess.GetFileAsString(Path);
        Expect(written.Contains("<other>") && !written.Contains("xml_checks"), "the new top element replaces the old file");
    }

    private void TestReaderWriter()
    {
        var writer = XmlWriter.Open(Path);
        var records = new Godot.Collections.Array();
        foreach (var id in new[] { "a", "b", "c" })
        {
            records.Add(new Godot.Collections.Dictionary { ["id"] = id });
        }
        ExpectEqual(writer.WriteRecords(records), Error.Ok, "WriteRecords writes");
        ExpectEqual(writer.Close(), Error.Ok, "Close renames the temp file");
        var reader = XmlReader.Open(Path);
        Expect(reader.IsOpen(), "the reader is open");
        Expect(!reader.IsEof(), "IsEof is false before the last record");
        ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["id"], "a", "ReadRecord returns the first record");
        ExpectEqual(reader.ReadRecords(5).Count, 2, "ReadRecords returns the rest");
        Expect(reader.IsEof(), "IsEof after the last record");
        Expect(reader.ReadRecord().VariantType == Variant.Type.Nil, "ReadRecord returns null at the end");
        Expect(reader.GetResult().IsOk(), "the result is ok");
        Expect(reader.GetLine() > 0, "GetLine counts lines");
        reader.Close();
        var missing = XmlReader.Open("user://xml_does_not_exist.xml");
        Expect(!missing.IsOpen(), "open of a missing file returns a reader that is not open");
        Expect(missing.GetResult().GetError() != Error.Ok, "and its result holds the error");
    }

    private async Task TestRequests()
    {
        var items = new Godot.Collections.Array { MakeItem(3) };
        var save = XmlSerializer.RequestSerializeToFile(Path, items);
        await ToSignal(save, LoadRequest.SignalName.Finished);
        Expect(save.GetResult().IsOk(), "RequestSerializeToFile writes the file");
        var target = TypedArrayOf("XmlItem");
        var load = XmlDeserializer.RequestDeserializeFromFileInto(Path, target);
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

    // ---- #879: the resource Xml: text, read-only data, typed export, failing files
    private const string FileDir = "user://xml_file_resource";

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
        const string sample = "<?xml version=\"1.0\"?>\n<!-- c -->\n<level name=\"Forest\"><spawn x=\"4\"/>Go</level>\n";
        string path = ResWrite("config.xml", sample);
        var loaded = ResourceLoader.Load(path) as Xml;
        Expect(loaded != null && loaded.GetClass() == "XML", "load() of a .xml file gives a Xml");
        ExpectEqual(loaded.GetText(), sample, "the text is kept with its comments");
        ExpectEqual(loaded.Text, sample, "Text is a property");
        ExpectEqual(loaded.GetErrorLine(), 0, "a valid file has no error line");
        Expect(ClassDB.IsParentClass("XML", "TextFile"), "Xml is a TextFile");
        GDict data = loaded.Data.AsGodotDictionary();
        ExpectEqual(data["name"].AsString(), "level", "XML: the root element");
        ExpectEqual(data["attributes"].AsGodotDictionary()["name"].AsString(), "Forest", "XML: an attribute");
        GArray children = data["children"].AsGodotArray();
        ExpectEqual(children.Count, 2, "XML: the element and the text are the children");
        GDict spawn = children[0].AsGodotDictionary();
        ExpectEqual(spawn["name"].AsString(), "spawn", "XML: a child element");
        ExpectEqual(spawn["attributes"].AsGodotDictionary()["x"].AsString(), "4", "XML: the attribute of a child");
        ExpectEqual(children[1].AsString(), "Go", "XML: text is also a String among the children");
        ExpectEqual(data["text"].AsString(), "Go", "XML: text of the element");
        Expect(children.IsReadOnly, "data is read-only at every level: the children");
        Expect(spawn.IsReadOnly, "data is read-only at every level: a child");
        Variant before = loaded.Data;
        loaded.Set("data", new Godot.Collections.Dictionary());
        ExpectEqual(loaded.Data.ToString(), before.ToString(), "Data has no setter: assigning it changes nothing");
        string otherPath = ResWrite("other.csv", "a,b\n1,2\n");
        Expect(ResourceLoader.Load(otherPath) as Xml == null, "a field of type Xml refuses a csv file: Load() as Xml is null");
        var holder = new XmlHolder { Config = loaded };
        ExpectEqual(ResourceSaver.Save(holder, FileDir + "/holder.tres"), Error.Ok, "a resource with an [Export] Xml Config saves");
        var back = ResourceLoader.Load(FileDir + "/holder.tres", "", ResourceLoader.CacheMode.Ignore) as XmlHolder;
        Expect(back != null && back.Config != null && back.Config.GetClass() == "XML", "the typed [Export] property loads as a Xml");
        ExpectEqual(back.Config.GetText(), sample, "the typed property has the text");
        var again = new Xml();
        ExpectEqual(again.Load(path), Error.Ok, "Load(path) on a new Xml reads the file");
        ExpectEqual(again.GetText(), sample, "the new Xml has the text");
        var empty = new Xml();
        ExpectEqual(empty.GetText(), "", "an empty Xml has no text");
        Expect(IsEmptyValue(empty.Data), "an empty Xml has the empty value");
        var copy = ((Xml)loaded.Duplicate());
        ExpectEqual(copy.GetText(), sample, "Duplicate() keeps the text");
        string savePath = FileDir + "/saved.xml";
        ExpectEqual(loaded.Save(savePath), Error.Ok, "Save(path) writes the text");
        ExpectEqual(FileAccess.GetFileAsString(savePath), sample, "Save() writes the text unchanged");
        var missing = new Xml();
        Expect(missing.Load(FileDir + "/missing.xml") != Error.Ok, "Load() of a missing file returns an error");
        ExpectEqual(missing.GetText(), "", "text stays as it was after a missing file");
        var failing = new (string Text, int Line)[]
        {
            ("<a>\n<b>\n</a>\n", 3),
            ("<a>", 0),
        };
        foreach (var (text, line) in failing)
        {
            var broken = new Xml();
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
