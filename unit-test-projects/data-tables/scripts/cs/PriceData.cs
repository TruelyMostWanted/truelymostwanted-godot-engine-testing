using Godot;

namespace TruelyInteractive.DataTables;

/// <summary>A nested resource of ItemEntry: the nested-field checks of DataMapperOptions.selection.</summary>
[GlobalClass]
public partial class PriceData : Resource
{
    [Export] public long Price { get; set; }
    [Export] public string Currency { get; set; } = "";
}
