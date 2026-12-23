using Godot;

namespace TruelyInteractive.TweenTransitions;

/// <summary>Shows the name of a place. The example adds it to the root, so it stays when the scene changes.</summary>
public partial class PlaceName : CanvasLayer
{
    private readonly Label _label = new();

    public static PlaceName Instance { get; private set; }

    public PlaceName()
    {
        Name = "PlaceName";
        Layer = 10;
        _label.SetAnchorsAndOffsetsPreset(preset: Control.LayoutPreset.TopWide);
        _label.OffsetTop = 24;
        _label.HorizontalAlignment = HorizontalAlignment.Center;
        _label.AddThemeFontSizeOverride(name: "font_size", fontSize: 36);
        AddChild(node: _label);
    }

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree() => Instance = null;

    public void ShowName(string place)
    {
        GD.Print("Place: ", place);
        _label.Text = place;
        _label.Show();
        Tween tween = CreateTween();
        tween.TweenInterval(time: 2.0);
        tween.TweenCallback(callback: Callable.From(action: _label.Hide));
        // Without a window there is nothing to play: the example ends here.
        if (DisplayServer.GetName() == "headless")
        {
            SceneTree tree = GetTree();
            tree.CreateTimer(timeSec: 0.5).Timeout += () => tree.Quit();
        }
    }
}
