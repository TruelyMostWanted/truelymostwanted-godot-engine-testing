using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.UserClassRows;

/// <summary>Full API test of typed rows: the deserializers of the formats into your own classes and DataTableArrayIndex. Same tests as scripts/gd/Test.gd, except hot reload: that is GDScript-only.</summary>
public partial class Test : TruelyInteractive.UserClassRowsCsharp.TestCsharp
{
    private static readonly string[] Formats = { "csv", "json", "ini", "xml", "yaml", "toml", "tres" };

    protected override Task RunTests()
    {
        TestFormats();
        TestEnumNames();
        TestSetter();
        TestSetOverride();
        TestColumns();
        TestKeys();
        TestEachInto();
        TestEachRecordInto();
        TestColumnHooks();
        TestEmpty();
        TestErrors();
        return RunCsharpTests();
    }

    private static Array<ShopItemCs> MakeItems()
    {
        var items = new Array<ShopItemCs>();
        string[] names = { "Sword", "Plate", "Elixir" };
        for (int number = 1; number <= 3; number++)
        {
            var item = new ShopItemCs();
            item.Id = number;
            item.ItemName = names[number - 1];
            item.Description = "A, \"quoted\" item";
            item.ItemLevel = number * 2;
            item.BuyPrice = 100 + number;
            item.SellPrice = 50 + number;
            item.RequiredLevel = number;
            item.ItemType = (ShopItemCs.ItemTypeKind)(number - 1);
            item.Rarity = (ShopItemCs.RarityKind)number;
            item.MaxStackSize = 99;
            item.Tradable = number % 2 == 1;
            item.Weight = 1.25 * number;
            items.Add(item);
        }
        return items;
    }

    private static void WriteText(string path, string text)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    private void TestFormats()
    {
        var items = MakeItems();
        foreach (string format in Formats)
        {
            string path = "user://user_class_rows_cs." + format;
            ExpectEqual(SaveRows((Godot.Collections.Array)items, path), Error.Ok, $"{format}: save");
            var loaded = new Array<ShopItemCs>();
            ExpectEqual(LoadRows(path, (Godot.Collections.Array)loaded), Error.Ok, $"{format}: load");
            ExpectEqual(loaded.Count, 3, $"{format}: row count");
            for (int i = 0; i < loaded.Count; i++)
            {
                ExpectEqual(loaded[i].Id, items[i].Id, $"{format}: Id of row {i}");
                ExpectEqual(loaded[i].ItemName, items[i].ItemName, $"{format}: ItemName of row {i}");
                ExpectEqual(loaded[i].Description, items[i].Description, $"{format}: Description of row {i}");
                ExpectEqual(loaded[i].ItemLevel, items[i].ItemLevel, $"{format}: ItemLevel of row {i}");
                ExpectEqual(loaded[i].BuyPrice, items[i].BuyPrice, $"{format}: BuyPrice of row {i}");
                ExpectEqual(loaded[i].SellPrice, items[i].SellPrice, $"{format}: SellPrice of row {i}");
                ExpectEqual(loaded[i].RequiredLevel, items[i].RequiredLevel, $"{format}: RequiredLevel of row {i}");
                ExpectEqual(loaded[i].ItemType, items[i].ItemType, $"{format}: ItemType of row {i}");
                ExpectEqual(loaded[i].Rarity, items[i].Rarity, $"{format}: Rarity of row {i}");
                ExpectEqual(loaded[i].MaxStackSize, items[i].MaxStackSize, $"{format}: MaxStackSize of row {i}");
                ExpectEqual(loaded[i].Tradable, items[i].Tradable, $"{format}: Tradable of row {i}");
                ExpectEqual(loaded[i].Weight, items[i].Weight, $"{format}: Weight of row {i}");
            }
            DirAccess.RemoveAbsolute(path);
        }
    }

