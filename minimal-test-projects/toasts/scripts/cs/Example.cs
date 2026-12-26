using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>
/// Minimal example of Toasts: opens the farm of the wiki guide. Each button is a step of the guide, M closes all messages.
/// A window that is higher than wide gets the layout of a phone. There, "Steps" shows the buttons.
/// With a window the farm stays open. Headless it presses the buttons itself and quits. Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Node
{
    private static readonly int[] Carrots = [0, 1, 4, 9, 13, 14, 20, 27, 28, 33];
    private static readonly int[] PhoneCarrots = [0, 3, 6, 12];
    private static readonly Vector2 PhoneSize = new(x: 360, y: 680);
    private const float NotchHeight = 22;  // The places below leave so much room.

    // The places on a phone: anchors and offsets, each left, top, right, bottom. Those of the desktop are in the scene.
    private static readonly Dictionary<string, (Vector4 Anchors, Vector4 Offsets)> PhonePlaces = new()
    {
        ["Ground/Field"] = (new(x: 0.5f, y: 0, z: 0.5f, w: 0), new(x: -157, y: 295, z: 157, w: 478)),
        ["HUD/Coins"] = (new(x: 0, y: 0, z: 0.5f, w: 0), new(x: 10, y: 33, z: -8, w: 80)),
        ["HUD/Storage"] = (new(x: 0.5f, y: 0, z: 1, w: 0), new(x: 8, y: 33, z: -10, w: 80)),
        ["HUD/Toasts"] = (new(x: 0, y: 0, z: 1, w: 0), new(x: 10, y: 90, z: -10, w: 278)),
        ["HUD/FarmToasts"] = (new(x: 0, y: 0, z: 1, w: 0), new(x: 10, y: 90, z: -10, w: 278)),
        ["HUD/Subtitles"] = (new(x: 0, y: 1, z: 1, w: 1), new(x: 10, y: -57, z: -10, w: -10)),
        ["HUD/Left"] = (new(x: 0, y: 0, z: 0.5f, w: 0), new(x: 10, y: 290, z: -4, w: 496)),
        ["HUD/Right"] = (new(x: 0.5f, y: 0, z: 1, w: 0), new(x: 4, y: 290, z: -10, w: 531)),
        ["HUD/SpeakToasts"] = (new(x: 0, y: 0, z: 0, w: 0), new(x: 10, y: 536, z: 250, w: 567)),
        ["HUD/SlowToasts"] = (new(x: 0, y: 0, z: 0, w: 0), new(x: 10, y: 569, z: 250, w: 600)),
    };

    private readonly Dictionary<string, (Vector4 Anchors, Vector4 Offsets)> _desktopPlaces = new();
    private Farm _farm;
    private System.Threading.Thread _thread;

    public override void _Ready()
    {
        _farm = GetNode<Farm>(path: "Farm");
        foreach (string path in PhonePlaces.Keys)
        {
            var control = _farm.GetNode<Control>(path: path);
            var anchors = new Vector4();
            var offsets = new Vector4();
            for (int side = 0; side < 4; side++)
            {
                anchors[side] = control.GetAnchor(side: (Side)side);
                offsets[side] = control.GetOffset(offset: (Side)side);
            }
            _desktopPlaces[path] = (anchors, offsets);
        }
        UpdateLayout();
        GetWindow().Connect(signal: Viewport.SignalName.SizeChanged, callable: Callable.From(UpdateLayout), flags: (uint)ConnectFlags.Deferred);
        if (OS.HasFeature(tagName: "mobile"))
        {
            DisplayServer.ScreenSetOrientation(orientation: DisplayServer.ScreenOrientation.Sensor);
        }
        // 7. Choose what a click does: the button of the game
        InputMap.AddAction(action: "close_messages");
        InputMap.ActionAddEvent(action: "close_messages", @event: new InputEventKey { Keycode = Key.M });
        // 9. Show achievements in the same queue: the popup of the scene has Show As Toast on
        var greenThumb = new Achievement
        {
            Id = "green_thumb",
            DisplayName = "Green Thumb",
            Description = "Harvest 100 plants",
            Icon = GD.Load<Texture2D>(path: "res://toasts/ui/trophy.svg"),
        };
        var achievements = new Godot.Achievements { Id = "farm", Entries = new Godot.Collections.Array<Achievement> { greenThumb } };
        AchievementsServer.AddAchievements(achievements: achievements);
        if (DisplayServer.GetName() == "headless")
        {
            _ = Play();
        }
    }

    public override void _ExitTree() => _thread?.Join();

    // The place of the HUD: between the blocks on the desktop, below them on a phone.
    private void UpdateLayout()
    {
        var window = GetWindow();
        Vector2 windowSize = window.Size;
        bool phone = windowSize.Y > windowSize.X;
        float factor = phone ? Mathf.Min(windowSize.X / PhoneSize.X, windowSize.Y / PhoneSize.Y) : 1;
        window.ContentScaleFactor = factor;
        float notch = 0;
        if (phone && OS.HasFeature(tagName: "mobile"))
        {
            notch = Mathf.Max(DisplayServer.GetDisplaySafeArea().Position.Y / factor - NotchHeight, 0);
        }

        foreach ((string path, (Vector4 anchors, Vector4 offsets)) in phone ? PhonePlaces : _desktopPlaces)
        {
            var control = _farm.GetNode<Control>(path: path);
            Vector4 moved = anchors.Y == 0 ? offsets + new Vector4(x: 0, y: notch, z: 0, w: notch) : offsets;
            for (int side = 0; side < 4; side++)
            {
                control.SetAnchorAndOffset(side: (Side)side, anchor: anchors[side], offset: moved[side], pushOppositeAnchor: true);
            }
        }

        bool steps = !phone || _farm.GetNode<Button>(path: "HUD/Steps").ButtonPressed;
        foreach (string path in new[] { "HUD/Left", "HUD/Right", "HUD/SpeakToasts", "HUD/SlowToasts" })
        {
            _farm.GetNode<Control>(path: path).Visible = steps;
        }
        _farm.GetNode<Control>(path: "Ground/Field").Visible = !phone || !steps;
        _farm.GetNode<Control>(path: "HUD/Steps").Visible = phone;
        _farm.GetNode<Control>(path: "HUD/Storage").Visible = phone;
        _farm.GetNode<Control>(path: "HUD/Map").Visible = !phone;
        _farm.GetNode<Label>(path: "HUD/Coins/Text").Text = phone ? "Coins 340" : "Coins 340\nStorage 92 / 100";
        if (phone)
        {
            PlantField(columns: 5, count: 15, carrots: PhoneCarrots);
        }
        else
        {
            PlantField(columns: 9, count: 36, carrots: Carrots);
        }
    }

    private void PlantField(int columns, int count, int[] carrots)
    {
        var field = _farm.GetNode<GridContainer>(path: "Ground/Field");
        if (field.GetChildCount() == count)
        {
            return;
        }
        foreach (Node plot in field.GetChildren())
        {
            plot.Free();
        }
        field.Columns = columns;
        for (int i = 0; i < count; i++)
        {
            var plot = new ColorRect { Color = new Color("6b5036"), CustomMinimumSize = new Vector2(x: 58, y: 57) };
            field.AddChild(node: plot);
            if (carrots.Contains(value: i))
            {
                plot.AddChild(node: new ColorRect { Color = new Color("5f9a4a"), Position = new Vector2(x: 26, y: 15), Size = new Vector2(x: 6, y: 9) });
                plot.AddChild(node: new TextureRect
                {
                    Texture = GD.Load<Texture2D>(path: "res://toasts/ui/carrot.svg"),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    Position = new Vector2(x: 21, y: 22),
                    Size = new Vector2(x: 16, y: 16),
                });
            }
        }
    }

    private async Task Wait(double seconds)
        => await ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);

    // 5. The download is played: it takes 3 seconds.
    private async void OnDownloadPressed()
    {
        var button = _farm.GetNode<Button>(path: "HUD/Right/Download");
        button.Disabled = true;
        _farm.Call(method: "OnDownloadStarted");
        for (int percent = 0; percent <= 100; percent += 5)
        {
            _farm.Call(method: "OnDownloadProgress", percent);
            await Wait(seconds: 0.15);
        }
        _farm.Call(method: "OnDownloadFinished");
        button.Disabled = false;
    }

    // 8. The list of the farm, in the box of the subtitles
    private void OnOldMessagesPressed()
    {
        _farm.GetNode<Label>(path: "HUD/Subtitles/Text").Text = $"Old messages: {string.Join(", ", _farm.OldMessages.TakeLast(count: 3).Select(toast => toast.Text))}";
    }

    // 12. Without threads, for example in a web export, the level loads on the main thread.
    private void OnLevelPressed()
    {
        if (OS.HasFeature(tagName: "nothreads"))
        {
            _farm.Call(method: "LoadLevel");
            return;
        }
        _thread?.Join();
        _thread = new System.Threading.Thread(() => _farm.Call(method: "LoadLevel"));
        _thread.Start();
    }

    private async Task Play()
    {
        foreach (string path in new[] { "Left/Save", "Left/Harvest", "Left/Harvest", "Left/Greet", "Left/Storage", "Left/Lost", "Left/Back", "Right/Achievement", "Right/Level", "Right/Download" })
        {
            Press(path: path);
        }
        await Wait(seconds: 0.5);
        foreach (ToastMessage toast in ToastServer.GetShownToasts())
        {
            GD.Print("on the screen: ", toast.Title, " ", toast.Text, " x", ToastServer.GetRepeatCount(toast: toast));
        }
        foreach (ToastMessage toast in ToastServer.GetWaitingToasts())
        {
            GD.Print("waits: ", toast.Title, " ", toast.Text);
        }
        foreach ((string layout, Vector2I size) in new[] { ("phone", new Vector2I(x: 360, y: 780)), ("desktop", new Vector2I(x: 1152, y: 648)) })
        {
            GetWindow().Size = size;
            await Wait(seconds: 0.1);
            GD.Print(layout, ": ", _farm.GetNode<Control>(path: "HUD/Toasts").GetRect(), ", ", _farm.GetNode(path: "Ground/Field").GetChildCount(), " plots");
        }
        _farm.GetNode<CheckButton>(path: "HUD/Right/OwnLook").ButtonPressed = true;
        _farm.GetNode<CheckButton>(path: "HUD/Right/Closable").ButtonPressed = false;
        _farm.GetNode<CheckButton>(path: "HUD/SlowToasts").ButtonPressed = true;
        GD.Print("default duration: ", ToastServer.DefaultDuration.TotalSeconds, " s");
        Press(path: "Right/Cutscene");
        GD.Print("held: ", ToastServer.Paused);
        await Wait(seconds: 4.0);
        GD.Print("held: ", ToastServer.Paused);
        Input.ParseInputEvent(@event: new InputEventAction { Action = "close_messages", Pressed = true });
        await Wait(seconds: 0.2);
        Press(path: "Right/OldMessages");
        GD.Print(_farm.GetNode<Label>(path: "HUD/Subtitles/Text").Text);
        GetTree().Quit();
    }

    private void Press(string path) => _farm.GetNode<Button>(path: $"HUD/{path}").EmitSignal(signal: BaseButton.SignalName.Pressed);
}
