using Godot;

namespace TruelyInteractive.CommandLineRuns;

/// <summary>Minimal example of Command Line Runs: step 5 of the wiki guide. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        // 5. List all classes
        foreach (Godot.Collections.Dictionary entry in ProjectSettings.GetGlobalClassList())
        {
            GD.Print(entry["class"], " is in ", entry["path"]);
        }
        GetTree().Quit();
    }
}
