using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.SerializeMenus;

/// <summary>Cases S4 and D1 of the Serialize and Deserialize menus (#869): the file on disk equals the API result, the filled array equals the file. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Dir = "user://serialize_menus_checks";

    private GDScript _recordScript;

    private sealed record Format(
        string Name,
        string Ext,
        Func<string, Variant, Error> Write,
        Func<Variant, string> Text,
        Func<string, Variant, Error> ReadInto,
        Func<string, int, Godot.Collections.Array> Preview);

    protected override Task RunTests()
    {
        _recordScript = GD.Load<GDScript>("res://scripts/gd/Record.gd");
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        foreach (Format format in Formats())
        {
            TestFormat(format);
        }
        TestNestedDictionary();
        Cleanup();
        return Task.CompletedTask;
    }

    private static List<Format> Formats() => new()
    {
        new("JSON", "json", (p, v) => JsonSerializer.SerializeToFile(p, v), v => JsonSerializer.Serialize(v), (p, t) => JsonDeserializer.DeserializeFromFileInto(p, t),
            (p, n) => { var r = JsonReader.Open(p); var a = r.ReadRecords(n); r.Close(); return a; }),
        new("YAML", "yaml", (p, v) => YamlSerializer.SerializeToFile(p, v), v => YamlSerializer.Serialize(v), (p, t) => YamlDeserializer.DeserializeFromFileInto(p, t),
            (p, n) => { var r = YamlReader.Open(p); var a = r.ReadRecords(n); r.Close(); return a; }),
        new("TOML", "toml", (p, v) => TomlSerializer.SerializeToFile(p, v), v => TomlSerializer.Serialize(v), (p, t) => TomlDeserializer.DeserializeFromFileInto(p, t),
            (p, n) => { var r = TomlReader.Open(p); var a = r.ReadRecords(n); r.Close(); return a; }),
        new("XML", "xml", (p, v) => XmlSerializer.SerializeToFile(p, v), v => XmlSerializer.Serialize(v), (p, t) => XmlDeserializer.DeserializeFromFileInto(p, t),
            (p, n) => { var r = XmlReader.Open(p); var a = r.ReadRecords(n); r.Close(); return a; }),
        new("INI", "ini", (p, v) => IniSerializer.SerializeToFile(p, v), v => IniSerializer.Serialize(v), (p, t) => IniDeserializer.DeserializeFromFileInto(p, t),
            (p, n) => { var r = IniReader.Open(p); var a = r.ReadRecords(n); r.Close(); return a; }),
        new("CSV", "csv", (p, v) => CsvSerializer.SerializeToFile(p, v), v => CsvSerializer.Serialize(v), (p, t) => CsvDeserializer.DeserializeFromFileInto(p, t),
            (p, n) => { var r = CsvReader.Open(p); var a = r.ReadRecords(n); r.Close(); return a; }),
    };

    private static string Read(string path) => FileAccess.GetFileAsString(path);

    private GodotObject Factory() => (GodotObject)_recordScript.New();

    private void TestFormat(Format format)
    {
        string name = format.Name;
        string path = $"{Dir}/records.{format.Ext}";
        Variant items = Factory().Call("make_items");
        // S4: the file on disk equals the API result.
        ExpectEqual(format.Write(path, items), Error.Ok, $"{name}: write the array of 3 records");
        string text = Read(path);
        Expect(text.Length > 0, $"{name}: the file is not empty");
        ExpectEqual(text, format.Text(items), $"{name}: the file equals the serialize() result");
        Expect(!text.Contains("$type"), $"{name}: no type marker is written");
        // D1: the filled array equals the file.
        Variant back = Factory().Call("make_typed_array");
        ExpectEqual(format.ReadInto(path, back), Error.Ok, $"{name}: read the file into a typed array");
        var list = back.AsGodotArray();
        ExpectEqual(list.Count, 3, $"{name}: all 3 records come back");
        if (list.Count == 3)
        {
            var first = (GodotObject)list[0];
            var second = (GodotObject)list[1];
            var third = (GodotObject)list[2];
            ExpectEqual((long)first.Get("id") + (long)second.Get("id") * 10 + (long)third.Get("id") * 100, 321L, $"{name}: the ids");
            ExpectEqual((string)third.Get("label"), "item3", $"{name}: the label");
            Expect(Mathf.IsEqualApprox((double)second.Get("price"), 3.0), $"{name}: the price");
            var preview = format.Preview(path, 3);
            ExpectEqual(preview.Count, 3, $"{name}: the preview reads the first 3 records");
            if (preview.Count == 3)
            {
                ExpectEqual(preview[0].AsGodotDictionary()["id"].ToString(), ((long)first.Get("id")).ToString(), $"{name}: the preview record 1 equals the filled array");
                ExpectEqual(preview[2].AsGodotDictionary()["label"].ToString(), (string)third.Get("label"), $"{name}: the preview record 3 equals the filled array");
            }
        }
        ExpectEqual(format.Preview(path, 2).Count, 2, $"{name}: a preview of 2 stops after 2 records");
    }

    private void TestNestedDictionary()
    {
        var weapons = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "id", 1 }, { "name", "bow" } },
            new Godot.Collections.Dictionary { { "id", 2 }, { "name", "axe" } },
        };
        var value = new Godot.Collections.Dictionary { { "weapons", weapons } };
        string path = Dir + "/nested.json";
        ExpectEqual(JsonSerializer.SerializeToFile(path, value), Error.Ok, "nested Dictionary: JSON write");
        ExpectEqual(Read(path), JsonSerializer.Serialize(value), "nested Dictionary: the file equals the serialize() result");
        var back = JsonDeserializer.DeserializeFromFile(path).AsGodotDictionary();
        var list = back["weapons"].AsGodotArray();
        ExpectEqual(list.Count, 2, "nested Dictionary: the list comes back");
        ExpectEqual((string)list[1].AsGodotDictionary()["name"], "axe", "nested Dictionary: the inner value");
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
}
