using Godot;

namespace TruelyInteractive.AudioSpeakers;

/// <summary>Minimal example of Audio Speakers: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node3D
{
    // 1. Give the music its own bus. Here with a script, before the speakers of the scene look for it.
    public override void _EnterTree()
    {
        foreach (string busName in new[] { "DJ", "Cinema", "Radio", "Jukebox" })
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(busIdx: AudioServer.BusCount - 1, name: busName);
        }
    }

    public override void _Ready()
    {
        StartMusic();
        PlaceSpeakers();
        OnlyFromSpeakers();
        SetUpCinema();
        GetNode<VideoStreamPlayer>(path: "Film").Play();
        GetNode<AudioStreamPlayer>(path: "Radio").Play();
        SetInside(inside: true);
        AddJukebox(place: new Vector2(x: 400, y: 300));

        GD.Print("Speakers of the club: ", GetNode(path: "Speakers").GetChildCount());
        GD.Print("Output of the bus DJ: ", (int)AudioServer.GetBusOutputMode(busIdx: AudioServer.GetBusIndex(busName: "DJ")));
        GD.Print("Radio inside: ", GetNode<AudioSpeaker>(path: "RadioInside").Enabled, ", outside: ", GetNode<AudioSpeaker3D>(path: "RadioOutside").Enabled);
        // With a window the club stays open to listen to it.
        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
    }

    // 2. Play the songs on this bus
    public void StartMusic()
    {
        var songA = GetNode<AudioStreamPlayer>(path: "SongA");
        var songB = GetNode<AudioStreamPlayer>(path: "SongB");
        songA.Bus = "DJ";
        songB.Bus = "DJ";
        songA.Play();
        songB.Play();
    }

    // 3. Place the speakers
    public void PlaceSpeakers()
    {
        Vector3[] places =
        {
            new Vector3(x: -6, y: 3, z: -4),
            new Vector3(x: 6, y: 3, z: -4),
            new Vector3(x: 0, y: 3, z: 8),
        };
        foreach (Vector3 place in places)
        {
            var speaker = new AudioSpeaker3D
            {
                Bus = "DJ",
                MaxDistance = 40.0f,
                Position = place,
                // 4. Let a box point somewhere
                EmissionAngleEnabled = true,
            };
            GetNode(path: "Speakers").AddChild(node: speaker);
        }
    }

    // 5. Choose how the bus is heard
    public void OnlyFromSpeakers()
    {
        int dj = AudioServer.GetBusIndex(busName: "DJ");
        AudioServer.SetBusOutputMode(busIdx: dj, mode: AudioServer.BusOutputMode.SpeakersOnly);
    }

    // 6. Sound of a film from two boxes
    public void SetUpCinema()
    {
        GetNode<VideoStreamPlayer>(path: "Film").Bus = "Cinema";
        GetNode<AudioSpeaker3D>(path: "BoxLeft").StereoSide = AudioServer.StereoSide.Left;
        GetNode<AudioSpeaker3D>(path: "BoxRight").StereoSide = AudioServer.StereoSide.Right;
    }

    // 7. A car radio
    public void SetInside(bool inside)
    {
        GetNode<AudioSpeaker3D>(path: "RadioOutside").Enabled = !inside;
        GetNode<AudioSpeaker>(path: "RadioInside").Enabled = inside;
    }

    // 8. Speakers in 2D
    public void AddJukebox(Vector2 place)
    {
        AddChild(node: new AudioSpeaker2D { Bus = "Jukebox", MaxDistance = 600.0f, Position = place });
    }
}
