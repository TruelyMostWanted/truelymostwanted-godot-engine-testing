using Godot;

namespace TruelyInteractive.DataTables;

/// <summary>An item with a Color property and a nested resource: the checks of DataMapperOptions.selection.</summary>
[GlobalClass]
public partial class ItemEntry : Resource
{
    [Export] public string Name { get; set; } = "";
    [Export] public Color Tint { get; set; } = Colors.White;
    [Export] public long Count { get; set; }
    [Export] public PriceData Data { get; set; } = new PriceData();
}
