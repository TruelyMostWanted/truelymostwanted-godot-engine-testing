using Godot;

namespace TruelyInteractive.BackgroundDataFiles;

/// <summary>The item of the guide Background-Data-Files. No [GlobalClass] here: the project has a GDScript class of this name.</summary>
public partial class Item : Resource
{
    [Export] public int Id { get; set; }
    [Export] public string Name { get; set; } = "";
    [Export] public int Price { get; set; }
}
