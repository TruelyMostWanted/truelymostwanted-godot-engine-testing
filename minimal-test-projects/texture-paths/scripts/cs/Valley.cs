using System.Linq;
using Godot;

namespace TruelyInteractive.TexturePaths;

/// <summary>Minimal example of Texture Paths: the valley of the wiki guide, step 4. Same as scripts/gd/Valley.gd.</summary>
public partial class Valley : Node3D
{
    public override async void _Ready()
    {
        // 4. Lay rails in 3D
        TexturePath3D rails = AddRails(GetNode<Path3D>(path: "Track"));
        if (DisplayServer.GetName() == "headless")
        {
            await ToSignal(source: GetTree().CreateTimer(timeSec: 0.2), signal: SceneTreeTimer.SignalName.Timeout);
            GD.Print("The rails are as long as the valley: ", rails.GetAabb().Size.Z > 15.0f);
            GetTree().Quit();
        }
    }

    public override void _Process(double delta)
    {
        foreach (PathFollow3D wagon in GetNode(path: "Track").GetChildren().OfType<PathFollow3D>())
        {
            wagon.Progress -= 2.0f * (float)delta; // The engine is at the front, on its way to the start of the path.
        }
    }

    public TexturePath3D AddRails(Path3D track)
    {
        var rails = new TexturePath3D();
        rails.Texture = GD.Load<Texture2D>(path: "res://texture-paths/textures/rails.png");
        rails.TilingMode = LineBase3D.TilingModeEnum.ModeTile;
        rails.Width = 2.0f;
        rails.Position = new Vector3(x: 0.0f, y: 0.03f, z: 0.0f);
        track.AddChild(node: rails);
        return rails;
    }
}
