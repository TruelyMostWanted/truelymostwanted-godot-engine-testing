using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>
/// Minimal example of Toasts: opens the farm of the wiki guide. Each button is a step of the guide, M closes all messages.
/// With a window the farm stays open. Headless it presses the buttons itself and quits. Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Node
{
    private static readonly int[] Carrots = [0, 1, 4, 9, 13, 14, 20, 27, 28, 33];

    private Farm _farm;
    private System.Threading.Thread _thread;

    public override void _Ready()
    {
        _farm = GetNode<Farm>(path: "Farm");
        PlantField();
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
        var achievements = new Achievements { Id = "farm", Entries = new Godot.Collections.Array<Achievement> { greenThumb } };
        AchievementsServer.AddAchievements(achievements: achievements);
        if (DisplayServer.GetName() == "headless")
        {
            _ = Play();
        }
    }

    public override void _ExitTree() => _thread?.Join();

    private void PlantField()
    {
        var field = _farm.GetNode<GridContainer>(path: "Ground/Field");
        for (int i = 0; i < 36; i++)
        {
            var plot = new ColorRect { Color = new Color("6b5036"), CustomMinimumSize = new Vector2(x: 58, y: 57) };
            field.AddChild(node: plot);
            if (Carrots.Contains(value: i))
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
        _farm.GetNode<CheckButton>(path: "HUD/Right/OwnLook").ButtonPressed = true;
        _farm.GetNode<CheckButton>(path: "HUD/Right/Closable").ButtonPressed = false;
        _farm.GetNode<CheckButton>(path: "SlowToasts").ButtonPressed = true;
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
