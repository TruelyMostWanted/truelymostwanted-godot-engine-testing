using Godot;

namespace TruelyInteractive.ScreenshotOverlays;

/// <summary>A scene for the overlay with a script that asks for the values itself.</summary>
public partial class ValueLabel : Label
{
    public override void _Ready()
    {
        Text = $"{ScreenshotOverlayServer.GetValue(name: "Level")}, {ScreenshotOverlayServer.GetValue(name: "project")}";
    }
}
