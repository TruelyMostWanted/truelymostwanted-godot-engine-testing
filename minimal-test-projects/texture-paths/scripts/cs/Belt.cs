using Godot;

namespace TruelyInteractive.TexturePaths;

/// <summary>The code of step 2 of the wiki guide: a box that moves with the belt.</summary>
public partial class Belt : Path2D
{
    [Export] public float Start { get; set; } = 120.0f;

    private TexturePath2D _band;
    private PathFollow2D _box;

    public override void _Ready()
    {
        _band = GetNode<TexturePath2D>(path: "Band");
        _box = GetNode<PathFollow2D>(path: "Box");
        // Run after the band has scrolled, or the box is one frame behind.
        ProcessPriority = 1;
    }

    public override void _Process(double delta)
    {
        _box.Progress = Start + (float)_band.ScrollOffset;
    }
}
