using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.LargeDataTables;

/// <summary>Full API test of Large Data Tables (DataTableView): every method, property, signal and enum. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Path = "user://large_view.csv";
    /// <summary>Edits and save need a binary .gdtable: a CSV view is read-only by design (DataTableView doc, #879).</summary>
    private const string GdPath = "user://large_view.gdtable";
    private const int Rows = 20000;
    private static readonly string[] Names = ["banana", "Apple", "apple", "éclair", "zebra", "common_prefix_b", "common_prefix_a", "common_pre", "Zulu", "mango"];

    private readonly List<int> _states = [];

    protected override async Task RunTests()
    {
        WriteFile();
        await TestOpenAndPages();
        await TestSort();
        await TestFilter();
        await TestEditsAndSave();
        TestBudget();
        await TestContainer();
        DirAccess.RemoveAbsolute(Path);
        DirAccess.RemoveAbsolute(GdPath);
    }

    private static void WriteFile()
    {
        var text = new StringBuilder("id,name,score\n");
        for (int row = 0; row < Rows; row++)
        {
            string score = row % 7 == 3 ? "" : ((row * 37) % 101).ToString();
            text.Append($"{row},{Names[(row * 3) % Names.Length]},{score}\n");
        }
        using var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        file.StoreString(text.ToString());
    }

    private async Task WaitReady(DataTableView view)
    {
        while (view.IsLoading())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task<DataTableView> Open(string path = Path)
    {
        var view = new DataTableView();
        ExpectEqual(view.Open(path), Error.Ok, "Open starts indexing the file");
        await WaitReady(view);
        return view;
    }

    private async Task TestOpenAndPages()
    {
        var view = new DataTableView();
        ExpectEqual(view.GetState(), DataTableView.State.Closed, "a new view is closed");
        view.StateChanged += state => _states.Add((int)state);
        ExpectEqual(view.Open(Path + ".missing"), Error.FileNotFound, "Open returns FileNotFound");
        ExpectEqual(view.Open(Path), Error.Ok, "Open returns Ok");
        Expect(view.IsLoading() || view.GetState() == DataTableView.State.Ready, "the file is indexed in the background");
        await WaitReady(view);
        ExpectEqual(view.GetState(), DataTableView.State.Ready, "the view is ready after indexing");
        Expect(_states.Contains((int)DataTableView.State.Ready), "StateChanged reports Ready");
        ExpectEqual(view.GetPath(), Path, "GetPath returns the path");
        ExpectEqual(view.GetRowCount(), Rows, "GetRowCount counts the rows of the file");
        ExpectEqual(view.PageSize, DataTableView.DefaultPageSize, "the page size is 1000");
        ExpectEqual(view.GetPageCount(), 20, "GetPageCount");
        DataTable table = view.GetTable();
        ExpectEqual(table.GetRowCount(), 1000, "the table holds one page");
        ExpectEqual(table.GetCell(0, 0).AsInt32(), 0, "the first row is row 0");
        view.Page = 19;
        ExpectEqual(view.Page, 19, "Page is set");
        ExpectEqual(table.GetRowCount(), Rows - 19 * 1000, "the last page holds the rest");
        ExpectEqual(table.GetCell(0, 0).AsInt32(), 19 * 1000, "page 19 starts at row 19000");
        Expect(view.GetTable() == table, "the table is one object for the life of the view");
        ExpectEqual(view.GetRowId(0), 19 * 1000, "GetRowId of a page row");
        ExpectEqual(view.GetRowId(Rows), -1, "GetRowId outside the page is -1");
        view.Page = 99;
        ExpectEqual(view.Page, 19, "Page stays inside the pages");
        view.PageSize = 500;
        ExpectEqual(view.Page, 38, "a new page size keeps the first row of the page");
        view.Close();
        ExpectEqual(view.GetState(), DataTableView.State.Closed, "Close closes the view");
    }

    private static List<int> Ids(DataTableView view)
    {
        var ids = new List<int>();
        for (int page = 0; page < view.GetPageCount(); page++)
        {
            view.Page = page;
            for (int row = 0; row < view.PageSize; row++)
            {
                int id = view.GetRowId(row);
                if (id < 0)
                {
                    break;
                }
                ids.Add(id);
            }
        }
        return ids;
    }

    private async Task TestSort()
    {
        DataTable full = LoadFull(Path);
        DataTableView view = await Open();
        view.PageSize = 400;
        foreach (int column in new[] { 2, 1, 0 })
        {
            foreach (DataTable.SortOrder order in new[] { DataTable.SortOrder.Ascending, DataTable.SortOrder.Descending })
            {
                ExpectEqual(view.Sort(column, order), Error.Ok, "Sort starts a scan");
                await WaitReady(view);
                ExpectEqual(view.GetSortColumn(), column, "GetSortColumn");
                ExpectEqual(view.GetSortOrder(), order, "GetSortOrder");
                Expect(Ids(view).SequenceEqual(full.GetSortedRows(column, order)), $"Sort({column}, {order}) is the order of GetSortedRows");
            }
        }
        ExpectEqual(view.Sort(-1), Error.Ok, "Sort(-1) restores the file order");
        ExpectEqual(view.GetRowId(5), 5, "the file order again");
        view.Close();
    }

    private async Task TestFilter()
    {
        DataTableView view = await Open();
        ExpectEqual(view.Filter("common_prefix_a", 1, true), Error.Ok, "Filter starts a scan");
        await WaitReady(view);
        int expected = 0;
        for (int row = 0; row < Rows; row++)
        {
            if (Names[(row * 3) % Names.Length] == "common_prefix_a")
            {
                expected++;
            }
        }
        ExpectEqual(view.GetRowCount(), expected, "the filter keeps the matching rows");
        ExpectEqual(view.GetFilterText(), "common_prefix_a", "GetFilterText");
        ExpectEqual(view.Filter("COMMON_PREFIX_A", 1, true), Error.Ok, "a case-sensitive filter");
        await WaitReady(view);
        ExpectEqual(view.GetRowCount(), 0, "case-sensitive: no match");
        view.Filter("");
        ExpectEqual(view.GetRowCount(), Rows, "an empty filter shows all rows");
        view.Close();
    }

    private async Task TestEditsAndSave()
    {
        DataTable seed = LoadFull(Path);
        ResourceSaver.Save(seed, GdPath);
        DataTableView view = await Open(GdPath);
        DataTable table = view.GetTable();
        Expect(!view.IsModified(), "a new view has no edits");
        ExpectEqual(view.SetCell(3, 2, 999), Error.Ok, "SetCell edits a cell of the page");
        ExpectEqual(table.GetCell(3, 2).AsInt32(), 999, "the page shows the edit");
        int insertedId = view.InsertRow(2, new Dictionary { { "id", 5000 }, { "name", "inserted" } });
        ExpectEqual(insertedId, Rows, "InsertRow returns the new row id");
        int[] removed = view.RemoveRows([5, 6]);
        ExpectEqual(string.Join(",", removed), "4,5", "RemoveRows returns the row ids");
        ExpectEqual(view.GetRowCount(), Rows - 1, "the view has the edits");
        Expect(view.IsModified(), "IsModified after edits");
        ExpectEqual(view.EraseCell(3, 2), Error.Ok, "EraseCell");
        Expect(!table.HasCell(3, 2), "the cell is absent");
        ExpectEqual(view.SetRowCell(3, 2, 7), Error.Ok, "SetRowCell by row id");
        ExpectEqual(view.GetRowValues(3)["score"].AsInt32(), 7, "GetRowValues has the edits");
        ExpectEqual(view.RestoreRows(removed, new int[] { 5, 6 }), Error.Ok, "RestoreRows brings removed rows back");
        ExpectEqual(view.GetRowCount(), Rows + 1, "the rows are back");
        ExpectEqual(view.FindViewRow(4), 5, "FindViewRow");
        ExpectEqual(view.RestoreRows(removed, new int[] { 5, 6 }), Error.Ok, "RestoreRows of rows that are not removed is accepted");
        ExpectEqual(view.GetRowCount(), Rows + 1, "RestoreRows of rows that are not removed adds no row");
        view.RemoveRows([5, 6]);
        ExpectEqual(view.Save(), Error.Ok, "Save writes the file");
        await WaitReady(view);
        ExpectEqual(view.GetGeneration(), 1, "a save is a new generation");
        Expect(!view.IsModified(), "no edits after the save");
        ExpectEqual(view.GetRowCount(), Rows - 1, "the saved file has the edits");
        ExpectEqual(view.TranslateRowId(Rows, 0), 2, "the inserted row got its place");
        ExpectEqual(view.TranslateRowId(4, 0), -1, "a removed and saved row has no id");
        ExpectEqual(view.TranslateRowId(6, 0), 5, "later rows moved up");
        int row = view.InsertRowAt(view.GetRowCount(), new Dictionary { { "id", 4 } });
        view.RegisterRowAlias(4, 0, row);
        ExpectEqual(view.TranslateRowId(4, 0), row, "an alias finds a revived row");
        view.ClearHistory();
        ExpectEqual(view.TranslateRowId(6, 0), -1, "ClearHistory forgets the remaps");
        DataTable saved = ResourceLoader.Load<DataTable>(GdPath, null, ResourceLoader.CacheMode.Ignore);
        ExpectEqual(saved.GetRowCount(), Rows - 1, "the file on disk has the edits");
        ExpectEqual(saved.GetCell(2, 0).AsInt32(), 5000, "the inserted row is in the file");
        view.Close();
        WriteFile();
    }

    private void TestBudget()
    {
        ExpectEqual(DataTableView.GetMemoryBudget(), 256L * 1024 * 1024, "the default budget is 256 MiB");
        Expect(DataTableView.IsPageable(Path), "CSV is pageable");
        Expect(!DataTableView.IsPageable("user://x.yaml"), "YAML is not pageable");
        ExpectEqual(DataTableView.EstimateTableBytes(Path + ".missing"), -1L, "a missing file has no estimate");
        Expect(DataTableView.EstimateTableBytes(Path) > 0, "EstimateTableBytes of a file");
        Expect(!DataTableView.NeedsView(Path), "a small file is loaded whole");
        ExpectEqual(new DataTableView().Open("user://x.yaml"), Error.FileNotFound, "a missing file");
    }

    private async Task TestContainer()
    {
        ProjectSettings.SetSetting("filesystem/data_tables/memory_budget_mb", 1);
        Expect(DataTableView.NeedsView(Path), "a file above the budget needs a view");
        var box = new DataTableContainer();
        AddChild(box);
        box.LoadTable(Path);
        while (box.IsLoading())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Expect(box.IsPaged(), "LoadTable opens a file above the budget as a view");
        ExpectEqual(box.GetView().GetRowCount(), Rows, "the container holds the view");
        box.QueueFree();
        ProjectSettings.SetSetting("filesystem/data_tables/memory_budget_mb", 256);
    }

    /// <summary>Whole-file load for the comparisons: a DataTableReader reads every row (#879, DataTable.LoadTable is gone).</summary>
    private static DataTable LoadFull(string path)
    {
        var table = new DataTable();
        var reader = new DataTableReader();
        reader.Open(path);
        reader.ReadRows(table, int.MaxValue, 0);
        reader.Close();
        return table;
    }
}
