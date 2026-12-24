using Godot;

namespace TruelyInteractive.AudioCommandsOnPlayers;

/// <summary>
/// Step 4 of the guide Audio Commands On Players: a car radio with one player and two speakers. Click the car to get in and out.
/// Same as scripts/gd/Car.gd.
/// </summary>
public partial class Car : Node3D
{
    private AudioSpeaker3D _outside;
    private AudioSpeaker _inside;

    [Export] public AudioCommands Commands { get; set; }

    // Step 4: fade a speaker.
    public void EnterCar()
    {
        GetNode<AudioSpeaker3D>(path: "Outside").Execute(command: Commands.FindCommand(name: "speaker_down"));
        GetNode<AudioSpeaker>(path: "Inside").Execute(command: Commands.FindCommand(name: "speaker_up"));
    }

    public void LeaveCar()
    {
        GetNode<AudioSpeaker3D>(path: "Outside").Execute(command: Commands.FindCommand(name: "speaker_up"));
        GetNode<AudioSpeaker>(path: "Inside").Execute(command: Commands.FindCommand(name: "speaker_down"));
    }

    public override void _Ready()
    {
        _outside = GetNode<AudioSpeaker3D>(path: "Outside");
        _inside = GetNode<AudioSpeaker>(path: "Inside");
        GetNode<Button>(path: "%Door").Toggled += inside =>
        {
            if (inside)
            {
                EnterCar();
            }
            else
            {
                LeaveCar();
            }
        };
    }

    public override void _Process(double delta)
    {
        GetNode<ProgressBar>(path: "%OutsideBar").Value = _outside.VolumeDb;
        GetNode<ProgressBar>(path: "%InsideBar").Value = _inside.VolumeDb;
        GetNode<Label>(path: "%OutsideValue").Text = $"{Mathf.RoundToInt(_outside.VolumeDb)} dB";
        GetNode<Label>(path: "%InsideValue").Text = $"{Mathf.RoundToInt(_inside.VolumeDb)} dB";
        string caption = "Both speakers fade, the song goes on.";
        if (_inside.VolumeDb == -80.0f)
        {
            caption = "The song comes from the speaker on the roof.";
        }
        else if (_outside.VolumeDb == -80.0f)
        {
            caption = "The song comes from the speaker inside.";
        }
        GetNode<Label>(path: "%Caption").Text = caption;
    }
}
