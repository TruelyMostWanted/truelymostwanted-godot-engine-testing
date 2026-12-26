using System;
using Godot;

namespace TruelyInteractive.ColorTokens;

/// <summary>The settings of the game, with the look that the player chose. A game lists this script in
/// Project Settings > Settings > General > Custom Servers, here Example.cs registers it.</summary>
public partial class GameSettings : SettingsServer
{
    private const int LookHighContrast = 3;

    public override StringName _GetDomain() => "game";

    public override Resource _CreateSettings() => new GameSettingsResource();

    public override void _Apply(Resource settings, string[] names)
    {
        if (Array.IndexOf(array: names, value: "Look") < 0)
        {
            return;
        }
        int look = ((GameSettingsResource)settings).Look;
        if (look == LookHighContrast)
        {
            // For this run only: the accessibility settings of the player stay as they are.
            AccessibilitySettingsServer.Singleton.SetSessionOverride(name: "color_scheme", value: (int)AccessibilitySettingsServer.ColorScheme.HighContrastDark);
            return;
        }
        AccessibilitySettingsServer.Singleton.ClearSessionOverride(name: "color_scheme");
        ColorTokenServer.Mode = (ColorTokenServer.ModeEnum)look;
    }
}
