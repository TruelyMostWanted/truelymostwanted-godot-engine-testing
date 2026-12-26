// Jump.cs
using Godot;

public partial class Jump : Resource
{
    [Export] public string From { get; set; } = "";
    [Export] public string To { get; set; } = "";
    [Export] public float Fuel { get; set; }
}
