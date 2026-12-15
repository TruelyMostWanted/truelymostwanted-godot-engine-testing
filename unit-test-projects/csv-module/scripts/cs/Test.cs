using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace TruelyInteractive.CsvModule;

/// <summary>Full API test of Csv Module: CsvReader, CsvWriter, CsvSerializer, CsvDeserializer, CsvOptions. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Path = "user://csv_module_test.csv";
    private GDScript _itemScript;

    protected override Task RunTests()
    {
        TestDataFileResource();
        TestDataFileCsvExtras();
        ResCleanup();
        _itemScript = GD.Load<GDScript>("res://scripts/gd/Item.gd");
        TestSerialize();
        TestRoundTripTyped();
        TestOneObject();
        TestReader();
        TestWriter();
        TestOptions();
        TestFiles();
        TestErrors();
        Cleanup();
        return Task.CompletedTask;
    }

    private GodotObject MakeItem(string label, long power, long rarity)
    {
        var item = (GodotObject)_itemScript.New();
        item.Set("label", label);
        item.Set("power", power);
        item.Set("rarity", rarity);
        return item;
    }

    private static Godot.Collections.Dictionary Record(string id, long power)
    {
        return new Godot.Collections.Dictionary { ["id"] = id, ["power"] = power };
    }

    private void TestSerialize()
    {
        var records = new Godot.Collections.Array { Record("sword", 3), Record("shield", 5) };
        var text = CsvSerializer.Serialize(records);
        ExpectEqual(text, "id,power\nsword,3\nshield,5\n", "Serialize writes the column names, then the rows");
        Expect(!text.Contains("$type"), "no type marker in the text");
        var back = CsvDeserializer.Deserialize(text).AsGodotArray();
        ExpectEqual(back.Count, 2, "Deserialize reads two records");
        ExpectEqual((string)((Godot.Collections.Dictionary)back[1])["power"], "5", "Deserialize without a type reads text");
    }

    private void TestRoundTripTyped()
    {
        var items = new Godot.Collections.Array { MakeItem("sword", 3, 1), MakeItem("", 5, 0) };
        var text = CsvSerializer.Serialize(items);
        Expect(text.StartsWith("label,power,rarity\n"), "the header holds the variable names");
        var typed = _itemScript.Call("make_typed_array").AsGodotArray();
        var err = CsvDeserializer.DeserializeInto(text, typed);
        ExpectEqual(err, Error.Ok, "DeserializeInto returns OK");
        ExpectEqual(typed.Count, 2, "two objects are back");
        var first = typed[0].AsGodotObject();
        ExpectEqual((string)first.Get("label"), "sword", "label round trips");
        ExpectEqual((long)first.Get("rarity"), 1L, "the enum round trips");
        ExpectEqual((string)typed[1].AsGodotObject().Get("label"), "", "an empty value stays empty");
    }

    private void TestOneObject()
    {
        var result = CsvSerializer.TrySerialize(MakeItem("bow", 7, 1));
        Expect(result.IsOk(), "TrySerialize of one object is ok");
        var item = CsvDeserializer.Deserialize(result.GetValue().AsString(), _itemScript).AsGodotObject();
        ExpectEqual((string)item.Get("label"), "bow", "one object round trips");
        ExpectEqual((long)item.Get("power"), 7L, "its number round trips");
    }

    private void TestReader()
    {
        using (var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write))
        {
            file.StoreString("id;note\n1;\"a;b\"\n2;\"two\nlines\"\n");
        }
        var reader = CsvReader.Open(Path);
        Expect(reader.IsOpen(), "Open opens the file");
        ExpectEqual(reader.GetSeparator(), ";", "the separator is detected");
        ExpectEqual(reader.GetColumnNames().Length, 2, "two column names");
        var first = reader.ReadRecord().AsGodotDictionary();
        ExpectEqual((string)first["note"], "a;b", "a quoted cell keeps the separator");
        var second = reader.ReadRecord().AsGodotDictionary();
        ExpectEqual((string)second["note"], "two\nlines", "a quoted cell keeps the line break");
        Expect(reader.ReadRecord().VariantType == Variant.Type.Nil, "no record after the last one");
        Expect(reader.IsEof(), "the end is reached");
        reader.Close();
    }

    private void TestWriter()
    {
        var writer = CsvWriter.Open(Path);
        ExpectEqual(writer.WriteRecord(Record("a,b", 1)), Error.Ok, "WriteRecord returns OK");
        ExpectEqual(writer.Close(), Error.Ok, "Close returns OK");
        using var file = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        ExpectEqual(file.GetAsText(), "id,power\n\"a,b\",1\n", "a cell with the separator is quoted");
    }

    private void TestOptions()
    {
        var options = new CsvOptions { Separator = ";", LineEnding = (CsvOptions.LineEndingStyle)1 };
        var records = new Godot.Collections.Array { new Godot.Collections.Dictionary { ["a"] = 1, ["b"] = 2 } };
        ExpectEqual(CsvSerializer.Serialize(records, options), "a;b\r\n1;2\r\n", "separator and line ending are used");
        var plain = new CsvOptions();
        Expect(plain.Header, "header is on by default");
        ExpectEqual(plain.Separator, "", "the separator is empty (detected) by default");
        Expect(CsvOptions.CreateFromProjectSettings() != null, "CreateFromProjectSettings returns options");
    }

    private void TestFiles()
    {
        var records = new Godot.Collections.Array { Record("x", 1) };
        ExpectEqual(CsvSerializer.SerializeToFile(Path, records), Error.Ok, "SerializeToFile returns OK");
        Expect(FileAccess.FileExists(Path), "the file exists");
        var back = CsvDeserializer.DeserializeFromFile(Path).AsGodotArray();
        ExpectEqual((string)((Godot.Collections.Dictionary)back[0])["id"], "x", "DeserializeFromFile reads the record");
    }

    private void TestErrors()
    {
        var typed = _itemScript.Call("make_typed_array").AsGodotArray();
        var result = CsvDeserializer.TryDeserializeFromFileInto("user://csv_module_missing.csv", typed);
        Expect(!result.IsOk(), "a missing file is an error result");
        ExpectEqual(result.GetError(), Error.FileNotFound, "the error is FileNotFound");
        Expect(result.GetValue().VariantType == Variant.Type.Nil, "an error carries no value");
        var clash = CsvSerializer.TrySerialize(new Godot.Collections.Array { new Godot.Collections.Dictionary { ["index"] = 1 } });
        Expect(!clash.IsOk(), "a variable named like a generated column is refused");
        ExpectEqual(clash.GetErrorVariable(), "index", "the error names the variable");
    }

    private void Cleanup()
    {
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
    }

    // ---- #879: the resource Csv: text, read-only data, typed export, failing files
    private const string FileDir = "user://csv_file_resource";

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
        const string sample = "id,name\n1,Axe\n2,Bow\n";
        string path = ResWrite("config.csv", sample);
        var loaded = ResourceLoader.Load(path) as Csv;
        Expect(loaded != null && loaded.GetClass() == "CSV", "load() of a .csv file gives a Csv");
        ExpectEqual(loaded.GetText(), sample, "the text is kept with its comments");
        ExpectEqual(loaded.Text, sample, "Text is a property");
        ExpectEqual(loaded.GetErrorLine(), 0, "a valid file has no error line");
        Expect(ClassDB.IsParentClass("CSV", "TextFile"), "Csv is a TextFile");
        GArray data = loaded.Data.AsGodotArray();
        ExpectEqual(data.Count, 2, "CSV: one Dictionary per line, the header is not a line");
        ExpectEqual(data[1].AsGodotDictionary()["name"].AsString(), "Bow", "CSV: column name to String");
        ExpectEqual(data[1].AsGodotDictionary()["id"].VariantType, Variant.Type.String, "CSV: every cell is a String");
        Expect(data[0].AsGodotDictionary().IsReadOnly, "data is read-only at every level: a line");
        Variant before = loaded.Data;
        loaded.Set("data", new Godot.Collections.Dictionary());
        ExpectEqual(loaded.Data.ToString(), before.ToString(), "Data has no setter: assigning it changes nothing");
        string otherPath = ResWrite("other.xml", "<a/>");
        Expect(ResourceLoader.Load(otherPath) as Csv == null, "a field of type Csv refuses a xml file: Load() as Csv is null");
        var holder = new CsvHolder { Config = loaded };
        ExpectEqual(ResourceSaver.Save(holder, FileDir + "/holder.tres"), Error.Ok, "a resource with an [Export] Csv Config saves");
        var back = ResourceLoader.Load(FileDir + "/holder.tres", "", ResourceLoader.CacheMode.Ignore) as CsvHolder;
        Expect(back != null && back.Config != null && back.Config.GetClass() == "CSV", "the typed [Export] property loads as a Csv");
        ExpectEqual(back.Config.GetText(), sample, "the typed property has the text");
        var again = new Csv();
        ExpectEqual(again.Load(path), Error.Ok, "Load(path) on a new Csv reads the file");
        ExpectEqual(again.GetText(), sample, "the new Csv has the text");
        var empty = new Csv();
        ExpectEqual(empty.GetText(), "", "an empty Csv has no text");
        Expect(IsEmptyValue(empty.Data), "an empty Csv has the empty value");
        var copy = ((Csv)loaded.Duplicate());
        ExpectEqual(copy.GetText(), sample, "Duplicate() keeps the text");
        string savePath = FileDir + "/saved.csv";
        ExpectEqual(loaded.Save(savePath), Error.Ok, "Save(path) writes the text");
        ExpectEqual(FileAccess.GetFileAsString(savePath), sample, "Save() writes the text unchanged");
        var missing = new Csv();
        Expect(missing.Load(FileDir + "/missing.csv") != Error.Ok, "Load() of a missing file returns an error");
        ExpectEqual(missing.GetText(), "", "text stays as it was after a missing file");
        var failing = new (string Text, int Line)[]
        {
            ("a,,c\n1,2,3\n", 1),
            ("a,a\n1,2\n", 1),
            ("a,b\n1,2,3\n", 2),
        };
        foreach (var (text, line) in failing)
        {
            var broken = new Csv();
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

    private void TestDataFileCsvExtras()
    {
        // A header with names that differ only by case: both are keys of data.
        const string twoNames = "Name,name\n1,2\n";
        var csv = new Csv();
        csv.SetText(twoNames);
        ExpectEqual(csv.GetErrorLine(), 0, "the header Name,name loads");
        ExpectEqual(string.Join(",", csv.Data.AsGodotArray()[0].AsGodotDictionary().Keys), "Name,name", "the header Name,name gives two keys");
        var plain = CsvDeserializer.Deserialize(twoNames).AsGodotArray();
        ExpectEqual(string.Join(",", plain[0].AsGodotDictionary().Keys), "Name,name", "CsvDeserializer.Deserialize(text) gives both keys");
        ExpectEqual(plain[0].AsGodotDictionary()["name"].AsString(), "2", "the key name is the second column");
        var byClass = CsvDeserializer.TryDeserialize("Label,label,power\nx,y,1\n", "CsvmItem");
        ExpectEqual(byClass.GetError(), Error.DuplicateSymbol, "with a class, Label,label is ERR_DUPLICATE_SYMBOL");
        ExpectEqual(byClass.GetErrorLine(), 1, "with a class, the error is on line 1");
        var options = new CsvOptions { Layout = DataLayout.CreateFromClass("CsvmItem") };
        var byLayout = CsvDeserializer.TryDeserialize("Label,label,power\nx,y,1\n", default, options);
        ExpectEqual(byLayout.GetError(), Error.DuplicateSymbol, "with a layout, Label,label is ERR_DUPLICATE_SYMBOL");
        ExpectEqual(byLayout.GetErrorLine(), 1, "with a layout, the error is on line 1");

        // A .tsv has a tab as separator; commas in the header are part of the names.
        string tsvPath = ResWrite("commas.tsv", "a,b\tc\n1,2\t3\n");
        var tsv = new Csv();
        ExpectEqual(tsv.Load(tsvPath), Error.Ok, "a .tsv with commas in the header loads");
        GDict line = tsv.Data.AsGodotArray()[0].AsGodotDictionary();
        ExpectEqual(string.Join("|", line.Keys), "a,b|c", "the header of a .tsv splits at the tab only");
        ExpectEqual(line["a,b"].AsString(), "1,2", "a cell of a .tsv keeps its comma");
        var typed = ResourceLoader.Load(tsvPath) as Csv;
        Expect(typed != null && typed.GetClass() == "CSV", "load() of a .tsv gives a Csv");
        var semicolon = new Csv();
        semicolon.SetText("a;b\n1;2\n");
        ExpectEqual(string.Join(",", semicolon.Data.AsGodotArray()[0].AsGodotDictionary().Keys), "a,b", "a .csv with a semicolon separator is detected");
    }
}