    private void TestEnumNames()
    {
        string path = "user://user_class_rows_cs_enums.csv";
        WriteText(path, "Id,ItemType,Rarity\n1,ARMOR,rare\n2,potion,Epic\n3,2,3\n");
        var loaded = new Array<ShopItemCs>();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(path, (Godot.Collections.Array)loaded), Error.Ok, "enums: load");
        ExpectEqual(loaded[0].ItemType, ShopItemCs.ItemTypeKind.Armor, "enum by name in capitals");
        ExpectEqual(loaded[0].Rarity, ShopItemCs.RarityKind.Rare, "enum by name in lower case");
        ExpectEqual(loaded[1].ItemType, ShopItemCs.ItemTypeKind.Potion, "enum by name in lower case");
        ExpectEqual(loaded[1].Rarity, ShopItemCs.RarityKind.Epic, "enum by name in capitalized case");
        ExpectEqual(loaded[2].ItemType, ShopItemCs.ItemTypeKind.Potion, "enum by number");
        ExpectEqual(loaded[2].Rarity, ShopItemCs.RarityKind.Epic, "enum by number, second enum");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestSetter()
    {
        string path = "user://user_class_rows_cs_checked.csv";
        WriteText(path, "Level\n5\n500\n");
        var loaded = new Array<ShopItemCheckedCs>();
        DataResult result = CsvDeserializer.TryDeserializeFromFileInto(path, (Godot.Collections.Array)loaded);
        Expect(result.IsOk(), "setter: load");
        ExpectEqual(loaded[0].Level, 5, "setter keeps a value in range");
        ExpectEqual(loaded[1].Level, 99, "setter limits the value");
        ExpectEqual(result.GetWarnings().Length, 0, "setter: an adjusted value is no warning");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestSetOverride()
    {
        string path = "user://user_class_rows_cs_dynamic.csv";
        WriteText(path, "stat_hp\n7\n9\n");
        var loaded = new Array<ShopItemDynamicCs>();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(path, (Godot.Collections.Array)loaded), Error.Ok, "_Set: load");
        ExpectEqual(loaded.Count, 2, "_Set: row count");
        ExpectEqual((int)loaded[0].Stats["hp"], 7, "_Set() received the first cell");
        ExpectEqual((int)loaded[1].Stats["hp"], 9, "_Set() received the second cell");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestColumns()
    {
        string path = "user://user_class_rows_cs_columns.csv";
        WriteText(path, "Id,ItemName,Color\n7,Axe,red\n");
        var loaded = new Array<ShopItemCs>();
        DataResult result = CsvDeserializer.TryDeserializeFromFileInto(path, (Godot.Collections.Array)loaded);
        Expect(result.IsOk(), "columns: load");
        ExpectEqual(loaded[0].Id, 7, "columns: Id");
        ExpectEqual(loaded[0].Weight, 0.5, "missing column keeps the default");
        GD.Print("columns warnings: ", string.Join(" | ", result.GetWarnings()));
        ExpectEqual(result.GetWarnings().Length, 11, "one extra and ten missing columns are warnings");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestKeys()
    {
        var items = MakeItems();
        var index = DataTableArrayIndex.Create((Godot.Collections.Array)items, "Id");
        ExpectEqual(index.GetKeyColumn(), (StringName)"Id", "key column");
        ExpectEqual(((ShopItemCs)index.GetByKey(2)).ItemName, "Plate", "GetByKey with an int");
        ExpectEqual(((ShopItemCs)index.GetByKey("3")).ItemName, "Elixir", "GetByKey with text");
        Expect(index.GetByKey(9).Obj == null, "GetByKey of a missing key");
        ExpectEqual(index.HasKey(9), false, "HasKey of a missing key");
        items.Add(new ShopItemCs { Id = 9 });
        ExpectEqual(index.HasKey(9), true, "HasKey after the array grew");
        items[0].Id = 40;
        Expect(index.GetByKey(1).Obj == null, "GetByKey of the old key after the key changed");
        index.Rebuild();
        ExpectEqual(((ShopItemCs)index.GetByKey(40)).ItemName, "Sword", "GetByKey of the new key after Rebuild");
    }

    private void TestEachInto()
    {
        var items = MakeItems();
        var layout = DataLayout.CreateFromArray((Godot.Collections.Array)items);
        foreach (var format in new[] { "csv", "json" })
        {
            var path = "user://user_class_rows_cs_each." + format;
            ExpectEqual(SaveRows((Godot.Collections.Array)items, path), Error.Ok, $"{format}: each: save");
            var reader = new DataTableReader();
            ExpectEqual(reader.Open(path, layout), Error.Ok, $"{format}: each: Open");
            var flyweight = new ShopItemCs();
            var names = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            var sameObject = true;
            reader.ReadEachInto(flyweight, Callable.From((GodotObject item) =>
            {
                sameObject = sameObject && item == flyweight;
                var row = (ShopItemCs)item;
                names.Add(row.ItemName);
                levels.Add(row.ItemLevel);
                return false;
            }));
            Expect(string.Join(",", names) == "Sword,Plate,Elixir", $"{format}: each: names");
            Expect(string.Join(",", levels) == "2,4,6", $"{format}: each: levels");
            Expect(sameObject, $"{format}: each: one object for every row");
            Expect(reader.IsEof(), $"{format}: each: at the end");
            ExpectEqual(flyweight.ItemName, "Elixir", $"{format}: each: the object holds the last row");
            reader.Open(path, layout);
            var count = reader.ReadEachInto(flyweight, Callable.From((GodotObject item) => true));
            ExpectEqual(count, 1L, $"{format}: each: the callback stops");
            DirAccess.RemoveAbsolute(path);
        }
    }

    private static GodotObject OpenRecordReader(string path)
    {
        switch (path.GetExtension())
        {
            case "ini": return IniReader.Open(path);
            case "xml": return XmlReader.Open(path);
            case "yaml": return YamlReader.Open(path);
            case "toml": return TomlReader.Open(path);
        }
        return null;
    }

    private void TestEachRecordInto()
    {
        var items = MakeItems();
        foreach (var format in new[] { "ini", "xml", "yaml", "toml" })
        {
            var path = "user://user_class_rows_cs_records." + format;
            ExpectEqual(SaveRows((Godot.Collections.Array)items, path), Error.Ok, $"{format}: records: save");
            var reader = OpenRecordReader(path);
            Expect((bool)reader.Call("is_open"), $"{format}: records: open");
            var flyweight = new ShopItemCs();
            var names = new System.Collections.Generic.List<string>();
            var levels = new System.Collections.Generic.List<int>();
            var count = 0;
            while (!(bool)reader.Call("is_eof"))
            {
                var record = reader.Call("read_record");
                if (record.VariantType == Variant.Type.Nil)
                {
                    break;
                }
                ExpectEqual(DataMapper.FromValuesInto(record, flyweight), Error.Ok, $"{format}: records: row {count} into the class");
                names.Add(flyweight.ItemName);
                levels.Add(flyweight.ItemLevel);
                count++;
            }
            ExpectEqual(count, 3, $"{format}: records: three records");
            Expect(string.Join(",", names) == "Sword,Plate,Elixir", $"{format}: records: names");
            Expect(string.Join(",", levels) == "2,4,6", $"{format}: records: levels");
            Expect((bool)reader.Call("is_eof"), $"{format}: records: at the end");
            ExpectEqual(flyweight.ItemName, "Elixir", $"{format}: records: the object holds the last row");
            reader = OpenRecordReader(path);
            Expect(reader.Call("read_record").VariantType != Variant.Type.Nil, $"{format}: records: first record");
            reader.Call("close");
            Expect(!(bool)reader.Call("is_open"), $"{format}: records: closed");
            DirAccess.RemoveAbsolute(path);
        }
    }

    private void TestColumnHooks()
    {
        var items = MakeItems();
        var path = "user://user_class_rows_cs_columns.csv";
        ExpectEqual(SaveRows((Godot.Collections.Array)items, path), Error.Ok, "hooks: save");
        var reader = new DataTableReader();
        ExpectEqual(reader.Open(path, DataLayout.CreateFromArray((Godot.Collections.Array)items)), Error.Ok, "hooks: Open");
        var names = new System.Collections.Generic.List<string>();
        foreach (var column in reader.GetColumns())
        {
            names.Add(column.Name);
        }
        var page = reader.ReadColumns(2);
        ExpectEqual(page.Count, names.Count, "hooks: one array per column");
        var idColumn = names.IndexOf("id");
        var nameColumn = names.IndexOf("item_name");
        var ids = page[idColumn].AsInt64Array();
        Expect(ids.Length == 2 && ids[0] == 1 && ids[1] == 2, "hooks: int column is a long[]");
        var texts = page[nameColumn].AsStringArray();
        Expect(texts.Length == 2 && texts[0] == "Sword" && texts[1] == "Plate", "hooks: String column is a string[]");
        ExpectEqual(reader.GetAbsentCells(idColumn).Length, 0, "hooks: no absent cells");
        var rest = reader.ReadColumns(2);
        ExpectEqual(rest[idColumn].AsInt64Array().Length, 1, "hooks: the next page");
        Expect(reader.IsEof(), "hooks: at the end");
        var table = new DataTable();
        table.AddColumn("number", Variant.Type.Int);
        table.AddColumn("label", Variant.Type.String);
        ExpectEqual(table.SetColumnValues(0, new long[] { 10, 20, 30 }), Error.Ok, "hooks: SetColumnValues creates the rows");
        ExpectEqual(table.SetColumnValues(1, new[] { "a", "", "c" }, new long[] { 2 }), Error.Ok, "hooks: SetColumnValues with an absent cell");
        ExpectEqual(table.GetRowCount(), 3, "hooks: row count");
        ExpectEqual((long)table.GetCell(2, 0), 30L, "hooks: cell");
        ExpectEqual(table.HasCell(1, 1), false, "hooks: the cell is absent");
        var absent = table.GetAbsentCells(1);
        Expect(absent.Length == 1 && absent[0] == 2, "hooks: GetAbsentCells");
        ExpectEqual(table.GetAbsentCells(0).Length, 0, "hooks: a column without absent cells");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestEmpty()
    {
        var path = "user://user_class_rows_cs_empty.csv";
        var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString("");
        file.Close();
        var loaded = MakeItems();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(path, (Godot.Collections.Array)loaded), Error.Ok, "an empty file: load");
        ExpectEqual(loaded.Count, 0, "an empty file gives no rows");
        file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString("id,item_name\n");
        file.Close();
        loaded = MakeItems();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(path, (Godot.Collections.Array)loaded), Error.Ok, "a file with only a header: load");
        ExpectEqual(loaded.Count, 0, "a file with only a header gives no rows");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestErrors()
    {
        var loaded = MakeItems();
        // Expected error: the file does not exist, the target stays as it is.
        Expect(CsvDeserializer.DeserializeFromFileInto("user://user_class_rows_cs_missing.csv", (Godot.Collections.Array)loaded) != Error.Ok, "missing file is an error");
        ExpectEqual(loaded.Count, 3, "target stays after an error");
    }
}
