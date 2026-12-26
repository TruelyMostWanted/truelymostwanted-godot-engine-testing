// Unlockable.cs
using Godot;

public partial class Unlockable : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string Title { get; set; } = "";
    [Export] public string[] Needs { get; set; } = [];
}
