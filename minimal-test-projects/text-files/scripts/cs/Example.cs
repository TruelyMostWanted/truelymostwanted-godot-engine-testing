using Godot;

namespace TruelyInteractive.TextFilesFormat;

/// <summary>Minimal example of Text Files: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        var log = new TextFile();
        log.SetText("started\n");
        GD.Print("save: ", log.Save("user://run.log"));
        // A .cfg loads as a TextFile; ConfigFile reads its values.
        var cfg = new ConfigFile();
        GD.Print("parse: ", cfg.Parse("volume=0.8\n[audio]\nmuted=false\n"));
        GD.Print("muted: ", cfg.GetValue("audio", "muted"));
        DirAccess.RemoveAbsolute("user://run.log");
        GetTree().Quit();
    }
}
