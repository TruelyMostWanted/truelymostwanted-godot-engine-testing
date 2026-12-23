using Godot;

namespace TruelyInteractive.UserDataFolder;

/// <summary>Minimal example of User Data Folder: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        // Write a save game
        int count = 0;
        if (FileAccess.FileExists(path: "user://save.txt"))
            count = FileAccess.GetFileAsString(path: "user://save.txt").ToInt();
        count++;
        using FileAccess file = FileAccess.Open(path: "user://save.txt", flags: FileAccess.ModeFlags.Write);
        file.StoreString(@string: count.ToString());
        GD.Print($"Start number {count} in {OS.GetUserDataDir()}");
        GetTree().Quit();
    }
}
