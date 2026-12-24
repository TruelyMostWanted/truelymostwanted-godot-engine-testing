using Godot;

namespace TruelyInteractive.AudioCommandsOnPlayers;

/// <summary>
/// Minimal example of Audio Commands On Players: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// This script is the jukebox, Car.cs is step 4. Step 1 is the scene: the node Jukebox plays resources/radio.tres on the bus "Radio".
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
        start.AddCommand(command: Commands.FindCommand(name: "restart"));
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

    // The bus of step 1, added before the players and speakers of the scene look for it.
    public override void _EnterTree()
    {
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, "Radio");
    }

    public override async void _Ready()
    {
        var song = GetNode<Label>(path: "%Song");
        GetNode<Button>(path: "%Next").Pressed += OnNextPressed;
        GetNode<Button>(path: "%Coin").Pressed += OnCoinInserted;
        GetNode<Button>(path: "%AllRadios").Pressed += OnAllRadiosPressed;
        TrackChanged += (index, _) => song.Text = ((AudioStreamPlaylist)Stream).GetStreamName(index: (int)index);

        // Without a window: one press on each button, a ride in the car, then quit.
        if (DisplayServer.GetName() == "headless")
        {
            OnNextPressed();
            await ToSignal(this, SignalName.TrackChanged);
            GD.Print("The jukebox starts: ", song.Text);
            OnNextPressed();
            await ToSignal(this, SignalName.TrackChanged);
            GD.Print("After Next: ", song.Text);
            OnCoinInserted();
            await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
            GD.Print("After the coin: ", song.Text);
            OnAllRadiosPressed();
            var car = GetNode<Car>(path: "../Car");
            car.EnterCar();
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
            GD.Print($"In the car: outside {car.GetNode<AudioSpeaker3D>(path: "Outside").VolumeDb} dB, inside {car.GetNode<AudioSpeaker>(path: "Inside").VolumeDb} dB");
            GetTree().Quit();
        }
    }
}
