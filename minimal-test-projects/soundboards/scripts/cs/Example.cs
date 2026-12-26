using Godot;

namespace TruelyInteractive.Soundboards;

/// <summary>
/// Minimal example of Soundboards: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// Steps 1 to 3 are drums.tres and the pads of the scene (keys K, S and R), step 9 is LightPad.cs.
/// </summary>
public partial class Example : PanelContainer
{
    // 1. Name the sounds
    [Export] public SoundBank Bank { get; set; }
    [Export] public Pad Kick { get; set; }

    // 6. Share the settings in a file. drum_look.tres gives both drums one color and MIDI channel 10, which is 9 here.
    private PadConfig _rain = ResourceLoader.Load<PadConfig>(path: "res://soundboards/resources/rain.tres");

    public override void _Ready()
    {
        // 4. Play it with MIDI. Kick is note 36, snare 38, rain 39, light 40.
        if (!OS.HasFeature(tagName: "mobile"))
        {
            OS.OpenMidiInputs();
        }

        // 5. Switch loops on and off
        GetNode<Button>(path: "Board/Silence").Pressed += OnSilencePressed;

        // 6. Share the settings in a file
        GetNode<Button>(path: "Board/Night").Pressed += OnNightStarted;

        BuildBoard();
        PlayWithoutPad();
        MakePadsRound();

        // With a window the board stays open to play on it. Headless it shows each step and quits.
        if (DisplayServer.GetName() != "headless")
        {
            return;
        }
        var rain = GetNode<AudioStreamPad>(path: "Board/Rain");
        var lightPad = GetNode<LightPad>(path: "Board/LightPad");
        GD.Print("Sounds: ", string.Join(separator: ", ", values: Bank.Sounds.Keys));
        rain.Press();
        GD.Print("Rain plays: ", rain.IsPlaying());
        OnSilencePressed();
        GD.Print("Rain plays after silence: ", rain.IsPlaying());
        OnNightStarted();
        GD.Print("Color of the rain at night: ", rain.PadConfig.Color);
        GD.Print("Pads and buttons on the board: ", GetNode(path: "Board").GetChildCount());
        GD.Print("Drum without a pad: ", AudioMixerServer.GetVoiceCount(channel: "sfx"));
        lightPad.Press();
        GD.Print("Light: ", lightPad.Light.Energy);
        GetTree().Quit();
    }

    // 4. Play it with MIDI
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMidi midi && midi.Message == MidiMessage.NoteOn)
        {
            GD.Print($"Note {midi.Pitch}, channel {midi.Channel}");
        }
    }

    // 5. Switch loops on and off
    private void OnSilencePressed()
    {
        GetTree().CallGroup(group: "pads", method: AudioStreamPad.MethodName.Stop);
    }

    // 6. Share the settings in a file
    private void OnNightStarted()
    {
        _rain.Color = Colors.MidnightBlue;
    }

    // 7. Build a board from the bank
    private void BuildBoard()
    {
        foreach (StringName soundName in Bank.Sounds.Keys)
        {
            var pad = new AudioStreamPad
            {
                Text = soundName,
                Color = Color.FromHsv(hue: GD.Randf(), saturation: 0.7f, value: 0.9f),
                SoundBank = Bank,
                SoundNames = [soundName],
                CustomMinimumSize = Kick.CustomMinimumSize,
            };
            pad.AddToGroup(group: "pads"); // The rain of this pad goes on until "Silence".
            GetNode(path: "Board").AddChild(node: pad);
        }
    }

    // 8. Play a sound without a pad. The channel is made here, a game has it in its mixer layout.
    private void PlayWithoutPad()
    {
        AudioMixerServer.AddChannel(channel: new AudioMixerChannel { ChannelName = "sfx" });
        AudioMixerServer.PlayOneShot(channel: "sfx", stream: Bank.Sounds["drum_1"]);
    }

    // 10. Give all pads your own look
    private void MakePadsRound()
    {
        Theme = new Theme();
        Theme.SetStylebox(name: "panel", themeType: "Pad", texture: MakeBox(background: Colors.White));
        Kick.AddThemeStyleboxOverride(name: "pressed", stylebox: MakeBox(background: Colors.Black));
    }

    private static StyleBoxFlat MakeBox(Color background)
    {
        var box = new StyleBoxFlat { BgColor = background, BorderColor = Colors.White };
        box.SetBorderWidthAll(width: 2);
        box.SetCornerRadiusAll(radius: 20);
        box.SetContentMarginAll(offset: 12);
        return box;
    }
}
