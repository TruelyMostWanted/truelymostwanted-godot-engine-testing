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
    private const int Rows = 20000;
    private static readonly string[] Names = ["banana", "Apple", "apple", "éclair", "zebra", "common_prefix_b", "common_prefix_a", "common_pre", "Zulu", "mango"];

    private readonly List<int> _states = [];

    protected override async Task RunTests()
    {
        WriteFile();
        await TestOpenAndPages();
        await TestSort();
        await TestFilter();
        await TestReadOnly();
        TestBudget();
        await TestContainer();
        DirAccess.RemoveAbsolute(Path);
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

    private async Task TestReadOnly()
    {
        Expect(!new DataTableView().IsReadOnly(), "a closed view is not read-only");
        DataTableView view = await Open();
        Expect(view.IsReadOnly(), "an open view is read-only");
        ExpectEqual(view.GetRowValues(4)["id"].AsInt32(), 4, "GetRowValues reads a row by its id");
        ExpectEqual(view.Sort(0, DataTable.SortOrder.Descending), Error.Ok, "Sort a read-only view");
        await WaitReady(view);
        ExpectEqual(view.FindViewRow(4), Rows - 5, "FindViewRow finds the row in the sorted view");
        view.Close();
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
