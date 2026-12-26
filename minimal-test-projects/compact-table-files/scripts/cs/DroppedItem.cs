using Godot;

namespace TruelyInteractive.CompactTableFiles;

/// <summary>One record of the drop log. Same as scripts/gd/dropped_item.gd.
/// Without [GlobalClass] of the guide: this project has both languages, and dropped_item.gd owns the global name. The columns are the same: ItemName is stored as item_name.</summary>
public partial class DroppedItem : Resource
{
    [Export] public string ItemName { get; set; }
    [Export] public int Level { get; set; } = 1;
    [Export] public int Price { get; set; }
}
