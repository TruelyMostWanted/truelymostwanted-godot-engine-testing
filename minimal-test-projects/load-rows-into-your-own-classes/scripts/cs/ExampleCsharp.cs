using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.UserClassRowsCsharp;

/// <summary>Minimal example of C# DataTableRows&lt;T&gt;: the snippets of the wiki guide, in order. No GDScript twin: DataTableRows is C# only.</summary>
public partial class ExampleCsharp : Node
{
    public override void _Ready()
    {
        // Save a list of your own class: the rows become a table, the table goes to a CSV file
        var items = new List<Item>();
        items.Add(new Item { Id = 1, Name = "Iron Sword", ItemType = ItemType.Weapon, Rarity = Rarity.Common, BuyPrice = 50 });
        items.Add(new Item { Id = 2, Name = "Elixir", ItemType = ItemType.Potion, Rarity = Rarity.Rare, BuyPrice = 400 });
        DataTable table = DataTableRows.ToTable(items);
        CsvSerializer.SerializeToFile("user://example_items.csv", table);
        // Read the file back as records (plain dictionaries)
        var records = CsvDeserializer.DeserializeFromFile("user://example_items.csv").AsGodotArray();
        GD.Print(records.Count, " ", records[1].AsGodotDictionary()["Name"]);
        // Read the rows of the table as your own class, a page at a time
        using DataTableRows<Item> rows = DataTableRows.Open<Item>(table);
        List<Item> page = rows.ReadPage(1);
        GD.Print(page.Count, " ", rows.Position, " ", rows.IsEof);
        // Find a row by key
        Item elixir = rows.GetByKey(2);
        GD.Print(elixir.Name);
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath("user://example_items.csv"));
        GetTree().Quit();
    }
}
