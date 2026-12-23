using Godot;

namespace TruelyInteractive.ScreenshotOverlays;

/// <summary>5. Use a scene of your own: a script of the scene asks for a value. Same as scripts/gd/farm_overlay.gd.</summary>
public partial class FarmOverlay : VBoxContainer
{
    public override void _Ready()
    {
        GetNode<TextureRect>(path: "WebIcon").Visible = ScreenshotOverlayServer.GetValue(name: "os") == "Web";
    }
}
