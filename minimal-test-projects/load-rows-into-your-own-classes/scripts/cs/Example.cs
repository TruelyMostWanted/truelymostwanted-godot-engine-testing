using Godot;
using Godot.Collections;

namespace TruelyInteractive.UserClassRows;

/// <summary>Example of typed rows: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        using (var file = FileAccess.Open("user://items_cs.csv", FileAccess.ModeFlags.Write))
        {
            file.StoreString("Id,ItemName,ItemType,Rarity,Weight\n1,Sword,WEAPON,common,2.5\n2,Plate,Armor,Rare,9.0\n");
        }
        var items = new Array<ShopItemCs>();
        Error error = CsvDeserializer.DeserializeFromFileInto("user://items_cs.csv", items);
        GD.Print("Loaded ", items.Count, " items, error ", error);
        foreach (ShopItemCs item in items)
        {
            GD.Print(item.Id, " ", item.ItemName, " ", item.ItemType);
        }
        DataResult validation = DataTable.CreateFromArray((Godot.Collections.Array)items).Validate();
        GD.Print("Issues: ", validation.GetWarnings().Length);
        var index = DataTableArrayIndex.Create((Godot.Collections.Array)items, "Id");
        var plate = (ShopItemCs)index.GetByKey(2);
        GD.Print("Item 2: ", plate.ItemName);
        JsonSerializer.SerializeToFile("user://items_cs_saved.json", items);
        DirAccess.RemoveAbsolute("user://items_cs.csv");
        DirAccess.RemoveAbsolute("user://items_cs_saved.json");
        GetTree().Quit();
    }
}
