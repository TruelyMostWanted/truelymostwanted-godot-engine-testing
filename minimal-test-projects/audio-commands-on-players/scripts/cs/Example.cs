using Godot;

namespace TruelyInteractive.AudioCommandsOnPlayers;

/// <summary>
/// Minimal example of Audio Commands On Players: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// This script is the jukebox, Car.cs is steps 4 and 6. Step 1 is the scene: the node Jukebox plays resources/radio.tres on the bus "Radio".
/// With a window the example stays open.
/// </summary>
public partial class Example : AudioStreamPlayer3D
{
    // Step 2: run a command on the player.
    [Export] public AudioCommands Commands { get; set; }

    public void OnNextPressed()
    {
        Error error = Execute(command: Commands.FindCommand(name: "next"));
        if (error != Error.Ok)
        {
            GD.PushWarning($"next failed: {error}");
        }
    }

    // Step 3: move the playlist.
    public void OnCoinInserted()
    {
        var start = new AudioCommands();
        start.AddCommand(command: Commands.FindCommand(name: "loud"));
        start.AddCommand(command: Commands.FindCommand(name: "next"));
        ExecuteCommands(commands: start);
    }

    // Step 5: reach all radios at once.
    public void OnAllRadiosPressed()
    {
        AudioCommand next = Commands.FindCommand(name: "next");
        next.Channel = "Radio*";
        AudioStreamPlayerServer.Execute(command: next);
    }

    // The buses of the settings menu with their first volume, "Radio" of step 1 among them. They stand before the players, speakers and sliders look for them.
    public override void _EnterTree()
    {
        (string Name, float Volume)[] buses = [("Master", 0.8f), ("Music", 0.6f), ("Radio", Mathf.DbToLinear(-3.0f)), ("Effects", 0.9f)];
        foreach ((string name, float volume) in buses)
        {
            if (AudioServer.GetBusIndex(busName: name) == -1)
            {
                AudioServer.AddBus();
                AudioServer.SetBusName(busIdx: AudioServer.BusCount - 1, name: name);
            }
            AudioServer.SetBusVolumeLinear(busIdx: AudioServer.GetBusIndex(busName: name), volumeLinear: volume);
        }
    }

    public override async void _Ready()
    {
        var song = GetNode<Label>(path: "%Song");
        GetNode<Button>(path: "%Next").Pressed += OnNextPressed;
        GetNode<Button>(path: "%Coin").Pressed += OnCoinInserted;
        GetNode<Button>(path: "%AllRadios").Pressed += OnAllRadiosPressed;
        TrackChanged += (index, _) => song.Text = ((AudioStreamPlaylist)Stream).GetStreamName(index: (int)index);

        // Without a window: one press on each button, a ride in the car, another station, then quit.
        if (DisplayServer.GetName() == "headless")
        {
            OnNextPressed();
            await ToSignal(this, SignalName.TrackChanged);
            GD.Print("The jukebox starts: ", song.Text);
            OnNextPressed();
            await ToSignal(this, SignalName.TrackChanged);
            GD.Print("After Next: ", song.Text);
            OnCoinInserted();
            await ToSignal(GetTree().CreateTimer(0.7), SceneTreeTimer.SignalName.Timeout);
            GD.Print($"After the coin: {song.Text} at {VolumeDb} dB");
            OnAllRadiosPressed();
            var car = GetNode<Car>(path: "../Car");
            car.EnterCar();
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
            GD.Print($"In the car: outside {car.GetNode<AudioSpeaker3D>(path: "Outside").VolumeDb} dB, inside {car.GetNode<AudioSpeaker>(path: "Inside").VolumeDb} dB");
            car.OnRockPressed();
            await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
            GD.Print("The station of the car: ", car.GetNode<AudioStreamPlayer3D>(path: "Radio").Stream.ResourcePath.GetFile());
            GetTree().Quit();
        }
    }
}
