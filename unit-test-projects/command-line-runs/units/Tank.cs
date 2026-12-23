using Godot;

namespace TruelyInteractive.CommandLineRuns;

/// <summary>The C# class that the checks look for in the list of global classes.</summary>
[GlobalClass]
public partial class Tank : RefCounted
{
    public int Armor { get; set; } = 5;
}
