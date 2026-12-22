using Godot;

namespace TruelyInteractive.Durations;

/// <summary>Minimal example of Durations: a chest that opens after 4 hours and a menu for that time, the snippets of the wiki guide in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : VBoxContainer
{
    // 1. Give the chest a duration
    public partial class Chest : Node
    {
        [Export] public Godot.TimeSpan WaitTime { get; set; } = Godot.TimeSpan.FromHours(hours: 4);
    }

    private readonly Chest _chest = new Chest();
    private Godot.TimeSpan _left = Godot.TimeSpan.FromHours(hours: 4);

    public override async void _Ready()
    {
        AddChild(node: _chest);
        GD.Print("Chest: ", _chest.WaitTime);
        var bigChest = new Godot.TimeSpan(days: 0, hours: 1, minutes: 30, seconds: 0, milliseconds: 0);
        GD.Print("Big chest: ", bigChest);

        // 2. Count down and compare: see _Process()
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        GD.Print("The countdown runs: ", _left < Godot.TimeSpan.FromHours(hours: 4));
        var lunch = new Godot.TimeSpan(days: 0, hours: 1, minutes: 10, seconds: 0, milliseconds: 0);  // 01:10:00
        lunch.Minutes = 90;                                // 02:30:00
        lunch.Hours += 1;                                  // 03:30:00
        GD.Print("Lunch: ", lunch);

        // 3. Change the duration of another node
        Godot.TimeSpan waitTime = _chest.WaitTime;
        waitTime.Hours = 4;
        _chest.WaitTime = waitTime;
        _chest.WaitTime -= Godot.TimeSpan.FromMinutes(minutes: 10);
        GD.Print("Chest, 10 minutes less: ", _chest.WaitTime);

        // 4. Show it to the player
        var shown = Godot.TimeSpan.FromMinutes(minutes: 90);
        GD.Print(shown);                                   // 01:30:00
        GD.Print($"{shown.Hours} h {shown.Minutes} min");  // 1 h 30 min
        GD.Print(shown.TotalMinutes);                      // 90
        GD.Print(shown.ToString(format: "hh:mm"));         // 01:30
        GD.Print(new Godot.TimeSpan(days: 0, hours: 0, minutes: 1, seconds: 23, milliseconds: 456).ToString(format: "mm:ss.fff"));  // 01:23.456

        // 5. Save it as text
        string text = _chest.WaitTime.ToString();
        GD.Print("Text: ", text);
        _chest.WaitTime = Godot.TimeSpan.Parse(text: text);

        // 6. Measure a function
        ulong start = Time.GetTicksUsec();
        LoadLevel();
        var took = Godot.TimeSpan.FromMicroseconds(microseconds: (long)(Time.GetTicksUsec() - start));
        GD.Print("Milliseconds: ", took.TotalMilliseconds);

        // 7. Work with .NET in C#
        System.TimeSpan netTime = _chest.WaitTime;
        Godot.TimeSpan godotTime = netTime;
        GD.Print("From .NET: ", godotTime);

        // 8. Let the player set a duration
        var picker = GetNode<TimeSpanPicker>(path: "TimeSpanPicker");
        picker.MinValue = Godot.TimeSpan.FromMinutes(minutes: 1);
        picker.MaxValue = Godot.TimeSpan.FromHours(hours: 8);
        picker.Value = _chest.WaitTime;
        picker.DaysVisible = false;
        picker.SecondsVisible = false;
        picker.MillisecondsVisible = false;
        picker.ValueChanged += (value) => _chest.WaitTime = value;
        picker.FocusFirstField();  // for players with a gamepad
        GD.Print("Picker: ", picker.Value);

        // 9. Save room with a button
        var button = GetNode<TimeSpanPickerButton>(path: "TimeSpanPickerButton");
        button.Value = _chest.WaitTime;
        button.ValueChanged += (value) => _chest.WaitTime = value;
        button.PopupClosed += SaveGame;  // once, not on every step
        GD.Print("Button: ", button.Text);
        button.GetPopup().Popup();  // As a click on the button and one outside.
        button.GetPopup().Hide();

        // 10. Ask in a dialog
        var dialog = GetNode<TimeSpanDialog>(path: "TimeSpanDialog");
        dialog.Value = _chest.WaitTime;
        dialog.ValueSelected += (value) => _chest.WaitTime = value;
        dialog.PopupCentered();
        dialog.GetPicker().Value = Godot.TimeSpan.FromMinutes(minutes: 25);  // As the player.
        dialog.GetOkButton().EmitSignal(signal: BaseButton.SignalName.Pressed);
        GD.Print("Chest after OK: ", _chest.WaitTime);
        GetTree().Quit();
    }

    public override void _Process(double delta)
    {
        if (_left <= new Godot.TimeSpan())
        {
            return;  // The chest is open.
        }
        _left.SubtractSeconds(seconds: delta);
    }

    private static void LoadLevel()
    {
        OS.DelayUsec(usec: 2400);
    }

    private void SaveGame()
    {
        GD.Print("Saved: ", _chest.WaitTime);
    }
}
