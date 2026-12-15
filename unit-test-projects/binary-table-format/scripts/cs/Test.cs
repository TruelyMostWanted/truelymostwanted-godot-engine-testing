using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.BinaryTableFormat;

/// <summary>Full API test of the binary table format (.gdtable): ResourceSaver and load() of .gdtable files, the header and DataTableReader. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    protected override Task RunTests()
    {
        TestRoundTrip();
        TestHeader();
        TestVersion();
        TestStreamedRows();
        TestReader();
        TestReaderErrors();
        TestReaderCsv();
        TestReaderFree();
        TestResourceLoader();
        return Task.CompletedTask;
    }

    private static DataTable MakeItems()
    {
        var table = new DataTable();
        table.TableName = "Items";
        table.AddColumn("id", Variant.Type.Int);
        table.AddColumn("name", Variant.Type.String);
        table.AddColumn("hp", Variant.Type.Int);
        table.AddRow(new Dictionary { { "id", 1 }, { "name", "Archer" }, { "hp", 40 } });
        table.AddRow(new Dictionary { { "id", 2 }, { "name", "Knight" } });
        table.AddRow(new Dictionary { { "id", 3 }, { "name", "Mage" }, { "hp", 30 } });
        return table;
    }

    /// <summary>The .gdtable bytes of a table: saved to user://, read back, deleted.</summary>
    private static byte[] SaveBytes(DataTable table)
    {
        const string path = "user://binary_bytes.gdtable";
        ResourceSaver.Save(table, path);
        byte[] bytes = FileAccess.GetFileAsBytes(path);
        DirAccess.RemoveAbsolute(path);
        return bytes;
    }

    /// <summary>A table from .gdtable bytes: written to user://, loaded without the cache, deleted.</summary>
    private static DataTable LoadBytes(byte[] bytes)
    {
        const string path = "user://binary_from_bytes.gdtable";
        FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreBuffer(bytes);
        file.Close();
        var table = ResourceLoader.Load<DataTable>(path, "", ResourceLoader.CacheMode.Ignore);
        DirAccess.RemoveAbsolute(path);
        return table;
    }

    private void TestRoundTrip()
    {
        var table = LoadBytes(SaveBytes(MakeItems()));
        ExpectEqual(table.GetRowCount(), 3L, "binary round trip: row count");
        ExpectEqual(table.GetCell(0, table.FindColumn("name")).AsString(), "Archer", "binary round trip: string cell");
        ExpectEqual(table.GetCell(0, table.FindColumn("hp")).AsInt32(), 40, "binary round trip: int cell");
        ExpectEqual(table.HasCell(1, table.FindColumn("hp")), false, "binary round trip: absent cell");
        ExpectEqual(table.TableName.ToString(), "Items", "binary round trip: table name");
        const string path = "user://binary_round_trip.gdtable";
        ResourceSaver.Save(MakeItems(), path);
        ExpectEqual(ResourceLoader.Load<DataTable>(path, "", ResourceLoader.CacheMode.Ignore).GetCell(2, 2).AsInt32(), 30, "file round trip");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestHeader()
    {
        byte[] bytes = SaveBytes(MakeItems());
        ExpectEqual(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), "GDTB", "header magic");
        ExpectEqual(System.BitConverter.ToUInt16(bytes, 4), (ushort)1, "header major version is 1");
        ExpectEqual(System.BitConverter.ToUInt16(bytes, 6), (ushort)1, "header minor version is 1 (row headers, #552)");
        ExpectEqual((int)DataTable.Format.Binary, 6, "format binary value is 6");
    }

    private void TestVersion()
    {
        byte[] newerMajor = SaveBytes(MakeItems());
        newerMajor[4] = 2;
        // Expected error: a higher major version is refused.
        Expect(LoadBytes(newerMajor) == null, "higher major version gives null");
        byte[] newerMinor = SaveBytes(MakeItems());
        newerMinor[6] = 5;
        ExpectEqual(LoadBytes(newerMinor).GetRowCount(), 3L, "higher minor version is read");
    }

    private void TestStreamedRows()
    {
        byte[] bytes = SaveBytes(MakeItems());
        System.Array.Fill(bytes, (byte)0xFF, 16, 4);
        ExpectEqual(LoadBytes(bytes).GetRowCount(), 3L, "streamed row count (0xFFFFFFFF) reads to the end");
        const string path = "user://binary_streamed.gdtable";
        FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreBuffer(bytes);
        file.Close();
        var reader = new DataTableReader();
        reader.Open(path);
        ExpectEqual(reader.GetRowCount(), -1L, "streamed file: row count is unknown");
        reader.Close();
        DirAccess.RemoveAbsolute(path);
    }

    private void TestReader()
    {
        const string path = "user://binary_reader.gdtable";
        ResourceSaver.Save(MakeItems(), path);
        var reader = new DataTableReader();
        ExpectEqual(reader.IsOpen(), false, "reader starts closed");
        ExpectEqual(reader.Open(path), Error.Ok, "open a binary file");
        ExpectEqual(reader.IsOpen(), true, "reader is open");
        Array<DataLayoutColumn> columns = reader.GetColumns();
        ExpectEqual(columns.Count, 3, "column count");
        ExpectEqual(columns[0].Name.ToString(), "id", "column 1 name");
        ExpectEqual((int)columns[1].ValueType, (int)Variant.Type.String, "column 2 type");
        ExpectEqual(reader.GetRowCount(), 3L, "row count of a rows file");
        ExpectEqual(reader.GetRowIndex(), 0L, "row index at the start");
        Dictionary first = reader.ReadRow();
        ExpectEqual(first["id"].AsInt32(), 1, "first row id");
        ExpectEqual(reader.GetRowIndex(), 1L, "row index after one row");
        Dictionary second = reader.ReadRow();
        ExpectEqual(second.ContainsKey("hp"), false, "absent cell is not in the row");
        var rest = new DataTable();
        ExpectEqual(reader.ReadRows(rest, 5), Error.FileEof, "read_rows at the end of the file");
        ExpectEqual(rest.GetRowCount(), 1L, "read_rows stops at the end");
        ExpectEqual(reader.IsEof(), true, "eof after the last row");
        ExpectEqual(reader.ReadRow().Count, 0, "read_row at the end is empty");
        ExpectEqual(reader.ReadObject(new BinaryTableItem()), Error.FileEof, "read_object at the end");
        ExpectEqual(reader.SeekRow(0), Error.Ok, "seek back to row 0");
        var item = new BinaryTableItem();
        ExpectEqual(reader.ReadObject(item), Error.Ok, "read_object sets the properties");
        ExpectEqual(item.id, 1L, "read_object: id");
        ExpectEqual(item.name, "Archer", "read_object: name");
        ExpectEqual(item.hp, 40L, "read_object: hp");
        ExpectEqual(reader.SeekRow(2), Error.Ok, "seek forward to row 2");
        ExpectEqual(reader.ReadRow()["id"].AsInt32(), 3, "row 2 after seek forward");
        // Expected error: seeking after the end fails.
        Expect(reader.SeekRow(10) != Error.Ok, "seek after the end fails");
        reader.Close();
        ExpectEqual(reader.IsOpen(), false, "reader is closed");
        ExpectEqual(reader.GetRowCount(), 0L, "row count is 0 when closed");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestReaderErrors()
    {
        const string path = "user://binary_bad.gdtable";
        FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString("not a table");
        file.Close();
        var reader = new DataTableReader();
        // Expected error: the file is not a table.
        ExpectEqual(reader.Open(path), Error.CantOpen, "bad file opens with ERR_CANT_OPEN");
        ExpectEqual(reader.IsOpen(), false, "bad file leaves the reader closed");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestReaderCsv()
    {
        // The infer_types option is gone: the reader types a CSV cell by its text without a layout.
        const string path = "user://binary_items.csv";
        FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString("id,name,hp\n1,Archer,40\n2,Knight,\n3,Mage,30\n");
        file.Close();
        var reader = new DataTableReader();
        reader.Open(path);
        ExpectEqual(reader.GetRowCount(), -1L, "csv row count is unknown");
        Dictionary row = reader.ReadRow();
        ExpectEqual(row["id"].AsInt32(), 1, "csv int cell value");
        Expect(row["id"].VariantType == Variant.Type.Int, "csv int cell is typed by the reader");
        reader.Close();
        DirAccess.RemoveAbsolute(path);
    }

    private void TestReaderFree()
    {
        const string path = "user://binary_free.gdtable";
        ResourceSaver.Save(MakeItems(), path);
        var reader = new DataTableReader();
        reader.Open(path);
        reader.ReadRow();
        reader.Dispose();
        ExpectEqual(DirAccess.RemoveAbsolute(path), Error.Ok, "file deleted after the reader is freed mid-file");
    }

    private void TestResourceLoader()
    {
        const string path = "user://binary_resource.gdtable";
        ExpectEqual(ResourceSaver.Save(MakeItems(), path), Error.Ok, "ResourceSaver writes a .gdtable file");
        ExpectEqual(ResourceLoader.GetResourceType(path), "DataTable", "the loader types a .gdtable file as DataTable");
        var loaded = GD.Load<DataTable>(path);
        Expect(loaded != null, "GD.Load of a .gdtable file gives a DataTable");
        ExpectEqual(loaded.GetRowCount(), 3L, "loaded table: row count");
        ExpectEqual(loaded.GetCell(0, loaded.FindColumn("name")).AsString(), "Archer", "loaded table: string cell");
        ExpectEqual(loaded.HasCell(1, loaded.FindColumn("hp")), false, "loaded table: absent cell");
        ExpectEqual(loaded.TableName.ToString(), "Items", "loaded table: table name");
        DirAccess.RemoveAbsolute(path);
        if (FileAccess.FileExists(path + ".uid"))
        {
            DirAccess.RemoveAbsolute(path + ".uid");
        }
    }
}
