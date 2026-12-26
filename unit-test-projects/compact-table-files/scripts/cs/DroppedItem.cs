using Godot;

namespace TruelyInteractive.CompactTableFiles;

/// <summary>One record of the item log: 9 fields, the ones of the measurements in #917. Same as scripts/gd/DroppedItem.gd.
/// Without [GlobalClass]: DroppedItem.gd owns the global name in this project. The columns are the same, ItemName is stored as item_name.</summary>
public partial class DroppedItem : Resource
{
    [Export] public long Id { get; set; }
    [Export] public string ItemName { get; set; } = "";
    [Export] public long Price { get; set; }
    [Export] public long Count { get; set; } = 1;
    [Export] public bool Active { get; set; }
    [Export] public string Category { get; set; } = "";
    [Export] public double Weight { get; set; }
    [Export] public string Description { get; set; } = "";
    [Export] public long Level { get; set; } = 1;
}
