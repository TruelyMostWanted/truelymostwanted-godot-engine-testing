using Godot;

namespace TruelyInteractive.ActionBoards;

/// <summary>
/// Minimal example of Action Boards: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// This one script is the arena, the board and the bell of the guide. Steps 2 to 5 are settings of the pads in the scene.
/// With a window the board stays open: F1 to F5, the MIDI notes 36 to 40, mouse and fingers press the pads.
/// </summary>
public partial class Example : PanelContainer
{
    [Export] public Godot.Collections.Dictionary<string, NamedCalls> Actions { get; set; } = new();
    [Export] public CallablePad NextWave { get; set; }
    [Export] public CallablePad Fog { get; set; }

    public override void _Ready()
    {
        // Step 1: give your functions a name.
        CallableServer.RegisterCallable(name: "arena/heal_all", callable: Callable.From(action: HealAll));
        CallableServer.RegisterCallable(name: "arena/start_wave", callable: Callable.From<int>(action: StartWave));

        // The functions of the pads in the steps 3 and 4, and of the pad with the gold.
        CallableServer.RegisterCallable(name: "shop/add_gold", callable: Callable.From<int>(action: AddGold));
        CallableServer.RegisterCallable(name: "weather/set_fog", callable: Callable.From<bool>(action: SetFog));
        CallableServer.RegisterCallable(name: "weather/set", callable: Callable.From<string>(action: SetWeather));

        // Step 5: pads hear MIDI after the game has opened it, as in the guide Soundboards.
        bool isHeadless = DisplayServer.GetName() == "headless";
        if (!isHeadless)
        {
            OS.OpenMidiInputs();
        }

        // Step 6: this function also gets the pad. It has its own name here, so that "Next wave" stays as in step 1.
        CallableServer.RegisterCallable(name: "arena/start_big_wave", callable: Callable.From<int, GodotObject>(action: StartBigWave));

        // Step 7: build a board in a script, one pad per file.
        var board = GetNode<GridContainer>(path: "Board");
        foreach ((string title, NamedCalls calls) in Actions)
        {
            board.AddChild(node: new CallablePad
            {
                Text = title,
                Color = Color.FromHsv(hue: GD.Randf(), saturation: 0.7f, value: 0.9f),
                Calls = calls,
            });
        }

        // Step 8: press and switch from a script. With a window the board starts as in the guide.
        if (isHeadless)
        {
            OnBellRang();
            LoadFog(isOn: true);
            GD.Print($"Fog is lit: {Fog.ButtonPressed}");
            foreach (Node child in board.GetChildren())
            {
                ((CallablePad)child).Press();
            }
            GetTree().Quit();
        }
    }

    // Step 1
    private void HealAll()
    {
        GetTree().CallGroup(group: "players", method: "heal");
    }

    private void StartWave(int enemies)
    {
        GD.Print($"Wave with {enemies} enemies");
    }

    private void AddGold(int amount)
    {
        GD.Print($"Gold: {amount}");
    }

    // Step 3
    private void SetFog(bool isOn)
    {
        GD.Print($"Fog: {isOn}");
    }

    // Step 4
    private void SetWeather(string weather)
    {
        GD.Print($"Weather: {weather}");
    }

    // Step 6
    private void StartBigWave(int enemies, GodotObject source)
    {
        if (source is Pad pad)
        {
            enemies = Mathf.CeilToInt(s: enemies * pad.GetPressVelocity());
        }
        GD.Print($"Wave with {enemies} enemies");
    }

    // Step 8
    private void OnBellRang()
    {
        NextWave.Press();
    }

    public void LoadFog(bool isOn)
    {
        Fog.SetPressedNoSignal(pressed: isOn);
    }
}
