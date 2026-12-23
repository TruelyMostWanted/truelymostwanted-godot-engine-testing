using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.ScreenshotOverlays;

/// <summary>Minimal example of Screenshot Overlays: the farm of the wiki guide. F12 saves a picture with the bar of the farm,
/// P a clean one, R opens the bug form, O the options. Without a window it takes one picture and quits. Same as scripts/gd/village.gd.</summary>
public partial class Village : Node2D
{
    private static readonly Dictionary<string, Key> Keys = new()
    {
        ["screenshot"] = Key.F12,
        ["photo_mode"] = Key.P,
        ["report_problem"] = Key.R,
        ["show_options"] = Key.O,
    };

    private int _worldSeed = 48151623;

    // Only for this example: all examples share one project, so the settings of the guide are made here, before the options are ready.
    public override void _EnterTree()
    {
        foreach ((string action, Key key) in Keys)
        {
            InputMap.AddAction(action: action);
            InputMap.ActionAddEvent(action: action, @event: new InputEventKey { Keycode = key });
        }
        ProjectSettings.SetSetting(name: "application/config/version", value: "1.4.2");
        ScreenshotOverlayServer.Enabled = true;
        ScreenshotServer.ScreenshotSaved += OnScreenshotSaved;
    }

    public override void _Ready()
    {
        // 3. Add level and seed
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        ScreenshotOverlayServer.LineSet(name: "Seed", value: _worldSeed);
        // 4. Ask for a value that always changes
        ScreenshotOverlayServer.LineSet(name: "Position", value: Callable.From(func: GetPlayerPosition));
        if (DisplayServer.GetName() == "headless")
        {
            TakePictureWithoutWindow();
            return;
        }
        // 5. Use a scene of your own
        ScreenshotOverlayServer.Scene = GD.Load<PackedScene>(path: "res://screenshot-overlays/ui/overlay_farm_cs.tscn");
    }

    public override void _ExitTree()
    {
        ScreenshotOverlayServer.LineRemove(name: "Level");
        ScreenshotOverlayServer.LineRemove(name: "Seed");
        // Only for this example: the next one starts without an overlay.
        ScreenshotOverlayServer.LineRemove(name: "Position");
        ScreenshotOverlayServer.Scene = null;
        ScreenshotOverlayServer.Enabled = false;
        ScreenshotServer.ScreenshotSaved -= OnScreenshotSaved;
        ProjectSettings.SetSetting(name: "application/config/version", value: "");
        foreach (string action in Keys.Keys)
        {
            InputMap.EraseAction(action: action);
        }
    }

    // 1. Switch it on
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(action: "screenshot"))
        {
            ScreenshotServer.TakeScreenshot();
        }
        else if (@event.IsActionPressed(action: "photo_mode"))
        {
            TakePhoto();
        }
        else if (@event.IsActionPressed(action: "report_problem"))
        {
            GetNode<ReportForm>(path: "Ui/ReportForm").Open();
        }
        else if (@event.IsActionPressed(action: "show_options"))
        {
            Control options = GetNode<Control>(path: "Ui/Options");
            options.Visible = !options.Visible;
        }
    }

    private Vector2 GetPlayerPosition()
    {
        return GetNode<Node2D>(path: "Player").GlobalPosition.Round();
    }

    // 6. Save a clean picture
    public void TakePhoto()
    {
        Image image = ScreenshotServer.CaptureViewport();
        ScreenshotServer.SaveScreenshot(image: image);
    }

    // Only for this example: there is nothing to capture, so the box is drawn on a picture of its own.
    private void TakePictureWithoutWindow()
    {
        Image image = Image.CreateEmpty(width: 1280, height: 720, useMipmaps: false, format: Image.Format.Rgb8);
        image.Fill(color: Colors.DarkOliveGreen);
        ScreenshotOverlayServer.DrawOverlay(image: image);
        ScreenshotServer.SaveScreenshot(image: image);
        GD.Print(ScreenshotOverlayServer.MakeOverlayText());
        GetTree().Quit();
    }

    private void OnScreenshotSaved(string path, Image image)
    {
        GD.Print("Saved ", ProjectSettings.GlobalizePath(path: path));
    }
}
