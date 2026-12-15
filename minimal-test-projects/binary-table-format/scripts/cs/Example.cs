using Godot;
using Godot.Collections;

namespace TruelyInteractive.BinaryTableFormat;

/// <summary>Minimal example of the binary table format (.gdtable): the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        // Save a table as binary and load it back.
        var items = new DataTable();
        items.TableName = "Items";
        items.AddColumn("id", Variant.Type.Int);
        items.AddColumn("name", Variant.Type.String);
        items.AddColumn("hp", Variant.Type.Int);
        items.AddRow(new Dictionary { { "id", 1 }, { "name", "Archer" }, { "hp", 40 } });
        items.AddRow(new Dictionary { { "id", 2 }, { "name", "Knight" } });
        items.AddRow(new Dictionary { { "id", 3 }, { "name", "Mage" }, { "hp", 30 } });
        ResourceSaver.Save(items, "user://items.gdtable");
        DataTable loaded = GD.Load<DataTable>("user://items.gdtable");
        GD.Print("Loaded rows: ", loaded.GetRowCount());

        // A .gdtable file is a DataTable resource: GD.Load and ResourceSaver work too.
        var resource = GD.Load<DataTable>("user://items.gdtable");
        GD.Print("Loaded with GD.Load: ", resource.GetRowCount());
        ResourceSaver.Save(resource, "user://items_copy.gdtable");

        // Stream the rows of a file one by one.
        var reader = new DataTableReader();
        reader.Open("user://items.gdtable");
        while (!reader.IsEof())
        {
            GD.Print(reader.ReadRow());
        }
        reader.Close();

        // Read one row into an object: the properties are named like the columns.
        var item = new BinaryTableItem();
        reader.Open("user://items.gdtable");
        reader.ReadObject(item);
        GD.Print("First item: ", item.id, " ", item.name, " ", item.hp);

        // Jump to row 2 (0-based) and read from there.
        reader.SeekRow(2);
        GD.Print("Row at 2: ", reader.ReadRow());
        reader.Close();

        // Remove the files of this example.
        DirAccess.RemoveAbsolute("user://items.gdtable");
        DirAccess.RemoveAbsolute("user://items_copy.gdtable");
        GetTree().Quit();
    }
}
