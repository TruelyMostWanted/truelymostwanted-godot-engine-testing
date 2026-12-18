using System;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.DataTree;

/// <summary>Case P1 of the Tree dock (#876): nested JSON, INI, XML, YAML and TOML files read by the format reader equal the API result. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Dir = "user://data_tree_checks";

    private const string JsonText = "[{\"id\": 1, \"name\": \"bow\", \"stats\": {\"damage\": 5, \"range\": 10}}, {\"id\": 2, \"name\": \"axe\", \"stats\": {\"damage\": 8, \"range\": 1}}]";
    private const string YamlText = "- id: 1\n  name: bow\n  stats:\n    damage: 5\n    range: 10\n- id: 2\n  name: axe\n  stats:\n    damage: 8\n    range: 1\n";
    private const string TomlText = "[[records]]\nid = 1\nname = \"bow\"\n[records.stats]\ndamage = 5\nrange = 10\n\n[[records]]\nid = 2\nname = \"axe\"\n[records.stats]\ndamage = 8\nrange = 1\n";
    private const string IniText = "[0]\nid=1\nname=bow\n\n[0/stats]\ndamage=5\nrange=10\n\n[1]\nid=2\nname=axe\n\n[1/stats]\ndamage=8\nrange=1\n";
    private const string XmlText = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<records>\n\t<record id=\"1\" name=\"bow\">\n\t\t<stats damage=\"5\" range=\"10\"/>\n\t</record>\n\t<record id=\"2\" name=\"axe\">\n\t\t<stats damage=\"8\" range=\"1\"/>\n\t</record>\n</records>\n";

    protected override Task RunTests()
    {
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        TestFile("json", JsonText, p => { var r = JsonReader.Open(p); var a = r.ReadRecords(100); r.Close(); return a; }, p => JsonDeserializer.DeserializeFromFile(p));
        TestFile("yaml", YamlText, p => { var r = YamlReader.Open(p); var a = r.ReadRecords(100); r.Close(); return a; }, p => YamlDeserializer.DeserializeFromFile(p));
        TestFile("toml", TomlText, p => { var r = TomlReader.Open(p); var a = r.ReadRecords(100); r.Close(); return a; }, p => TomlDeserializer.DeserializeFromFile(p, default));
        TestFile("xml", XmlText, p => { var r = XmlReader.Open(p); var a = r.ReadRecords(100); r.Close(); return a; }, p => XmlDeserializer.DeserializeFromFile(p, default));
        TestFile("ini", IniText, p => { var r = IniReader.Open(p); var a = r.ReadRecords(100); r.Close(); return a; }, p => IniDeserializer.DeserializeFromFile(p, default));
        TestYamlAsTextFile();
        Cleanup();
        return Task.CompletedTask;
    }

    private static void Write(string path, string text)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    private void TestFile(string ext, string text, Func<string, Godot.Collections.Array> readAll, Func<string, Variant> deserialize)
    {
        string path = $"{Dir}/nested.{ext}";
        Write(path, text);
        var records = readAll(path);
        ExpectEqual(records.Count, 2, $"{ext}: the reader gives 2 records");
        if (records.Count != 2)
        {
            return;
        }
        var first = records[0].AsGodotDictionary();
        var second = records[1].AsGodotDictionary();
        Expect(first["stats"].VariantType == Variant.Type.Dictionary, $"{ext}: the nested table is a Dictionary");
        if (first["stats"].VariantType == Variant.Type.Dictionary)
        {
            ExpectEqual(first["stats"].AsGodotDictionary()["damage"].ToString(), "5", $"{ext}: the nested value damage");
            ExpectEqual(second["stats"].AsGodotDictionary()["range"].ToString(), "1", $"{ext}: the nested value range of record 2");
        }
        ExpectEqual(second["name"].ToString(), "axe", $"{ext}: the second name");
        Variant api = deserialize(path);
        Godot.Collections.Array apiRecords = api.VariantType == Variant.Type.Array
            ? api.AsGodotArray()
            : api.AsGodotDictionary().TryGetValue("records", out Variant list) ? list.AsGodotArray() : new Godot.Collections.Array();
        ExpectEqual(Json.Stringify(records), Json.Stringify(apiRecords), $"{ext}: the reader records equal the deserializer result");
    }

    private void TestYamlAsTextFile()
    {
        string path = Dir + "/nested.yaml";
        var file = new TextFile();
        ExpectEqual(file.Load(path), Error.Ok, "yaml: TextFile.Load reads the file");
        ExpectEqual(file.GetText(), YamlText, "yaml: the TextFile holds the file text");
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
