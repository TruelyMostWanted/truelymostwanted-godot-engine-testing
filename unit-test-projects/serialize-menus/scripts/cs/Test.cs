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
    private GDScript _nodeScript;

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
        _nodeScript = GD.Load<GDScript>("res://scripts/gd/MenuNode.gd");
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        foreach (Format format in Formats())
        {
            TestFormat(format);
        }
        TestNestedDictionary();
        TestIniDictionaryWithList();
        TestBinaryLayoutTarget();
        TestSqliteTarget();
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

    private static Godot.Collections.Dictionary Weapons()
    {
        var weapons = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "id", 1 }, { "name", "bow" } },
            new Godot.Collections.Dictionary { { "id", 2 }, { "name", "axe" } },
        };
        return new Godot.Collections.Dictionary { { "weapons", weapons } };
    }

    private void TestIniDictionaryWithList()
    {
        var value = Weapons();
        string path = Dir + "/nested.ini";
        ExpectEqual(IniSerializer.SerializeToFile(path, value), Error.Ok, "INI Dictionary with a list: write");
        ExpectEqual(Read(path), IniSerializer.Serialize(value), "INI Dictionary with a list: the file equals the Serialize() result");
        Variant back = IniDeserializer.DeserializeFromFile(path, default);
        bool hasKey = back.VariantType == Variant.Type.Dictionary && back.AsGodotDictionary().ContainsKey("weapons");
        Expect(hasKey, "INI Dictionary with a list: the key comes back");
        if (hasKey)
        {
            var list = back.AsGodotDictionary()["weapons"].AsGodotArray();
            ExpectEqual(list.Count, 2, "INI Dictionary with a list: the list comes back");
            if (list.Count == 2)
            {
                ExpectEqual((string)list[1].AsGodotDictionary()["name"], "axe", "INI Dictionary with a list: the inner value");
            }
        }
    }

    private BinaryLayout MakeBinaryLayout(GDScript script)
    {
        var layout = BinaryLayout.CreateFromClass(script);
        layout.SetTextSize("label", 16);
        return layout;
    }

    // S13: Binary Layout as the Serialize As target.
    private void TestBinaryLayoutTarget()
    {
        var layout = MakeBinaryLayout(_recordScript);
        Variant items = Factory().Call("make_items");
        string path = Dir + "/records.bin";
        ExpectEqual(BinaryRecordSerializer.SerializeToFile(path, items, layout), Error.Ok, "Binary Layout: write the array of 3 records");
        byte[] bytes = FileAccess.GetFileAsBytes(path);
        ExpectEqual((long)bytes.Length, 3 * layout.GetRecordSize(), "Binary Layout: 3 records of the layout size");
        ExpectEqual(BinaryRecordSerializer.Serialize(items, layout).Length, bytes.Length, "Binary Layout: the file equals the Serialize() result");
        Variant back = Factory().Call("make_typed_array");
        ExpectEqual(BinaryRecordDeserializer.DeserializeFromFileInto(path, back, layout), Error.Ok, "Binary Layout: read the file into a typed array");
        var list = back.AsGodotArray();
        ExpectEqual(list.Count, 3, "Binary Layout: all 3 records come back");
        if (list.Count == 3)
        {
            ExpectEqual((long)((GodotObject)list[0]).Get("id") + (long)((GodotObject)list[1]).Get("id") * 10 + (long)((GodotObject)list[2]).Get("id") * 100, 321L, "Binary Layout: the ids");
            ExpectEqual((string)((GodotObject)list[2]).Get("label"), "item3", "Binary Layout: the label");
            Expect(Mathf.IsEqualApprox((double)((GodotObject)list[1]).Get("price"), 3.0), "Binary Layout: the price");
        }
        var dictLayout = new BinaryLayout();
        dictLayout.AddField("id", BinaryLayout.FieldKind.Int32);
        dictLayout.AddField("label", BinaryLayout.FieldKind.Text, 16);
        dictLayout.AddField("price", BinaryLayout.FieldKind.Float64);
        var one = new Godot.Collections.Dictionary { { "id", 7 }, { "label", "dict" }, { "price", 2.5 } };
        var dictResult = BinaryRecordSerializer.TrySerialize(one, dictLayout);
        Expect(dictResult.IsOk(), $"Binary Layout: a Dictionary is written ({dictResult.GetErrorMessage()})");
        var node = (Node)_nodeScript.New();
        var nodeResult = BinaryRecordSerializer.TrySerialize(node, MakeBinaryLayout(_nodeScript));
        Expect(nodeResult.IsOk(), $"Binary Layout: a node is written ({nodeResult.GetErrorMessage()})");
        node.Free();
        var single = (GodotObject)_recordScript.New();
        var singleResult = BinaryRecordSerializer.TrySerialize(single, layout);
        Expect(singleResult.IsOk(), $"Binary Layout: a Resource is written ({singleResult.GetErrorMessage()})");
        var noneResult = BinaryRecordSerializer.TrySerialize(items, null);
        Expect(!noneResult.IsOk(), "Binary Layout: no layout is an error, not a write");
    }

    // Q1, Q6, Q7: SQLite as the Serialize As target (Create New Table).
    private void TestSqliteTarget()
    {
        string dbPath = Dir + "/menus.db";
        var db = new SQLiteDatabase();
        ExpectEqual(db.Open(dbPath), Error.Ok, "SQLite: open a new database");
        var options = new SQLiteOptions { Key = "id" };
        Variant items = Factory().Call("make_items");
        ExpectEqual(SQLiteSerializer.SerializeToTable(db, "records", items, options), Error.Ok, "SQLite: Create New Table from Array[MenuRecord]");
        ExpectEqual(db.GetRowCount("records"), 3L, "SQLite: one row per record");
        var names = new List<string>();
        foreach (SQLiteColumn column in db.GetColumns("records"))
        {
            names.Add(column.Name);
        }
        ExpectEqual(string.Join(",", names), "id,label,price", "SQLite: the columns come from the class");
        Variant back = Factory().Call("make_typed_array");
        ExpectEqual(SQLiteDeserializer.DeserializeTableInto(db, "records", back, options), Error.Ok, "SQLite: read the table back");
        var list = back.AsGodotArray();
        ExpectEqual(list.Count, 3, "SQLite: 3 records come back");
        if (list.Count == 3)
        {
            ExpectEqual((string)((GodotObject)list[2]).Get("label"), "item3", "SQLite: the label");
        }
        var single = (GodotObject)_recordScript.New();
        single.Set("id", 5);
        ExpectEqual(SQLiteSerializer.SerializeToTable(db, "one_resource", single, options), Error.Ok, "SQLite: a Resource is a one-row table");
        ExpectEqual(db.GetRowCount("one_resource"), 1L, "SQLite: the Resource row");
        var dictionaries = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "id", 1 }, { "label", "a" }, { "price", 1.5 } },
            new Godot.Collections.Dictionary { { "id", 2 }, { "label", "b" }, { "price", 2.5 } },
        };
        ExpectEqual(SQLiteSerializer.SerializeToTable(db, "from_dictionaries", dictionaries, options), Error.Ok, "SQLite: an Array of Dictionaries");
        ExpectEqual(db.GetRowCount("from_dictionaries"), 2L, "SQLite: one row per Dictionary");
        var node = (Node)_nodeScript.New();
        ExpectEqual(SQLiteSerializer.SerializeToTable(db, "one_node", node, options), Error.Ok, "SQLite: a node is a one-row table");
        ExpectEqual(db.GetRowCount("one_node"), 1L, "SQLite: the node row");
        node.Free();
        db.Close();
        ExpectEqual(db.Open(dbPath, SQLiteDatabase.OpenMode.ReadOnly), Error.Ok, "SQLite: open read-only");
        ExpectEqual(SQLiteSerializer.TrySerializeToTable(db, "late", items, options).GetError(), Error.FileCantWrite, "SQLite: a read-only database is an error");
        db.Close();
        ExpectEqual(db.Open(dbPath), Error.Ok, "SQLite: reopen for writing");
        Expect(!new List<string>(db.GetTableNames()).Contains("late"), "SQLite: the failed write left no table");
        ExpectEqual(db.GetRowCount("records"), 3L, "SQLite: the failed write left the rows alone");
        db.Close();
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
