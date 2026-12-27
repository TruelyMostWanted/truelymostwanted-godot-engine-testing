using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.DataTables;

/// <summary>Full API test of Data Tables (DataTable): every method, property, signal and enum. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private readonly List<string> _signals = [];

    protected override async Task RunTests()
    {
        TestColumns();
        TestRowsAndCells();
        TestAbsentCells();
        TestColumnArrays();
        TestSignals();
        TestColumnType();
        TestLayout();
        TestFindAndSort();
        TestValidate();
        TestRecords();
        TestResourceFile();
        TestSaveAndLoad();
        TestNamesAndColumns();
        TestBulkRows();
        TestFindRow();
        TestRowHeaderAndMatrix();
        TestCreateFromClass();
        TestArrays();
        TestPropertySelection();
        TestNestedMixed();
        TestPlainClasses();
        TestPlainClassEdgeCases();
        TestTableGrid();
        TestTableContainer();
        TestOperations();
        TestOddFiles();
        TestReader();
        TestReaderErrors();
        TestReaderCsv();
        TestReaderFree();
        await TestLoadTable();
    }

    private void TestArrays()
    {
        var units = new Array<UnitRecord>();
        string[] names = ["Archer", "Knight", "Mage"];
        for (int index = 0; index < 3; index++)
        {
            units.Add(new UnitRecord { Id = index + 1, Name = names[index], Hp = 40 + index });
        }
        DataTable table = DataTable.CreateFromArray((Godot.Collections.Array)units);
        ExpectEqual(table.GetRowCount(), 3, "one row per element");
        ExpectEqual(table.GetColumnCount(), 3, "one column per exported property");
        ExpectEqual(table.GetCell(1, table.FindColumn("name")).AsString(), "Knight", "a cell is the property of the element");
        var back = new Array<UnitRecord>();
        ExpectEqual(table.FillArray((Godot.Collections.Array)back), Error.Ok, "FillArray fills a typed array");
        ExpectEqual(back.Count, 3, "one element per row");
        ExpectEqual(back[2].Hp, 42L, "the element has the cells as properties");

        var empty = new Array<UnitRecord>();
        DataTable emptyTable = DataTable.CreateFromArray((Godot.Collections.Array)empty);
        ExpectEqual(emptyTable.GetRowCount(), 0, "an empty typed array has no rows");
        Expect(emptyTable.FindColumn("hp") != -1, "an empty typed array still has the columns of its class");

        var partial = new DataTable();
        partial.AddColumn("Id", Variant.Type.Int);
        partial.AddColumn("Hp", Variant.Type.String);
        partial.AddRow(new Dictionary { { "Id", 7 } });
        partial.AddRow(new Dictionary { { "Id", 8 }, { "Hp", "55" } });
        var partialUnits = new Array<UnitRecord>();
        partial.FillArray((Godot.Collections.Array)partialUnits);
        ExpectEqual(partialUnits[0].Hp, 0L, "an absent cell keeps the default");
        ExpectEqual(partialUnits[1].Hp, 55L, "a text cell is converted to the property type");

        const string csvPath = "user://data_tables_units_cs.csv";
        ExpectEqual(CsvSerializer.SerializeToFile(csvPath, (Godot.Collections.Array)units), Error.Ok, "CsvSerializer writes the units");
        var csvLoaded = new Array<UnitRecord>();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(csvPath, (Godot.Collections.Array)csvLoaded), Error.Ok, "CsvDeserializer reads the units");
        ExpectEqual(csvLoaded.Count, 3, "all rows of the CSV file");
        ExpectEqual(csvLoaded[1].Name, "Knight", "the text of the CSV file");
        ExpectEqual(csvLoaded[2].Hp, 42L, "the numbers of the CSV file");
        DirAccess.RemoveAbsolute(csvPath);
        const string jsonPath = "user://data_tables_units_cs.json";
        ExpectEqual(JsonSerializer.SerializeToFile(jsonPath, (Godot.Collections.Array)units), Error.Ok, "JsonSerializer writes the units");
        var jsonLoaded = new Array<UnitRecord>();
        ExpectEqual(JsonDeserializer.DeserializeFromFileInto(jsonPath, (Godot.Collections.Array)jsonLoaded), Error.Ok, "JsonDeserializer reads the units");
        ExpectEqual(jsonLoaded.Count, 3, "all rows of the JSON file");
        ExpectEqual(jsonLoaded[2].Hp, 42L, "the numbers of the JSON file");
        DirAccess.RemoveAbsolute(jsonPath);
    }

    private static Array<ItemEntry> MakeEntries()
    {
        var entries = new Array<ItemEntry>();
        entries.Add(new ItemEntry { Name = "Sword", Tint = Colors.Red, Count = 2, Data = new PriceData { Price = 15, Currency = "gold" } });
        entries.Add(new ItemEntry { Name = "Shield", Tint = Colors.Blue, Count = 1, Data = new PriceData { Price = 30, Currency = "silver" } });
        return entries;
    }

    private static string ColumnNames(DataTable table)
    {
        var names = new List<string>();
        for (int column = 0; column < table.GetColumnCount(); column++)
        {
            names.Add(table.GetColumnName(column).ToString());
        }
        return string.Join(",", names);
    }

    private void TestPropertySelection()
    {
        var entries = (Godot.Collections.Array)MakeEntries();
        var byName = new DataMapperOptions { Selection = new PropertySelection { Properties = ["Name"] } };
        DataTable named = DataTable.CreateFromArray(entries, null, byName);
        ExpectEqual(ColumnNames(named), "name", "selection.Properties keeps one column");
        ExpectEqual(named.GetCell(1, 0).AsString(), "Shield", "selection.Properties keeps the cells");
        var two = new DataMapperOptions { Selection = new PropertySelection { Properties = ["Name", "Count"] } };
        string[] twoNames = ColumnNames(DataTable.CreateFromArray(entries, null, two)).Split(',');
        Expect(twoNames.Length == 2 && twoNames.Contains("name") && twoNames.Contains("count"), "selection.Properties keeps the listed columns");
    }

    // Resources in files and sub-resources in one column: each row comes back in its own form (engine #497).
    private void TestNestedMixed()
    {
        const string dataPath = "user://data_tables_price_mixed_cs.tres";
        var inFile = new PriceData { Price = 99, Currency = "file" };
        ExpectEqual(ResourceSaver.Save(inFile, dataPath), Error.Ok, "mixed: the resource in a file is saved");
        inFile.TakeOverPath(dataPath);
        foreach (bool fileFirst in new[] { true, false })
        {
            var entries = new Array<ItemEntry>();
            for (int index = 0; index < 2; index++)
            {
                bool isFile = (index == 0) == fileFirst;
                PriceData data = isFile ? inFile : new PriceData { Price = 10 * (index + 1), Currency = "C" + index };
                entries.Add(new ItemEntry { Name = "Item " + index, Data = data });
            }
            string first = fileFirst ? "file" : "embedded";
            DataTable table = DataTable.CreateFromArray((Godot.Collections.Array)entries);
            var filled = new Array<ItemEntry>();
            ExpectEqual(table.FillArray((Godot.Collections.Array)filled), Error.Ok, $"mixed, {first} first, DataTable: FillArray");
            ExpectPriceMixed(filled, fileFirst, dataPath, $"mixed, {first} first, DataTable");
        }
        DirAccess.RemoveAbsolute(dataPath);
    }

    private void ExpectPriceMixed(Array<ItemEntry> loaded, bool fileFirst, string dataPath, string context)
    {
        if (!ExpectEqual(loaded.Count, 2, context + ": one element per row"))
        {
            return;
        }
        for (int index = 0; index < 2; index++)
        {
            PriceData data = loaded[index].Data;
            string row = $"{context}: row {index}";
            if ((index == 0) == fileFirst)
            {
                Expect(data != null && data.ResourcePath == dataPath, row + " keeps the resource in a file");
                continue;
            }
            Expect(data != null && data.ResourcePath == "", row + " is a sub-resource again");
            ExpectEqual(data?.Price ?? -1L, 10L * (index + 1), row + " keeps the price");
            ExpectEqual(data?.Currency ?? "", "C" + index, row + " keeps the currency");
        }
    }

    private void TestPlainClasses()
    {
        var items = new List<UnitPoco>
        {
            new() { Id = 1, Name = "Archer", Hp = 40 },
            new() { Id = 2, Name = "Knight", Hp = 55 },
        };
        DataTable table = items.FromEnumerable();
        ExpectEqual(table.GetRowCount(), 2, "one row per item");
        ExpectEqual(table.GetColumnCount(), 3, "one column per public property");
        ExpectEqual(table.GetColumnName(1).ToString(), "Name", "the columns are in declaration order");
        ExpectEqual(table.RowName.ToString(), "UnitPoco", "the row name is the class name");
        List<UnitPoco> back = table.ToList<UnitPoco>();
        ExpectEqual(back.Count, 2, "ToList gives one item per row");
        ExpectEqual(back[1].Name, "Knight", "a property is the cell");
        ExpectEqual(back[1].Hp, 55, "an int property is the cell");

    }

    private void TestPlainClassEdgeCases()
    {
        // Nullable<T> is a column; null is an absent cell. A property that is no Variant type is not a column.
        var extras = new List<UnitExtra> { new() { Id = 1, Level = 3 }, new() { Id = 2 } };
        DataTable table = extras.FromEnumerable();
        ExpectEqual(table.GetColumnCount(), 2, "the DateTime property is no column");
        Expect(table.HasCell(0, table.FindColumn("Level")), "a value of a nullable property is a cell");
        Expect(!table.HasCell(1, table.FindColumn("Level")), "null is an absent cell");
        List<UnitExtra> back = table.ToList<UnitExtra>();
        ExpectEqual(back[0].Level, 3, "a nullable property is read back");
        Expect(back[1].Level is null, "an absent cell keeps null");

        // A cell that does not convert keeps the value of the constructor.
        var texts = new DataTable();
        texts.AddColumn("Id", Variant.Type.String);
        texts.AddRow(new Dictionary { { "Id", "12" } });
        texts.AddRow(new Dictionary { { "Id", "abc" } });
        List<UnitExtra> converted = texts.ToList<UnitExtra>();
        ExpectEqual(converted[0].Id, 12L, "a text cell is converted");
        ExpectEqual(converted[1].Id, 99L, "a cell that does not convert keeps the default");
        Expect(texts.GetColumnType(0) == Variant.Type.String, "ToList leaves the table as it is");

        // No usable property: an error instead of an empty table.
        bool thrown = false;
        try
        {
            _ = new List<UnitNothing>().FromEnumerable();
        }
        catch (System.InvalidOperationException)
        {
            thrown = true;
        }
        Expect(thrown, "a class without a Variant property throws");
    }
    private void TestTableGrid()
    {
        var table = MakeUnits();
        var grid = new DataTableGrid();
        grid.Size = new Vector2(400, 300);
        grid.Table = table;
        AddChild(grid);

        ExpectEqual(grid.ColumnEdit, DataTableGrid.ColumnPermission.Resize, "only resizing by default");
        Expect(!grid.ApplyColumnEdit(1, DataTableGrid.ColumnAction.Rename, "title"), "rename refused without ColumnPermission.Rename");
        grid.ColumnEdit = DataTableGrid.ColumnPermission.Rename | DataTableGrid.ColumnPermission.Retype;
        Expect(grid.ApplyColumnEdit(1, DataTableGrid.ColumnAction.Rename, "title"), "rename applies");
        ExpectEqual(table.GetColumnName(1).ToString(), "title", "rename changes the table");
        Expect(!grid.ApplyColumnEdit(1, DataTableGrid.ColumnAction.Rename, "id"), "a name the table has is refused");
        Expect(!grid.ApplyColumnEdit(1, DataTableGrid.ColumnAction.Rename, ""), "an empty name is refused");
        Expect(!grid.ApplyColumnEdit(2, DataTableGrid.ColumnAction.Insert), "insert needs ColumnPermission.Structure");
        Expect(grid.ApplyColumnEdit(2, DataTableGrid.ColumnAction.Retype, (long)Variant.Type.String), "retype applies");
        ExpectEqual(table.GetColumnType(2), Variant.Type.String, "retype changes the table");
        Expect(!grid.ApplyColumnEdit(2, DataTableGrid.ColumnAction.Retype, (long)Variant.Type.String), "the same type is refused");

        ExpectEqual(grid.GetShownRowCount(), 3, "every row shown without a filter");
        grid.SetFilter("ight", table.FindColumn("title"));
        ExpectEqual(grid.GetShownRowCount(), 1, "the filter shows the matching rows");
        ExpectEqual(grid.GetViewRow(1), 0, "the matching row gets the first view row");
        ExpectEqual(grid.GetViewRow(0), -1, "a row hidden by the filter has no view row");
        grid.FilterText = "";
        ExpectEqual(grid.GetShownRowCount(), 3, "an empty filter shows every row again");

        grid.SelectMode = DataTableGrid.SelectionKind.None;
        ExpectEqual(grid.SelectMode, DataTableGrid.SelectionKind.None, "SelectionKind.None set");
        grid.SelectMode = DataTableGrid.SelectionKind.Rows;

        table.AddColumn("rank", Variant.Type.Int);
        DataLayoutColumn rankLayout = table.Layout.GetColumn("rank");
        rankLayout.Kind = DataLayoutColumn.ColumnKind.Enum;
        rankLayout.EnumNames = new[] { "bronze", "silver", "gold" };
        int rankColumn = table.FindColumn("rank");
        Expect(grid.EditCell(0, rankColumn), "an enum column opens an editor");
        grid.SubmitCellEdit(2);
        Expect(table.GetCell(0, rankColumn).AsInt32() == 2, "the enum value is written");
        Expect(!grid.IsEditing(), "submit closes the editor");

        grid.QueueFree();
    }

    private void TestTableContainer()
    {
        var table = MakeUnits();
        var box = new DataTableContainer();
        box.Table = table;
        AddChild(box);

        Expect(box.GetGrid().Table == table, "the grid shows the table");
        Expect(box.GetToolbar() != null, "GetToolbar returns the toolbar");
        Expect(box.GetStatusBar() != null, "GetStatusBar returns the status bar");
        Expect(box.ToolbarVisible, "the toolbar is shown by default");
        Expect(box.SearchVisible, "the search field is shown by default");
        Expect(box.StatusBarVisible, "the status bar is shown by default");
        Expect(box.PageSize == 100, "pages of 100 rows by default");
        Expect(box.GetGrid().RowLimit == 100, "the grid shows pages of 100 rows");
        box.PageSize = 0;
        Expect(box.GetGrid().RowLimit == 0, "PageSize 0 shows all rows");
        box.PageSize = 100;
        box.ToolbarVisible = false;
        Expect(!box.IsToolbarVisible(), "ToolbarVisible hides the toolbar");
        box.ToolbarVisible = true;
        box.SearchVisible = false;
        Expect(!box.IsSearchVisible(), "SearchVisible hides the search field");
        box.SearchVisible = true;
        box.StatusBarVisible = false;
        Expect(!box.IsStatusBarVisible(), "StatusBarVisible hides the status bar");
        box.StatusBarVisible = true;
        box.Editable = false;
        Expect(!box.GetGrid().Editable, "Editable is forwarded to the grid");
        box.Editable = true;

        ExpectEqual(box.ToolbarButtons, DataTableContainer.ToolbarButton.AddRow | DataTableContainer.ToolbarButton.RemoveRows, "add and remove rows by default");
        box.ToolbarButtons = DataTableContainer.ToolbarButton.AddRow | DataTableContainer.ToolbarButton.RemoveRows | DataTableContainer.ToolbarButton.Undo | DataTableContainer.ToolbarButton.Redo;
        ExpectEqual(box.ToolbarButtons, DataTableContainer.ToolbarButton.AddRow | DataTableContainer.ToolbarButton.RemoveRows | DataTableContainer.ToolbarButton.Undo | DataTableContainer.ToolbarButton.Redo, "ToolbarButtons sets the built-in buttons");
        var custom = new Button();
        box.GetToolbar().AddChild(custom);
        Expect(box.GetToolbar().GetChild(-2) == custom, "a custom button comes after the built-in ones, right before the search field");

        var empty = new DataTable();
        empty.AddColumn("id", Variant.Type.Int);
        box.Table = empty;
        box.SetEmptyText("Nothing here");
        Expect(HasLabel(box, "Nothing here"), "SetEmptyText sets the empty text");
        box.SetEmptyText("");
        Expect(HasLabel(box, "No rows"), "an empty text restores the default");
        box.SetStatusMessage("Saved");
        Expect(HasLabel(box, "Saved"), "SetStatusMessage shows the message");
        box.SetStatusMessage("");
        Expect(!HasLabel(box, "Saved"), "an empty message clears it");
        box.Table = table;

        var history = new UndoRedo();
        box.UndoRedo = history;
        Expect(box.UndoRedo == history, "UndoRedo returns the history");
        Expect(!box.GetGrid().CommitEdits, "the container applies the edits itself");
        int hpColumn = table.FindColumn("hp");
        box.GetGrid().EditCell(0, hpColumn);
        box.GetGrid().SubmitCellEdit("70");
        ExpectEqual(table.GetCell(0, hpColumn).AsInt32(), 70, "the cell edit is written");
        history.Undo();
        ExpectEqual(table.GetCell(0, hpColumn).AsInt32(), 40, "undo restores the cell");
        history.Redo();
        ExpectEqual(table.GetCell(0, hpColumn).AsInt32(), 70, "redo writes the cell again");
        box.UndoRedo = null;
        Expect(box.GetGrid().CommitEdits, "null gives CommitEdits back");
        history.Free();

        var requests = new List<string>();
        box.UndoRequested += () => requests.Add("undo");
        box.RedoRequested += () => requests.Add("redo");
        box.EmitSignal(DataTableContainer.SignalName.UndoRequested);
        box.EmitSignal(DataTableContainer.SignalName.RedoRequested);
        ExpectEqual(string.Join(",", requests), "undo,redo", "the requests reach the owner");
        box.SetUndoEnabled(false);
        box.SetRedoEnabled(false);

        box.QueueFree();
    }

    private static DataTable MakeOperationTable()
    {
        var table = new DataTable();
        table.AddColumn("Id", Variant.Type.Int);
        table.AddColumn("Name", Variant.Type.String);
        table.AddRow(new Dictionary { { "Id", 1 }, { "Name", "Archer" } });
        table.AddRow(new Dictionary { { "Id", 2 }, { "Name", "Knight" } });
        return table;
    }

    private void TestOperations()
    {
        // Apply, revert (undo) and apply again (redo) one cell edit.
        DataTable table = MakeOperationTable();
        int nameColumn = table.FindColumn("Name");
        DataOperation edit = DataOperation.SetCells(new int[] { 0 }, new int[] { nameColumn }, new Array { "Scout" });
        ExpectEqual(table.ApplyOperation(edit), Error.Ok, "ApplyOperation applies a cell edit");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Scout", "the applied edit writes the cell");
        ExpectEqual(table.RevertOperation(edit), Error.Ok, "RevertOperation undoes the edit");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Archer", "revert restores the old value");
        ExpectEqual(table.ApplyOperation(edit), Error.Ok, "ApplyOperation redoes the edit");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Scout", "redo writes the value again");
        ExpectEqual(table.ApplyOperation(edit), Error.AlreadyInUse, "an applied operation is not applied twice");

        // RemoveRows and its revert keep the cells.
        table = MakeOperationTable();
        DataOperation remove = DataOperation.RemoveRows(new int[] { 0 });
        ExpectEqual(table.ApplyOperation(remove), Error.Ok, "ApplyOperation removes rows");
        ExpectEqual(table.GetRowCount(), 1, "RemoveRows removes the row");
        ExpectEqual(table.RevertOperation(remove), Error.Ok, "RevertOperation restores the rows");
        ExpectEqual(table.GetRowCount(), 2, "revert brings the row count back");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Archer", "revert keeps the cells of the first row");
        ExpectEqual(table.GetCell(1, nameColumn).AsString(), "Knight", "revert keeps the cells of the second row");

        // A group is one undo step: InsertRows and SetCells revert together.
        table = MakeOperationTable();
        DataOperation addMage = DataOperation.InsertRows(2, new Array<Dictionary> { new Dictionary { { "Id", 3 }, { "Name", "Mage" } } });
        DataOperation fillGuard = DataOperation.SetCells(new int[] { 0 }, new int[] { nameColumn }, new Array { "Guard" });
        DataOperation group = DataOperation.Group(new Array<DataOperation> { addMage, fillGuard });
        ExpectEqual(table.ApplyOperation(group), Error.Ok, "ApplyOperation applies a group");
        ExpectEqual(table.GetRowCount(), 3, "the group inserts the row");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Guard", "the group sets the cell");
        ExpectEqual(table.RevertOperation(group), Error.Ok, "RevertOperation undoes the group");
        ExpectEqual(table.GetRowCount(), 2, "one revert removes the inserted row");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Archer", "one revert restores the cell");

        // Merge joins two edits of the same cell: the first old value, the last new value.
        table = MakeOperationTable();
        DataOperation first = DataOperation.SetCells(new int[] { 0 }, new int[] { 0 }, new Array { 5 });
        DataOperation next = DataOperation.SetCells(new int[] { 0 }, new int[] { 0 }, new Array { 7 });
        ExpectEqual(table.ApplyOperation(first), Error.Ok, "ApplyOperation applies the first edit");
        ExpectEqual(first.Merge(next), true, "Merge joins two edits of the same cell");
        ExpectEqual(table.RevertOperation(first), Error.Ok, "RevertOperation undoes the merged edit");
        ExpectEqual(table.GetCell(0, 0).AsInt32(), 1, "revert restores the first old value");
        ExpectEqual(table.ApplyOperation(first), Error.Ok, "ApplyOperation redoes the merged edit");
        ExpectEqual(table.GetCell(0, 0).AsInt32(), 7, "redo writes the last new value");

        // LIFO: an older operation cannot be reverted after the row count changed.
        table = MakeOperationTable();
        DataOperation older = DataOperation.SetCells(new int[] { 0 }, new int[] { nameColumn }, new Array { "Scout" });
        DataOperation newer = DataOperation.RemoveRows(new int[] { 1 });
        ExpectEqual(table.ApplyOperation(older), Error.Ok, "ApplyOperation applies the older edit");
        ExpectEqual(table.ApplyOperation(newer), Error.Ok, "ApplyOperation applies the newer removal");
        ExpectEqual(table.RevertOperation(older), Error.InvalidData, "revert of an older operation after a row removal is refused");
        ExpectEqual(table.RevertOperation(newer), Error.Ok, "the newest operation reverts first");
        ExpectEqual(table.RevertOperation(older), Error.Ok, "the older operation reverts after the newer one");
        ExpectEqual(table.GetCell(0, nameColumn).AsString(), "Archer", "the LIFO undo restores the cell");
    }

    private static void StoreBytes(string path, byte[] bytes)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreBuffer(bytes);
    }

    private static void StoreText(string path, string text) => StoreBytes(path, text.ToUtf8Buffer());

    private static DataTable ReadTable(string path, int maxRows)
    {
        var table = new DataTable();
        var reader = new DataTableReader();
        reader.Open(path);
        while (!reader.IsEof())
        {
            reader.ReadRows(table, maxRows);
        }
        return table;
    }

    private void TestOddFiles()
    {
        const string path = "user://data_tables_odd_cs.json";
        const string csvPath = "user://data_tables_odd_cs.csv";
        // A text that starts shortly before the 64 KiB chunk border of the readers and ends after it.
        bool whole = true;
        for (int before = 0; before < 20; before++)
        {
            string filler = new('x', 65536 - before - 24);
            StoreText(path, "[{\"id\":1,\"text\":\"" + filler + "\"},{\"id\":22,\"text\":\"Größe 😀\"}]");
            StoreText(csvPath, "id,text\n1," + filler + "\n22,\"Größe, 😀\"\n");
            whole &= JsonReader.Open(path).ReadRecords(9)[1].AsGodotDictionary()["text"].AsString() == "Größe 😀";
            whole &= CsvReader.Open(csvPath).ReadRecords(9)[1].AsGodotDictionary()["text"].AsString() == "Größe, 😀";
            DataTable jsonTable = ReadTable(path, 9);
            DataTable csvTable = ReadTable(csvPath, 9);
            whole &= jsonTable.GetCell(1, 0).AsInt32() == 22 && jsonTable.GetCell(1, 1).AsString() == "Größe 😀";
            whole &= csvTable.GetCell(1, 0).AsInt32() == 22 && csvTable.GetCell(1, 1).AsString() == "Größe, 😀";
        }
        Expect(whole, "a text over the 64 KiB border reads whole (JSON, CSV, record and table)");
        // Numbers at the limits.
        StoreText(path, "[{\"v\":9223372036854775807},{\"v\":-9223372036854775808}]");
        DataTable limits = ReadTable(path, 1);
        ExpectEqual(limits.GetColumnType(0), Variant.Type.Int, "the int64 limits read as int");
        Expect(limits.GetCell(0, 0).AsInt64() == long.MaxValue && limits.GetCell(1, 0).AsInt64() == long.MinValue, "the int64 limits keep their value");
        StoreText(path, "[{\"v\":1e400},{\"v\":9223372036854775808}]");
        DataTable over = ReadTable(path, 9);
        Expect(double.IsPositiveInfinity(over.GetCell(0, 0).AsDouble()) && over.GetCell(1, 0).AsDouble() == 9223372036854775808.0, "1e400 is inf, an integer over int64 is a float");
        // A key twice, the second time escaped: the last one counts.
        StoreText(path, "[{\"a\":1,\"\\u0061\":2}]");
        ExpectEqual(ReadTable(path, 9).GetCell(0, 0).AsInt32(), 2, "a key twice in a record: the last cell counts");
        // 200 keys in another order per record.
        var lines = new List<string>();
        for (int row = 0; row < 3; row++)
        {
            lines.Add("{" + string.Join(",", Enumerable.Range(0, 200).Select(key => $"\"k{(key * 7 + row) % 200}\":{key}")) + "}");
        }
        StoreText(path, "[" + string.Join(",", lines) + "]");
        DataTable wide = ReadTable(path, 2);
        ExpectEqual(wide.GetColumnCount(), 200, "200 keys are 200 columns");
        bool inPlace = true;
        for (int row = 0; row < 3; row++)
        {
            for (int key = 0; key < 200; key++)
            {
                inPlace &= wide.GetCell(row, wide.FindColumn($"k{(key * 7 + row) % 200}")).AsInt32() == key;
            }
        }
        Expect(inPlace, "every cell of 200 keys is in the column of its key");
        // BOM, empty file, broken line, a byte that is no UTF-8.
        StoreText(csvPath, "\uFEFFid,n\r\n1,2\r\n");
        DataTable bom = ReadTable(csvPath, 9);
        Expect(bom.FindColumn("id") == 0 && bom.GetCell(0, 1).AsInt32() == 2, "a CSV with BOM and CR/LF reads without them");
        StoreBytes(path, []);
        ExpectEqual(JsonReader.Open(path).GetResult().GetErrorMessage(), "The file is empty.", "an empty JSON file is an error");
        StoreText(path, "[{\"ä\":\"ö\"},\n{\"ä\":\"ö\",x}]");
        JsonReader broken = JsonReader.Open(path);
        ExpectEqual(broken.ReadRecords(9).Count, 1, "the records before the broken one are read");
        Expect(broken.GetResult().GetErrorLine() == 2 && broken.GetResult().GetErrorColumn() == 10, "the error names the line and the column in characters");
        StoreBytes(path, [.. "[{\"a\":\"x".ToUtf8Buffer(), 0xFF, .. "y\"}]".ToUtf8Buffer()]);
        ExpectEqual(JsonReader.Open(path).ReadRecord().AsGodotDictionary()["a"].AsString(), "x\uFFFDy", "a byte that is no UTF-8 reads as the replacement character");
        DirAccess.RemoveAbsolute(path);
        DirAccess.RemoveAbsolute(csvPath);
    }

    private const string ReaderItems = "[{\"id\":1,\"name\":\"Archer\",\"hp\":40},{\"id\":2,\"name\":\"Knight\"},{\"id\":3,\"name\":\"Mage\",\"hp\":30}]";

    private void TestReader()
    {
        const string path = "user://data_tables_reader_cs.json";
        StoreText(path, ReaderItems);
        var reader = new DataTableReader();
        ExpectEqual(reader.IsOpen(), false, "reader starts closed");
        ExpectEqual(reader.Open(path), Error.Ok, "open a JSON file");
        ExpectEqual(reader.IsOpen(), true, "reader is open");
        ExpectEqual(reader.GetRowIndex(), 0L, "row index at the start");
        ExpectEqual(reader.ReadRow()["id"].AsInt32(), 1, "first row id");
        Array<DataLayoutColumn> columns = reader.GetColumns();
        ExpectEqual(columns.Count, 3, "column count");
        ExpectEqual(columns[0].Name.ToString(), "id", "column 1 name");
        ExpectEqual(reader.GetRowIndex(), 1L, "row index after one row");
        ExpectEqual(reader.ReadRow().ContainsKey("hp"), false, "absent cell is not in the row");
        var rest = new DataTable();
        ExpectEqual(reader.ReadRows(rest, 5), Error.FileEof, "ReadRows at the end of the file");
        ExpectEqual((long)rest.GetRowCount(), 1L, "ReadRows stops at the end");
        ExpectEqual(reader.IsEof(), true, "eof after the last row");
        ExpectEqual(reader.GetRowCount(), 3L, "row count is known at the end");
        ExpectEqual(reader.ReadRow().Count, 0, "ReadRow at the end is empty");
        ExpectEqual(reader.ReadObject(new UnitRecord()), Error.FileEof, "ReadObject at the end");
        ExpectEqual(reader.SeekRow(0), Error.Ok, "seek back to row 0");
        var unit = new UnitRecord();
        ExpectEqual(reader.ReadObject(unit), Error.Ok, "ReadObject sets the properties");
        ExpectEqual(unit.Id, 1L, "ReadObject: Id");
        ExpectEqual(unit.Name, "Archer", "ReadObject: Name");
        ExpectEqual(unit.Hp, 40L, "ReadObject: Hp");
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
        const string path = "user://data_tables_bad_cs.json";
        StoreText(path, "NOPE");
        var reader = new DataTableReader();
        // Expected error: the file is not a table.
        ExpectEqual(reader.Open(path), Error.CantOpen, "bad file opens with ERR_CANT_OPEN");
        ExpectEqual(reader.IsOpen(), false, "bad file leaves the reader closed");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestReaderCsv()
    {
        // The reader types a CSV cell by its text without a layout.
        const string path = "user://data_tables_reader_cs.csv";
        StoreText(path, "id,name,hp\n1,Archer,40\n2,Knight,\n3,Mage,30\n");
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
        const string path = "user://data_tables_free_cs.json";
        StoreText(path, ReaderItems);
        var reader = new DataTableReader();
        reader.Open(path);
        reader.ReadRow();
        reader.Dispose();
        ExpectEqual(DirAccess.RemoveAbsolute(path), Error.Ok, "file deleted after the reader is freed mid-file");
    }

    private async Task TestLoadTable()
    {
        const string path = "user://load_table_200.csv";
        var text = new System.Text.StringBuilder("id,name\n");
        for (int i = 1; i <= 200; i++)
        {
            text.Append($"{i},Unit {i}\n");
        }
        var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text.ToString());
        file.Close();

        var layout = new DataLayout();
        layout.Columns = new Array<DataLayoutColumn>
        {
            new DataLayoutColumn { Name = "id", ValueType = Variant.Type.Int },
            new DataLayoutColumn { Name = "name", ValueType = Variant.Type.String },
        };
        var box = new DataTableContainer();
        AddChild(box);
        var results = new List<int>();
        box.LoadFinished += (error) => results.Add((int)error);
        ExpectEqual(box.LoadTable(path, layout), Error.Ok, "LoadTable opens the file");
        Expect(box.IsLoading(), "IsLoading is true while the load runs");
        while (box.IsLoading())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ExpectEqual(results[^1], (int)Error.Ok, "LoadFinished reports Ok");
        ExpectEqual(box.Table.GetRowCount(), 200, "LoadTable loads 200 rows");
        Expect(!box.IsLoading(), "IsLoading is false after the load");
        ExpectEqual(box.GetLoadProgress(), 1.0f, "GetLoadProgress is 1.0 after the load");

        results.Clear();
        ExpectEqual(box.LoadTable(path, layout), Error.Ok, "a second LoadTable opens the file");
        box.CancelLoad();
        while (box.IsLoading())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ExpectEqual(results[^1], (int)Error.Skip, "CancelLoad finishes with Error.Skip");
        Expect(!box.IsLoading(), "IsLoading is false after CancelLoad");

        box.QueueFree();
        DirAccess.RemoveAbsolute(path);
    }

    private static bool HasLabel(Node node, string text)
    {
        foreach (Node child in node.GetChildren(true))
        {
            if (child is Label label && label.Text == text)
            {
                return true;
            }
            if (HasLabel(child, text))
            {
                return true;
            }
        }
        return false;
    }

    private static DataTable MakeUnits()
    {
        var table = new DataTable();
        table.AddColumn("id", Variant.Type.Int);
        table.AddColumn("name", Variant.Type.String);
        table.AddColumn("hp", Variant.Type.Int);
        table.AddRow(new Dictionary { { "id", 1 }, { "name", "Archer" }, { "hp", 40 } });
        table.AddRow(new Dictionary { { "id", 2 }, { "name", "Knight" } });
        table.AddRow(new Dictionary { { "id", 3 }, { "name", "Mage" }, { "hp", 30 } });
        return table;
    }

    private void TestColumns()
    {
        var table = new DataTable();
        Expect(table.Layout == null, "a new table has no layout");
        table.AddColumn("id", Variant.Type.Int);
        Expect(table.Layout != null, "the first column creates the layout");
        table.AddColumn("any");
        table.AddColumn("name", Variant.Type.String, 1);
        ExpectEqual(table.GetColumnCount(), 3, "AddColumn adds columns");
        ExpectEqual(table.GetColumnName(1).ToString(), "name", "AddColumn inserts at the position");
        ExpectEqual(table.GetColumnType(0), Variant.Type.Int, "GetColumnType returns the type");
        ExpectEqual(table.GetColumnType(2), Variant.Type.Nil, "a column without a type is Nil");
        ExpectEqual(table.FindColumn("any"), 2, "FindColumn finds a column");
        ExpectEqual(table.FindColumn("missing"), -1, "FindColumn returns -1");
        ExpectEqual(table.Layout.Columns.Count, 3, "columns are columns of the layout");
        table.RenameColumn(2, "value");
        ExpectEqual(table.Layout.FindColumn("value"), 2, "RenameColumn renames the layout column");
        table.RemoveColumn(1);
        ExpectEqual(table.GetColumnCount(), 2, "RemoveColumn removes the column");
        ExpectEqual(table.Layout.Columns.Count, 2, "RemoveColumn removes the layout column");
    }

    private void TestRowsAndCells()
    {
        DataTable table = MakeUnits();
        ExpectEqual(table.GetRowCount(), 3, "AddRow adds rows");
        ExpectEqual(table.GetCell(0, 1).AsString(), "Archer", "GetCell reads a cell");
        table.SetCell(0, 2, "45");
        ExpectEqual(table.GetCell(0, 2).AsInt32(), 45, "SetCell converts text to the column type");
        table.SetCell(0, 2, 46.0);
        ExpectEqual(table.GetCell(0, 2).VariantType, Variant.Type.Int, "SetCell converts a whole float to int");
        table.InsertRow(0, new Dictionary { { "name", "Scout" } });
        ExpectEqual(table.GetRowCount(), 4, "InsertRow inserts a row");
        ExpectEqual(table.GetCell(1, 1).AsString(), "Archer", "InsertRow moves the rows down");
        table.RemoveRows(0);
        ExpectEqual(table.GetCell(0, 1).AsString(), "Archer", "RemoveRows removes one row by default");
        table.RemoveRows(1, 2);
        ExpectEqual(table.GetRowCount(), 1, "RemoveRows removes several rows");
        table.SetRow(0, new Dictionary { { "id", 9 }, { "hp", 31 } });
        Dictionary row = table.GetRow(0);
        ExpectEqual(row.Count, 2, "SetRow replaces the row");
        ExpectEqual(row["hp"].AsInt32(), 31, "SetRow sets the cells");
    }

    private void TestAbsentCells()
    {
        DataTable table = MakeUnits();
        Expect(!table.HasCell(1, 2), "a key the row does not have is an absent cell");
        ExpectEqual(table.GetCell(1, 2).VariantType, Variant.Type.Nil, "GetCell of an absent cell is null");
        Expect(!table.GetRow(1).ContainsKey("hp"), "GetRow leaves absent cells out");
        table.EraseCell(0, 2);
        Expect(!table.HasCell(0, 2), "EraseCell makes a cell absent");
        table.AddColumn("note");
        table.SetCell(0, 3, default);
        Expect(table.HasCell(0, 3), "null is a value in a column without a type");
    }

    private void TestColumnArrays()
    {
        DataTable table = MakeUnits();
        table.AddColumn("alive", Variant.Type.Bool);
        table.AddColumn("speed", Variant.Type.Float);
        table.AddColumn("tint", Variant.Type.Color);
        table.SetCell(0, 3, true);
        table.SetCell(0, 4, 1.5);
        table.SetCell(0, 5, Colors.Red);
        Expect(table.GetColumnValues(2).AsInt64Array().SequenceEqual([40L, 0L, 30L]), "an int column is a PackedInt64Array");
        ExpectEqual(table.GetColumnValues(1).VariantType, Variant.Type.PackedStringArray, "a String column is a PackedStringArray");
        Expect(table.GetColumnValues(3).AsByteArray().SequenceEqual(new byte[] { 1, 0, 0 }), "a bool column is a PackedByteArray");
        Expect(table.GetColumnValues(4).AsFloat64Array().SequenceEqual([1.5, 0.0, 0.0]), "a float column is a PackedFloat64Array");
        Array tints = table.GetColumnValues(5).AsGodotArray();
        ExpectEqual(tints[0].AsColor(), Colors.Red, "other columns are an Array");
    }

    private void TestSignals()
    {
        DataTable table = MakeUnits();
        table.CellsChanged += (row, column, rowCount, columnCount) => _signals.Add($"cells_changed {row} {column} {rowCount} {columnCount}");
        table.RowsInserted += (row, count) => _signals.Add($"rows_inserted {row} {count}");
        table.RowsRemoved += (row, count) => _signals.Add($"rows_removed {row} {count}");
        table.ColumnsChanged += () => _signals.Add("columns_changed");
        table.Changed += () => _signals.Add("changed");
        _signals.Clear();
        table.SetCell(1, 2, 50);
        Expect(_signals.SequenceEqual(["cells_changed 1 2 1 1", "changed"]), "SetCell emits CellsChanged and Changed");
        _signals.Clear();
        table.AddRow();
        ExpectEqual(_signals[0], "rows_inserted 3 1", "AddRow emits RowsInserted");
        _signals.Clear();
        table.RemoveRows(0, 2);
        ExpectEqual(_signals[0], "rows_removed 0 2", "RemoveRows emits RowsRemoved");
        _signals.Clear();
        table.AddColumn("level", Variant.Type.Int);
        ExpectEqual(_signals[0], "columns_changed", "AddColumn emits ColumnsChanged");
        _signals.Clear();
        table.SortRows(0);
        ExpectEqual(_signals[0], "cells_changed 0 0 2 4", "SortRows emits CellsChanged for all cells");
    }

    private void TestColumnType()
    {
        DataTable table = MakeUnits();
        DataResult toText = table.SetColumnType(2, Variant.Type.String);
        ExpectEqual(toText.GetWarnings().Length, 0, "every int converts to String");
        ExpectEqual(table.GetCell(0, 2).AsString(), "40", "SetColumnType converts the cells");
        DataResult toInt = table.SetColumnType(1, Variant.Type.Int);
        ExpectEqual(toInt.GetWarnings().Length, 3, "names do not convert to int: one warning each");
        Expect(!table.HasCell(0, 1), "a cell that does not convert becomes absent");
    }

    private void TestLayout()
    {
        DataTable table = MakeUnits();
        var columns = table.Layout.Columns;
        columns.Add(new DataLayoutColumn { Name = "level", ValueType = Variant.Type.Int });
        table.Layout.Columns = columns;
        ExpectEqual(table.GetColumnCount(), 4, "a column added to the layout adds a column");
        columns = table.Layout.Columns;
        columns.RemoveAt(1);
        table.Layout.Columns = columns;
        ExpectEqual(table.GetColumnName(1).ToString(), "hp", "a column removed from the layout removes its column");
        var shared = new DataLayout();
        shared.Columns = new Array<DataLayoutColumn>
        {
            new DataLayoutColumn { Name = "hp", ValueType = Variant.Type.Int },
            new DataLayoutColumn { Name = "id", ValueType = Variant.Type.Int },
        };
        table.Layout = shared;
        ExpectEqual(table.GetCell(0, 0).AsInt32(), 40, "a new layout keeps cells of columns with the same name");
        var other = new DataTable();
        other.Layout = shared;
        table.AddColumn("name", Variant.Type.String);
        ExpectEqual(other.GetColumnCount(), 3, "tables with one layout share their columns");
        table.Layout = null;
        ExpectEqual(table.GetColumnCount(), 0, "a null layout removes all columns");
    }

    private void TestFindAndSort()
    {
        DataTable table = MakeUnits();
        table.AddRow(new Dictionary { { "id", 4 }, { "name", "Rogue" }, { "hp", 30 } });
        Expect(table.FindRows(2, 30).SequenceEqual([2, 3]), "FindRows finds equal cells");
        Expect(table.FindRows(2, "40").SequenceEqual([0]), "FindRows converts the value");
        table.SortRows(2);
        Expect(table.GetColumnValues(0).AsInt64Array().SequenceEqual([3L, 4L, 1L, 2L]), "SortRows is stable, absent cells last");
        table.SortRows(2, DataTable.SortOrder.Descending);
        Expect(table.GetColumnValues(0).AsInt64Array().SequenceEqual([1L, 3L, 4L, 2L]), "Descending sorts largest first");
        table.SortRows(1, DataTable.SortOrder.Ascending);
        ExpectEqual(table.GetCell(3, 1).AsString(), "Rogue", "Ascending sorts smallest first");
    }

    private void TestValidate()
    {
        DataTable table = MakeUnits();
        Expect(table.Validate().IsOk(), "a table without a key column is valid");
        table.KeyColumn = "id";
        DataResult result = table.Validate();
        Expect(result.IsOk(), "unique keys are valid");
        ExpectEqual(result.GetWarnings().Length, 0, "unique keys give no warning");
        table.AddRow(new Dictionary { { "id", 1 }, { "name", "Twin" } });
        ExpectEqual(table.Validate().GetWarnings().Length, 1, "Validate reports the repeated key as a warning");
        table.AddRow(new Dictionary { { "name", "Nameless" } });
        ExpectEqual(table.Validate().GetWarnings().Length, 2, "Validate reports a row without a key too");
    }

    private void TestRecords()
    {
        var records = new Array
        {
            new Dictionary { { "id", 1 }, { "speed", 1.5 } },
            new Dictionary { { "id", 2 }, { "speed", 2 }, { "tag", "x" } },
            new Dictionary { { "id", 3 }, { "tag", 7 } },
        };
        DataTable table = DataTable.CreateFromRecords(records);
        ExpectEqual(table.GetColumnCount(), 3, "the columns are the union of the keys");
        ExpectEqual(table.GetColumnType(1), Variant.Type.Nil, "int and float give a Variant column");
        ExpectEqual(table.GetCell(1, 1).VariantType, Variant.Type.Int, "an int value keeps its type");
        ExpectEqual(table.GetColumnType(2), Variant.Type.Nil, "mixed types give a Variant column");
        Expect(!table.HasCell(0, 2), "a missing key is an absent cell");
        Dictionary third = table.Rows[2];
        ExpectEqual(third.Count, 2, "Rows leaves absent cells out");
        ExpectEqual(third["tag"].AsInt32(), 7, "Rows keeps the values");
    }

    private static DataTable MakeItems()
    {
        var table = new DataTable();
        table.TableName = "Items";
        table.RowName = "Item";
        table.AddColumn("Id", Variant.Type.Int);
        table.AddColumn("Name", Variant.Type.String);
        table.AddRow(new Dictionary { { "Id", 1 }, { "Name", "Sword" } });
        table.AddRow(new Dictionary { { "Id", 2 }, { "Name", "Shield" } });
        return table;
    }

    private void TestResourceFile()
    {
        DataTable items = MakeItems();
        items.KeyColumn = "Id";
        const string path = "user://data_tables_formats_cs.res";
        ExpectEqual(ResourceSaver.Save(items, path), Error.Ok, "a table saves as .res");
        var loaded = ResourceLoader.Load<DataTable>(path, null, ResourceLoader.CacheMode.Ignore);
        ExpectEqual(Json.Stringify(loaded.Rows), Json.Stringify(items.Rows), "a loaded .res has the same rows");
        ExpectEqual(loaded.KeyColumn.ToString(), "Id", "the .res keeps the key column");
        ExpectEqual(loaded.TableName.ToString(), "Items", "the .res keeps the table name");
        var weapons = new DataTable();
        weapons.AddColumn("Key", Variant.Type.String);
        weapons.AddColumn("Damage", Variant.Type.Int);
        weapons.KeyColumn = "Key";
        weapons.AddRow(new Dictionary { { "Key", "sword" }, { "Damage", 5 } });
        weapons.AddRow(new Dictionary { { "Key", "sword" }, { "Damage", 6 } });
        ExpectEqual(weapons.Validate().GetWarnings().Length, 1, "Validate reports a repeated key");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestSaveAndLoad()
    {
        DataTable table = MakeUnits();
        const string path = "user://data_tables_test_cs.tres";
        ExpectEqual(ResourceSaver.Save(table, path), Error.Ok, "a table saves as .tres");
        var loaded = ResourceLoader.Load<DataTable>(path, null, ResourceLoader.CacheMode.Ignore);
        ExpectEqual(Json.Stringify(loaded.Rows), Json.Stringify(table.Rows), "a loaded table has the same rows");
        Expect(!loaded.HasCell(1, 2), "absent cells stay absent");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestNamesAndColumns()
    {
        var table = new DataTable();
        ExpectEqual(table.TableName.ToString(), "", "TableName defaults to empty");
        ExpectEqual(table.RowName.ToString(), "", "RowName defaults to empty");
        table.TableName = "units";
        table.RowName = "unit";
        ExpectEqual(table.TableName.ToString(), "units", "TableName is stored");
        ExpectEqual(table.RowName.ToString(), "unit", "RowName is stored");
        table.AddColumns(new Dictionary { { "id", (int)Variant.Type.Int }, { "name", (int)Variant.Type.String } });
        ExpectEqual(table.GetColumnCount(), 2, "AddColumns adds every column");
        ExpectEqual(table.GetColumnTypes().Count, 2, "GetColumnTypes lists the types by name");
        ExpectEqual(table.Columns.Count, 2, "Columns lists a DataLayoutColumn per column");
        ExpectEqual(table.Columns[1].Name.ToString(), "name", "a column has the name of its column");
    }

    private void TestBulkRows()
    {
        var table = new DataTable();
        table.AddColumns(new Dictionary { { "id", (int)Variant.Type.Int }, { "name", (int)Variant.Type.String } });
        int inserted = 0;
        table.RowsInserted += (row, count) => inserted++;
        table.AddRows(new Array<Dictionary> { new Dictionary { { "id", 1 }, { "name", "Archer" } }, new Dictionary { { "id", 2 }, { "name", "Knight" } } });
        ExpectEqual(table.GetRowCount(), 2, "AddRows adds every row");
        table.InsertRows(1, new Array<Dictionary> { new Dictionary { { "id", 8 }, { "name", "Mage" } }, new Dictionary { { "id", 9 }, { "name", "Rogue" } } });
        ExpectEqual(table.GetRowCount(), 4, "InsertRows adds the rows at the position");
        ExpectEqual(table.GetCell(1, 0).AsInt32(), 8, "the first inserted row is at the position");
        ExpectEqual(inserted, 2, "AddRows and InsertRows emit RowsInserted once each");
        table.ClearRows();
        ExpectEqual(table.GetRowCount(), 0, "ClearRows removes all rows");
        ExpectEqual(table.GetColumnCount(), 2, "ClearRows keeps the columns");
    }

    private void TestFindRow()
    {
        var table = new DataTable();
        table.AddColumns(new Dictionary { { "id", (int)Variant.Type.Int }, { "name", (int)Variant.Type.String } });
        table.AddRows(new Array<Dictionary> { new Dictionary { { "id", 1 }, { "name", "Archer" } }, new Dictionary { { "id", 2 }, { "name", "Knight" } } });
        table.KeyColumn = "id";
        ExpectEqual(table.KeyColumn.ToString(), "id", "KeyColumn is stored");
        ExpectEqual(table.FindRow(2), 1, "FindRow returns the row of the key");
        ExpectEqual(table.FindRow(9), -1, "FindRow returns -1 for a missing key");
        table.InsertRows(0, new Array<Dictionary> { new Dictionary { { "id", 5 }, { "name", "Mage" } } });
        ExpectEqual(table.FindRow(2), 2, "FindRow follows inserted rows");
    }

    private void TestRowHeaderAndMatrix()
    {
        DataTable levels = DataTable.CreateMatrix(new Array { 1, 2, 3 }, new[] { "hp", "attack" }, Variant.Type.Int, 0, "Level", Variant.Type.Int);
        ExpectEqual(levels.GetRowCount(), 3, "CreateMatrix adds a row per row key");
        ExpectEqual(levels.GetColumnName(0).ToString(), "Level", "CreateMatrix names the key column");
        ExpectEqual(levels.GetColumnType(0), Variant.Type.Int, "the key column has the key type");
        ExpectEqual(levels.GetColumnType(2), Variant.Type.Int, "the matrix columns have the value type");
        ExpectEqual(levels.GetValue(2, "hp").AsInt32(), 0, "CreateMatrix fills the cells with the default");
        Expect(levels.HasValue(2, "attack"), "HasValue is true for a filled cell");
        levels.SetValue(3, "hp", 30);
        ExpectEqual(levels.GetValue(3, "hp").AsInt32(), 30, "SetValue writes the matrix cell");
        ExpectEqual(levels.GetValue("3", "hp").AsInt32(), 30, "a text key finds the int key");
        ExpectEqual(levels.GetValue(9, "hp", -1).AsInt32(), -1, "GetValue returns the default for a missing row");
        Expect(!levels.HasValue(9, "hp"), "HasValue is false for a missing row");
        levels.SetValue(4, "hp", 50);
        ExpectEqual(levels.GetRowCount(), 4, "SetValue with a new key adds a row");
        levels.SetValue(1, "speed", 7);
        ExpectEqual(levels.FindColumn("speed"), 3, "SetValue adds an unknown matrix column");
        ExpectEqual(levels.GetValue(1, "speed").AsInt32(), 7, "the new matrix column keeps the value");
        DataTable texts = DataTable.CreateMatrix(new Array { "sword", "shield" }, new[] { "en", "de" }, Variant.Type.String, "", "", Variant.Type.String);
        ExpectEqual(texts.GetColumnName(0).ToString(), "Key", "the default key column is named Key");
        ExpectEqual(texts.GetColumnType(0), Variant.Type.String, "a String key is the default key type");
        texts.SetValue("shield", "de", "Schild");
        ExpectEqual(texts.GetValue("shield", "de").AsString(), "Schild", "SetValue writes a String key");
        ExpectEqual(texts.GetValue("sword", "de").AsString(), "", "a default String cell is empty");
        // The .tres keeps the key column.
        const string matrixPath = "user://data_tables_matrix_cs.tres";
        ExpectEqual(ResourceSaver.Save(levels, matrixPath), Error.Ok, "a matrix saves as .tres");
        var matrixBack = ResourceLoader.Load<DataTable>(matrixPath, null, ResourceLoader.CacheMode.Ignore);
        ExpectEqual(matrixBack.KeyColumn.ToString(), "Level", "the .tres keeps the key column");
        ExpectEqual(matrixBack.GetValue(3, "hp").AsInt32(), 30, "the .tres matrix keeps its cells");
        DirAccess.RemoveAbsolute(matrixPath);
        // A dictionary of records: the reader names the key column.
        const string keyedPath = "user://data_tables_matrix_cs.json";
        StoreText(keyedPath, "{\"sword\":{\"hp\":1},\"shield\":{\"hp\":2}}");
        var matrixReader = new DataTableReader();
        ExpectEqual(matrixReader.Open(keyedPath), Error.Ok, "the reader opens the matrix");
        ExpectEqual(matrixReader.ReadRow()["Key"].AsString(), "sword", "the key is a cell of the row");
        ExpectEqual(matrixReader.GetKeyColumn().ToString(), "Key", "DataTableReader.GetKeyColumn() names the key column");
        matrixReader.Close();
        DirAccess.RemoveAbsolute(keyedPath);
        var items = new DataTable();
        items.AddColumns(new Dictionary { { "id", (int)Variant.Type.Int }, { "name", (int)Variant.Type.String } });
        items.AddRows(new Array<Dictionary> { new Dictionary { { "id", 1 }, { "name", "Archer" } }, new Dictionary { { "id", 2 }, { "name", "Knight" } } });
        items.KeyColumn = "id";
        ExpectEqual(items.KeyColumn.ToString(), "id", "KeyColumn is stored on the table");
        items.RenameColumn(0, "code");
        ExpectEqual(items.KeyColumn.ToString(), "code", "RenameColumn follows the key column");
        ExpectEqual(items.FindRow(2), 1, "FindRow uses the renamed key");
        ExpectEqual(items.GetValue(2, "name").AsString(), "Knight", "GetValue reads the row of the key");

        // A shared saved schema is copied before the key column is set: the other table keeps the schema as it was.
        var first = new DataTable();
        first.AddColumns(new Dictionary { { "id", (int)Variant.Type.Int }, { "name", (int)Variant.Type.String } });
        DataLayout shared = first.Layout;
        shared.TakeOverPath("res://shared_layout_check.tres");
        var second = new DataTable { Layout = shared };
        first.KeyColumn = "id";
        ExpectEqual(first.KeyColumn.ToString(), "id", "the first table has the key column");
        Expect(first.Layout != shared, "the first table got its own copy of the shared layout");
        ExpectEqual(shared.KeyColumn.ToString(), "", "the shared layout has no key column");
        Expect(second.Layout == shared && second.KeyColumn.ToString() == "", "the second table keeps the shared layout");
    }

    private void TestCreateFromClass()
    {
        DataLayout fromScript = DataLayout.CreateFromClass(GD.Load<Script>("res://scripts/cs/UnitRecord.cs"));
        ExpectEqual(fromScript.Columns.Count, 3, "a script class gives one column per exported property");
        ExpectEqual(fromScript.GetColumn("Hp").ValueType, Variant.Type.Int, "an int property is an int column");
        var typed = new Array<UnitRecord>();
        DataLayout fromArray = DataLayout.CreateFromArray((Godot.Collections.Array)typed);
        ExpectEqual(fromArray.Columns.Count, 3, "an empty typed array gives the columns of its class");
        ExpectEqual(fromArray.GetColumn("Name").ValueType, Variant.Type.String, "the typed array keeps the column types");
        var table = new DataTable { Layout = fromArray };
        table.AddRow(new Dictionary { { "id", 1 }, { "name", "Archer" }, { "hp", 40 } });
        ExpectEqual(table.GetCell(0, 2).AsInt32(), 40, "a table of the class keeps its cells");
        var declared = new DataMapperOptions { NameCase = DataMapperOptions.NameStyle.AsDeclared };
        var units = new Array<UnitRecord> { new UnitRecord { Id = 1, Name = "Archer", Hp = 40 } };
        DataTable asDeclared = DataTable.CreateFromArray((Godot.Collections.Array)units, null, declared);
        Expect(asDeclared.FindColumn("Name") != -1 && asDeclared.FindColumn("Hp") != -1, "NameCase = AsDeclared keeps the declared column names");
        Expect(asDeclared.FindColumn("name") == -1, "NameCase = AsDeclared has no snake_case column");
    }
}
