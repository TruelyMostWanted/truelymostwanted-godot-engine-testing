using Godot;

namespace TruelyInteractive.EventBoards;

/// <summary>
/// Minimal example of Event Boards: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// This one script is the spawner, the roar and the encounter of the guide. Steps 2 to 5 are settings of the pads in the scene.
/// With a window the board stays open: F1 to F4, the MIDI notes 36 to 39, mouse and fingers press the pads.
/// </summary>
public partial class Example : PanelContainer
{
    [Export] public NamedEvents Dragon { get; set; }
    [Export] public EventPad DragonPad { get; set; }
    [Export] public EventPad Storm { get; set; }

    public override void _Ready()
    {
        // Step 1: let somebody listen.
        var listener = Callable.From<GodotObject, StringName, int>(action: OnDragonAppears);
        EventServer.AddListener(@event: "dragon/appears", listener: listener);
        EventServer.AddListener(@event: "message/shown", listener: Callable.From<GodotObject, StringName, string>(action: OnMessageShown));

        // The listeners of the pads in the steps 3 and 4.
        EventServer.AddListener(@event: "storm/started", listener: Callable.From<GodotObject, StringName, Variant>(action: OnStormStarted));
        EventServer.AddListener(@event: "storm/ended", listener: Callable.From<GodotObject, StringName, Variant>(action: OnStormEnded));
        EventServer.AddListener(@event: "music/changed", listener: Callable.From<GodotObject, StringName, string>(action: OnMusicChanged));

        // Step 5: pads hear MIDI after the game has opened it, as in the guide Soundboards.
        bool isHeadless = DisplayServer.GetName() == "headless";
        if (!isHeadless)
        {
            OS.OpenMidiInputs();
        }

        // Step 6: the roar asks which pad it was, another listener hears only one pad.
        EventServer.AddListener(@event: "dragon/appears", listener: Callable.From<GodotObject, StringName, int>(action: Roar));
        EventServer.AddListener(@event: "dragon/appears", listener: Callable.From<GodotObject, StringName, int>(action: OnDragonPadPressed), sender: DragonPad);

        // Step 7: send the same events without a pad.
        var timer = GetNode<Timer>(path: "Timer");
        timer.Timeout += () => Dragon.Emit();

        // Step 8: press and switch from a script. With a window the board starts as in the guide.
        if (isHeadless)
        {
            timer.EmitSignal(signal: Timer.SignalName.Timeout);
            LoadStorm(isOn: true);
            GD.Print($"Storm is lit: {Storm.ButtonPressed}");
            foreach (Node child in GetNode<GridContainer>(path: "Board").GetChildren())
            {
                ((EventPad)child).Press();
            }
            GetTree().Quit();
        }
    }

    // Step 1
    private void OnDragonAppears(GodotObject sender, StringName eventName, int payload)
    {
        for (int i = 0; i < payload; i++)
        {
            GD.Print($"Dragon {i + 1} appears");
        }
    }

    private void OnMessageShown(GodotObject sender, StringName eventName, string payload)
    {
        GD.Print($"Message: {payload}");
    }

    // Step 3
    private void OnStormStarted(GodotObject sender, StringName eventName, Variant payload)
    {
        GD.Print("The storm starts");
    }

    private void OnStormEnded(GodotObject sender, StringName eventName, Variant payload)
    {
        GD.Print("The storm ends");
    }

    // Step 4
    private void OnMusicChanged(GodotObject sender, StringName eventName, string payload)
    {
        GD.Print($"Music: {payload}");
    }

    // Step 6
    private void Roar(GodotObject sender, StringName eventName, int payload)
    {
        float volume = sender is Pad pad ? pad.GetPressVelocity() : 1.0f;
        GD.Print($"Roar with volume {volume}");
    }

    private void OnDragonPadPressed(GodotObject sender, StringName eventName, int payload)
    {
        GD.Print("It was the pad Dragon");
    }

    // Step 8
    public void LoadStorm(bool isOn)
    {
        Storm.SetPressedNoSignal(pressed: isOn);
    }
}
