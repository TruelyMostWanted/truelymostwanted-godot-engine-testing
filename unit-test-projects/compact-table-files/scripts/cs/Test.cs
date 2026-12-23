using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.CompactTableFiles;

/// <summary>Checks of Compact Table Files: BinaryLayout.Order, BinaryRecordReader, BinaryRecordWriter, and the Parquet classes.
/// Every message starts with its requirement of #1035. Same checks as scripts/gd/Test.gd. The numbers come from Measure.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Parquet = "user://compact_table_files.parquet";
    private const string Binary = "user://compact_table_files.bin";
    private const int MaxFrames = 2000;

    // Parquet files of another writer. "level" holds 3 and 7. The engine cannot read "tags": its compression, encoding, type or nesting.
    private const string Lz4File = "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502193c4806736368656d611504001504250218056c6576656c0015042502180474616773001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c150419150019180474616773150a1604164e164e26080000164e160400006900000050415231";
    private const string DeltaFile = "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502193c4806736368656d611504001504250218056c6576656c0015042502180474616773001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c150419150a1918047461677315001604164e164e26080000164e160400006900000050415231";
    private const string FloatFile = "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502193c4806736368656d611504001504250218056c6576656c0015082502180474616773001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c15081915001918047461677315001604164e164e26080000164e160400006900000050415231";
    private const string NestedFile = "504152311500152c152c2c15041500150615060000020000000401030000000000000007000000000000001502194c4806736368656d611504001504250218056c6576656c003502180474616773150200150c25041807656c656d656e74001604191c192c26001c15041915001918056c6576656c15001604164e164e2608000026001c150c1915001928047461677307656c656d656e7415001604164e164e26080000164e160400007f00000050415231";

    private static readonly BinaryLayout.StorageOrder[] Orders = [BinaryLayout.StorageOrder.Records, BinaryLayout.StorageOrder.Fields];

    protected override async Task RunTests()
    {
        TestBinaryOrders();
        TestOverwrite();
        TestRefusedValues();
        TestParquetRoundTrip();
        TestParquetTable();
        TestMissingValues();
        TestNestedValue();
        TestBrokenFiles();
        TestUnreadableColumns();
        await TestBackground();
        DirAccess.RemoveAbsolute(path: Parquet);
        DirAccess.RemoveAbsolute(path: Binary);
    }

    private static DroppedItem MakeDrop(long id, string itemName, long level, long price) => new()
    {
        Id = id,
        ItemName = itemName,
        Level = level,
        Price = price,
        Active = level > 1,
        Category = "Größe",
        Weight = price * 0.25,
        Description = "Found in a cave",
    };

    private static Godot.Collections.Array<DroppedItem> MakeDrops() =>
        [MakeDrop(id: 1, itemName: "Sword", level: 3, price: 10), MakeDrop(id: 2, itemName: "Bow", level: 7, price: 15), MakeDrop(id: 3, itemName: "Axe", level: 1, price: 12)];

    private static string ToText(Godot.Collections.Array<DroppedItem> drops) =>
        string.Join("\n", drops.Select(item => $"{item.Id} {item.ItemName} {item.Price} {item.Count} {item.Active} {item.Category} {item.Weight:F2} {item.Description} {item.Level}"));

    // Two records per block, so that three records need two blocks.
    private static BinaryLayout MakeLayout(BinaryLayout.StorageOrder order)
    {
        var layout = BinaryLayout.CreateFromClass(type: "DroppedItem");
        layout.Order = order;
        layout.RecordsPerBlock = 2;
        return layout;
    }

    private static void WriteBytes(string path, byte[] bytes)
    {
        using var file = FileAccess.Open(path: path, flags: FileAccess.ModeFlags.Write);
        file.StoreBuffer(buffer: bytes);
    }

    private void TestBinaryOrders()
    {
        var sizes = new List<int>();
        foreach (BinaryLayout.StorageOrder order in Orders)
        {
            var layout = MakeLayout(order: order);
            string label = $"order {(int)order}";
            ExpectEqual(BinaryRecordSerializer.SerializeToFile(path: Binary, value: Variant.From(from: MakeDrops()), layout: layout), Error.Ok, $"REQ-1, {label}: written");
            sizes.Add(FileAccess.GetFileAsBytes(path: Binary).Length);
            var back = new Godot.Collections.Array<DroppedItem>();
            ExpectEqual(BinaryRecordDeserializer.DeserializeFromFileInto(path: Binary, target: Variant.From(from: back), layout: layout), Error.Ok, $"REQ-1, {label}: read");
            ExpectEqual(ToText(drops: back), ToText(drops: MakeDrops()), $"REQ-1, {label}: the same records");

            var reader = BinaryRecordReader.Open(path: Binary, layout: layout);
            Expect(reader.ReadFieldValues(field: "level").AsInt64Array().SequenceEqual([3, 7, 1]), $"REQ-3, {label}: one field");
            Expect(reader.ReadFieldValues(field: "level", first: 1, count: 2).AsInt64Array().SequenceEqual([7, 1]), $"REQ-3, {label}: a part over two blocks");
            Expect(reader.ReadFieldValues(field: "item_name", first: 1, count: 1).AsStringArray().SequenceEqual(["Bow"]), $"REQ-3, {label}: a part of a text field");
            ExpectEqual(reader.SeekRecord(index: 2), Error.Ok, $"REQ-5, {label}: jump forward");
            ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["item_name"], "Axe", $"REQ-5, {label}: the last record");
            ExpectEqual(reader.SeekRecord(index: 0), Error.Ok, $"REQ-5, {label}: jump back");
            ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["item_name"], "Sword", $"REQ-5, {label}: the first record");
            reader.Close();
        }
        ExpectEqual(sizes[1], sizes[0], "REQ-1: both files have the same size");
    }

    private void TestOverwrite()
    {
        foreach (BinaryLayout.StorageOrder order in Orders)
        {
            var layout = MakeLayout(order: order);
            string label = $"order {(int)order}";
            BinaryRecordSerializer.SerializeToFile(path: Binary, value: Variant.From(from: MakeDrops()), layout: layout);
            byte[] before = FileAccess.GetFileAsBytes(path: Binary);
            var writer = BinaryRecordWriter.OpenExisting(path: Binary, layout: layout);
            ExpectEqual(writer.OverwriteValue(index: 1, field: "price", value: 20), Error.Ok, $"REQ-27, {label}: one value");
            Expect(!FileAccess.FileExists(path: Binary + ".tmp"), $"REQ-27, {label}: no second file");
            ExpectEqual(writer.Close(), Error.Ok, $"REQ-27, {label}: closed");
            byte[] after = FileAccess.GetFileAsBytes(path: Binary);
            ExpectEqual(after.Length, before.Length, $"REQ-27, {label}: the same size");
            ExpectEqual(before.Zip(after).Count(pair => pair.First != pair.Second), 1, $"REQ-27, {label}: only the low byte of 15 and 20 differs");
            var reader = BinaryRecordReader.Open(path: Binary, layout: layout);
            Expect(reader.ReadFieldValues(field: "price").AsInt64Array().SequenceEqual([10, 20, 12]), $"REQ-27, {label}: the new price");
            reader.Close();
        }
    }

    private void TestRefusedValues()
    {
        foreach (BinaryLayout.StorageOrder order in Orders)
        {
            var layout = MakeLayout(order: order);
            string label = $"order {(int)order}";
            BinaryRecordSerializer.SerializeToFile(path: Binary, value: Variant.From(from: MakeDrops()), layout: layout);
            byte[] before = FileAccess.GetFileAsBytes(path: Binary);
            var writer = BinaryRecordWriter.OpenExisting(path: Binary, layout: layout);
            // OverwriteValue() prints each error.
            Engine.PrintErrorMessages = false;
            Error wrongType = writer.OverwriteValue(index: 1, field: "price", value: "a lot");
            Error tooLong = writer.OverwriteValue(index: 1, field: "item_name", value: new string('x', 33));
            string tooLongMessage = writer.GetResult().GetErrorMessage();
            Error outside = writer.OverwriteValue(index: 3, field: "price", value: 20);
            Engine.PrintErrorMessages = true;
            writer.Close();
            ExpectEqual(wrongType, Error.InvalidData, $"REQ-28, {label}: a text for a number");
            ExpectEqual(tooLong, Error.InvalidData, $"REQ-28, {label}: a text of 33 bytes for 32");
            Expect(tooLongMessage.Contains("\"item_name\" in record 1: the text has 33 bytes, the field has 32"), $"REQ-28, {label}: the message names the text");
            ExpectEqual(outside, Error.ParameterRangeError, $"REQ-28, {label}: a record after the last one");
            Expect(FileAccess.GetFileAsBytes(path: Binary).SequenceEqual(before), $"REQ-28, {label}: no byte changed");

            byte[] cut = before[..^3];
            WriteBytes(path: Binary, bytes: cut);
            writer = BinaryRecordWriter.OpenExisting(path: Binary, layout: layout);
            Expect(!writer.IsOpen(), $"REQ-28, {label}: a file of the wrong size does not open");
            ExpectEqual(writer.GetResult().GetError(), Error.FileCorrupt, $"REQ-28, {label}: the wrong size is the reason");
            Expect(FileAccess.GetFileAsBytes(path: Binary).SequenceEqual(cut), $"REQ-28, {label}: the cut file stays");
        }
    }

    private void TestParquetRoundTrip()
    {
        ExpectEqual(ParquetSerializer.SerializeToFile(path: Parquet, value: Variant.From(from: MakeDrops())), Error.Ok, "REQ-6: a list of objects is written");
        var back = new Godot.Collections.Array<DroppedItem>();
        ExpectEqual(ParquetDeserializer.DeserializeFromFileInto(path: Parquet, target: Variant.From(from: back)), Error.Ok, "REQ-6: a list of objects is read");
        ExpectEqual(ToText(drops: back), ToText(drops: MakeDrops()), "REQ-6: the same objects");

        var records = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "item_name", "Sword" }, { "level", 3 }, { "weight", 2.5 }, { "rare", true } },
            new Godot.Collections.Dictionary { { "item_name", "Größe" }, { "level", -7 }, { "weight", 0.1 }, { "rare", false } },
        };
        var readRecords = ParquetDeserializer.Deserialize(bytes: ParquetSerializer.Serialize(value: records)).AsGodotArray();
        Expect(readRecords.RecursiveEqual(other: records), "REQ-6: the same records");
        ExpectEqual(readRecords[1].AsGodotDictionary()["level"].VariantType, Variant.Type.Int, "REQ-6: a whole number stays an int");
        ExpectEqual(readRecords[0].AsGodotDictionary()["weight"].VariantType, Variant.Type.Float, "REQ-6: a float stays a float");
        ExpectEqual(readRecords[0].AsGodotDictionary()["rare"].VariantType, Variant.Type.Bool, "REQ-6: a bool stays a bool");

        // Two groups for three records.
        var options = new ParquetOptions { RecordsPerGroup = 2 };
        ParquetSerializer.SerializeToFile(path: Parquet, value: Variant.From(from: MakeDrops()), options: options);
        var reader = ParquetReader.Open(path: Parquet);
        ExpectEqual(reader.SeekRecord(index: 2), Error.Ok, "REQ-5: jump into the second group");
        ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["item_name"], "Axe", "REQ-5: the last record");
        ExpectEqual(reader.SeekRecord(index: 1), Error.Ok, "REQ-5: jump back");
        ExpectEqual((string)reader.ReadRecord().AsGodotDictionary()["item_name"], "Bow", "REQ-5: a record of the first group");
        reader.Close();
    }

    private void TestParquetTable()
    {
        var table = new DataTable();
        table.AddColumn(name: "item_name", type: Variant.Type.String);
        table.AddColumn(name: "level", type: Variant.Type.Int);
        table.AddColumn(name: "weight", type: Variant.Type.Float);
        table.AddRow(values: new Godot.Collections.Dictionary { { "item_name", "Sword" }, { "level", 3 }, { "weight", 2.5 } });
        table.AddRow(values: new Godot.Collections.Dictionary { { "item_name", "Bow" }, { "weight", 1.0 } });
        var back = new DataTable();
        ExpectEqual(ParquetDeserializer.DeserializeInto(bytes: ParquetSerializer.Serialize(value: table), target: back), Error.Ok, "REQ-6: a table is read");
        ExpectEqual(back.GetColumnTypes().ToString(), table.GetColumnTypes().ToString(), "REQ-6: the columns and types of the table");
        ExpectEqual(back.GetRowCount(), 2, "REQ-6: the rows of the table");
        ExpectEqual((long)back.GetCell(row: 0, column: 1), 3L, "REQ-6: a number of the table");
        ExpectEqual((string)back.GetCell(row: 1, column: 0), "Bow", "REQ-6: a text of the table");
        Expect(!back.HasCell(row: 1, column: 1), "REQ-12: an absent cell stays absent");
    }

    private void TestMissingValues()
    {
        var records = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "item_name", "Sword" }, { "level", 3 } },
            new Godot.Collections.Dictionary { { "item_name", "Bow" } },
            new Godot.Collections.Dictionary { { "item_name", "Axe" }, { "level", 7 } },
        };
        ExpectEqual(ParquetSerializer.SerializeToFile(path: Parquet, value: records), Error.Ok, "REQ-12: records with a missing value are written");
        Expect(ParquetDeserializer.DeserializeFromFile(path: Parquet).AsGodotArray().RecursiveEqual(other: records), "REQ-12: the name is not in the record");
        var back = new Godot.Collections.Array<DroppedItem>();
        ParquetDeserializer.DeserializeFromFileInto(path: Parquet, target: Variant.From(from: back));
        ExpectEqual(back[1].Level, 1L, "REQ-12: the object keeps the default of its class");
        ExpectEqual(back[2].Level, 7L, "REQ-12: the value after it");
        var reader = ParquetReader.Open(path: Parquet);
        Expect(reader.ReadColumnValues(column: "level").AsInt64Array().SequenceEqual([3, 0, 7]), "REQ-12: one column has 0 there");
        Expect(reader.GetMissingRecords(column: "level").SequenceEqual([1]), "REQ-12: the number of the missing record");
        reader.Close();
    }

    private void TestNestedValue()
    {
        byte[] before = FileAccess.GetFileAsBytes(path: Parquet);
        var effects = new Godot.Collections.Array { new Godot.Collections.Dictionary { { "damage", 5 } } };
        var records = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "item_name", "Sword" } },
            new Godot.Collections.Dictionary { { "item_name", "Bow" }, { "effects", effects } },
        };
        var result = ParquetSerializer.TrySerializeToFile(path: Parquet, value: records);
        ExpectEqual(result.GetError(), Error.InvalidData, "REQ-17: a list of objects does not fit");
        ExpectEqual(result.GetErrorVariable(), "effects", "REQ-17: the result names the variable");
        Expect(result.GetErrorMessage().Contains("\"effects\" in record 2 is a list of objects"), "REQ-17: the message names variable and record");
        Expect(result.GetErrorMessage().Contains("leave it out, or use JSON or SQLite"), "REQ-17: the message names the way out");
        Expect(FileAccess.GetFileAsBytes(path: Parquet).SequenceEqual(before), "REQ-17: the old file stays");
    }

    private void TestBrokenFiles()
    {
        byte[] good = ParquetSerializer.Serialize(value: Variant.From(from: MakeDrops()));
        byte[] wrongPage = (byte[])good.Clone();
        Array.Fill(wrongPage, (byte)0xff, 4, 8);
        (string Label, byte[] Bytes, Error Error, string Reason)[] cases =
        [
            ("a cut file", good[..^20], Error.FileCorrupt, "the end of the file is missing"),
            ("wrong bytes in a page", wrongPage, Error.FileCorrupt, "the page at 4 has a broken header"),
            ("a text file", "item_name,level".ToUtf8Buffer(), Error.FileUnrecognized, "it is no Parquet file"),
        ];
        var target = MakeDrops();
        foreach (var (label, bytes, error, reason) in cases)
        {
            WriteBytes(path: Parquet, bytes: bytes);
            var result = ParquetDeserializer.TryDeserializeFromFileInto(path: Parquet, target: Variant.From(from: target));
            ExpectEqual(result.GetError(), error, $"REQ-15, {label}: the error");
            Expect(result.GetErrorMessage().Contains(Parquet), $"REQ-15, {label}: the message names the file");
            Expect(result.GetErrorMessage().Contains(reason), $"REQ-15, {label}: the message has the reason");
        }
        DirAccess.RemoveAbsolute(path: Parquet);
        ExpectEqual(ParquetReader.Open(path: Parquet).GetResult().GetError(), Error.FileNotFound, "REQ-15: a file that is not there");
        ExpectEqual(ToText(drops: target), ToText(drops: MakeDrops()), "REQ-15: the list stays as it was");
    }

    private void TestUnreadableColumns()
    {
        var onlyLevel = new ParquetOptions { Columns = ["level"] };
        var levels = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { { "level", 3 } },
            new Godot.Collections.Dictionary { { "level", 7 } },
        };
        (string Reason, string File)[] cases =
        [
            ("uses the compression LZ4", Lz4File),
            ("uses the encoding DELTA_BINARY_PACKED", DeltaFile),
            ("holds values of the type FLOAT", FloatFile),
            ("holds nested values", NestedFile),
        ];
        foreach (var (reason, file) in cases)
        {
            WriteBytes(path: Parquet, bytes: Convert.FromHexString(file));
            var reader = ParquetReader.Open(path: Parquet);
            Expect(reader.IsOpen(), $"REQ-16, {reason}: the file opens");
            ExpectEqual(reader.ReadRecord().VariantType, Variant.Type.Nil, $"REQ-16, {reason}: no record");
            ExpectEqual(reader.GetResult().GetError(), Error.Unavailable, $"REQ-16, {reason}: the error");
            Expect(reader.GetResult().GetErrorMessage().Contains($"column \"tags\" {reason}"), $"REQ-16, {reason}: the message names the column");
            reader.Close();
            reader = ParquetReader.Open(path: Parquet, options: onlyLevel);
            Expect(reader.ReadRecords(count: 10).RecursiveEqual(other: levels), $"REQ-16, {reason}: the other column can be read");
            reader.Close();
        }
    }

    private async Task Wait(LoadRequest request)
    {
        for (int frame = 0; request.IsRunning() && frame < MaxFrames; frame++)
        {
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task TestBackground()
    {
        var drops = new Godot.Collections.Array<DroppedItem>();
        for (int index = 0; index < 5000; index++)
        {
            drops.Add(item: MakeDrop(id: index, itemName: "Sword", level: index % 60, price: index));
        }
        var options = new ParquetOptions { RecordsPerGroup = 500 };
        int changes = 0;
        var request = ParquetSerializer.RequestSerializeToFile(path: Parquet, value: Variant.From(from: drops), options: options);
        request.Changed += () => changes++;
        Expect(request.IsRunning(), "REQ-14: saving runs in the background");
        await Wait(request: request);
        ExpectEqual(request.GetState(), LoadRequest.State.Finished, "REQ-14: saving finishes");
        Expect(changes > 0, "REQ-14: saving reports progress");
        ExpectEqual((double)request.GetRatio(), 1.0, "REQ-14: the progress ends at 1");

        var back = new Godot.Collections.Array<DroppedItem>();
        request = ParquetDeserializer.RequestDeserializeFromFileInto(path: Parquet, target: Variant.From(from: back));
        await Wait(request: request);
        ExpectEqual(request.GetState(), LoadRequest.State.Finished, "REQ-14: loading finishes");
        ExpectEqual(ToText(drops: back), ToText(drops: drops), "REQ-14: the same objects");

        byte[] before = FileAccess.GetFileAsBytes(path: Parquet);
        request = ParquetSerializer.RequestSerializeToFile(path: Parquet, value: Variant.From(from: MakeDrops()));
        request.Cancel();
        await Wait(request: request);
        ExpectEqual(request.GetState(), LoadRequest.State.Canceled, "REQ-14: a canceled save");
        Expect(FileAccess.GetFileAsBytes(path: Parquet).SequenceEqual(before), "REQ-14: the old file stays");

        request = ParquetDeserializer.RequestDeserializeFromFileInto(path: "user://not_there.parquet", target: Variant.From(from: back));
        await Wait(request: request);
        ExpectEqual(request.GetState(), LoadRequest.State.Failed, "REQ-15: a missing file fails in the background");
        ExpectEqual(request.GetResult().GetError(), Error.FileNotFound, "REQ-15: the reason");
        ExpectEqual(back.Count, 5000, "REQ-15: the list stays as it was");
    }
}
