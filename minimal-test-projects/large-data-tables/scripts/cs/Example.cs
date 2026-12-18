using System.Text;
using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.LargeDataTables;

/// <summary>Minimal example of Large Data Tables: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    private const string Path = "user://large_items.csv";

    public override async void _Ready()
    {
        // A CSV with 50,000 rows.
        var text = new StringBuilder("id,name,price\n");
        for (int row = 0; row < 50000; row++)
        {
            text.Append($"{row},Item {row},{(row * 37) % 1000}\n");
        }
        using (var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write))
        {
            file.StoreString(text.ToString());
        }

        // Open the file as a view: it indexes in the background.
        var view = new DataTableView();
        view.Open(Path);
        await WaitReady(view);
        GD.Print("Rows: ", view.GetRowCount());

        // The table holds one page.
        var grid = new DataTableGrid();
        AddChild(grid);
        grid.Table = view.GetTable();
        view.Page = 3;
        GD.Print("First row of page 3: ", view.GetTable().GetCell(0, 0));

        // Sort and filter scan the whole file.
        view.Sort(2, DataTable.SortOrder.Descending);
        await WaitReady(view);
        GD.Print("Highest price: ", view.GetTable().GetCell(0, 2));
        view.Filter("Item 4999");
        await WaitReady(view);
        GD.Print("Matches: ", view.GetRowCount());

        // Edit and save: a CSV view is read-only, so the rows go to a binary .gdtable and that view is edited.
        view.Close();
        var full = new DataTable();
        var reader = new DataTableReader();
        reader.Open(Path);
        reader.ReadRows(full, int.MaxValue, 0);
        reader.Close();
        const string binary = "user://large_items.gdtable";
        ResourceSaver.Save(full, binary);
        var editable = new DataTableView();
        editable.Open(binary);
        await WaitReady(editable);
        editable.SetCell(0, 2, 1);
        editable.Save();
        editable.Close();

        // Leave no file behind.
        DirAccess.RemoveAbsolute(Path);
        DirAccess.RemoveAbsolute(binary);
        GetTree().Quit();
    }

    private async Task WaitReady(DataTableView view)
    {
        while (view.IsLoading())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
