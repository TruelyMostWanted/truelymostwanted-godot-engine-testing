using System.Collections.Generic;
using System.Linq;
using Godot;

namespace TruelyInteractive.TexturePaths;

/// <summary>
/// Minimal example of Texture Paths: the factory of the wiki guide, steps 1 to 3. The first box is moved by Belt.cs. The valley (step 4) is Valley.cs.
/// Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Node2D
{
    private readonly Dictionary<PathFollow2D, float> _starts = new();
    private TexturePath2D _band;

    public override void _EnterTree()
    {
        // 1. Draw the belt. Belt.cs needs it in its _Ready().
        _band = AddBand(GetNode<Path2D>(path: "Belt"));
        _band.Name = "Band";
    }

    public override async void _Ready()
    {
        // Run after the band has scrolled, or the boxes are one frame behind.
        ProcessPriority = 1;

        // 2. Let the belt run. Belt.cs moves the first box, this script the other four.
        var belt = GetNode<Belt>(path: "Belt");
        _band.Autoscroll = 64.0f;
        foreach (PathFollow2D box in belt.FindChildren(pattern: "Box?", type: "PathFollow2D", recursive: false).Cast<PathFollow2D>())
        {
            _starts[box] = box.Progress;
        }
        GetNode<CheckButton>(path: "Switch").Toggled += OnSwitchToggled;

        // 3. Make it thinner and change its color: the node Chute/Band has a "Width Curve" and a "Gradient".
        if (DisplayServer.GetName() == "headless")
        {
            await ToSignal(source: GetTree().CreateTimer(timeSec: 0.2), signal: SceneTreeTimer.SignalName.Timeout);
            GD.Print("The band has the points of the path: ", _band.Points.SequenceEqual(belt.Curve.GetBakedPoints()));
            GD.Print("The belt runs: ", _band.ScrollOffset > 0.0);
            GD.Print("The box moves with the belt: ", Mathf.IsEqualApprox(GetNode<PathFollow2D>(path: "Belt/Box").Progress, belt.Start + (float)_band.ScrollOffset));
            GetTree().Quit();
        }
    }

    public override void _Process(double delta)
    {
        foreach (var (box, start) in _starts)
        {
            box.Progress = start + (float)_band.ScrollOffset;
        }
    }

    private void OnSwitchToggled(bool runs)
    {
        _band.Autoscroll = runs ? 64.0 : 0.0;
    }

    public TexturePath2D AddBand(Path2D belt)
    {
        var band = new TexturePath2D();
        band.Texture = GD.Load<Texture2D>(path: "res://texture-paths/textures/belt.png");
        band.TextureMode = Line2D.LineTextureMode.Tile;
        band.Width = 64.0f;
        belt.AddChild(node: band);
        return band;
    }
}
