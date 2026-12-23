using Godot;

namespace TruelyInteractive.ScreenshotOverlays;

/// <summary>8. Let the player decide. Same as scripts/gd/options.gd.</summary>
public partial class OverlayOption : CheckBox
{
    public override void _Ready()
    {
        ButtonPressed = ScreenshotOverlayServer.Enabled;
        Toggled += on => ScreenshotOverlayServer.Enabled = on;
    }
}
