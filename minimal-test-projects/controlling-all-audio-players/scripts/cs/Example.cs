using Godot;

namespace TruelyInteractive.ControllingAllAudioPlayers;

/// <summary>Minimal example of Controlling All Audio Players: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node3D
{
    private const string Res = "res://controlling-all-audio-players/resources/";

    /// <summary>4. Keep the music between scenes: forest and cave have this script.</summary>
    private partial class MusicLevel : Node
    {
        public AudioStream Music { get; set; }

        public override void _Ready()
        {
            AudioStreamPlayer player = AudioStreamPlayerServer.GetOrAddGlobalPlayer(name: "Music");
            if (player.Stream != Music)
            {
                player.Bus = "Music";
                player.CrossfadeTo(stream: Music, duration: 2.0f);
            }
        }
    }

    public override async void _Ready()
    {
        // 1. Stop all steps (goblin and orc).
        GD.Print("Steps stopped: ", AudioStreamPlayerServer.Stop(pattern: "Steps", fadeTime: 0.5f));
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
        GD.Print("Still playing: ", AudioStreamPlayerServer.GetPlayingPlayers().Count);

        // 2. Pause one radio.
        GD.Print("Radio paused: ", AudioStreamPlayerServer.Pause(pattern: "/root/Level/House/Radio"));
        GD.Print("Radio resumed: ", AudioStreamPlayerServer.Resume(pattern: "/root/Level/House/Radio"));
        GD.Print("House paused: ", AudioStreamPlayerServer.Pause(pattern: "/root/Level/House/*")); // radio and fridge
        GD.Print("All stopped: ", AudioStreamPlayerServer.Stop(pattern: "*")); // every player, also the music

        // 3. Change anything else.
        foreach (Node player in AudioStreamPlayerServer.FindPlayers(pattern: "Radio*"))
        {
            if (player is AudioStreamPlayer3D radio)
            {
                radio.PitchScale = 0.8f;
            }
        }
        GD.Print("Radio pitch: ", GetNode<AudioStreamPlayer3D>("House/Radio").PitchScale);

        // 4. Keep the music between scenes. Only for this example: it stays in the tree when the scene changes.
        GetTree().CurrentScene = null;
        foreach (string levelName in new[] { "Forest", "Cave", "Forest" })
        {
            var level = new MusicLevel { Name = levelName, Music = GD.Load<AudioStream>(Res + "music.wav") };
            GetTree().ChangeSceneToNode(level);
            await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
            GD.Print(levelName, ", music plays: ", AudioStreamPlayerServer.GetOrAddGlobalPlayer(name: "Music").Playing);
        }

        // 5. Show captions.
        AudioStreamPlayerServer.Singleton.PlayingChanged += OnPlayingChanged;
        AudioStreamPlayerServer.Play(pattern: "/root/Level/Goblin/Steps");
        GD.Print("Caption: ", GetNode<Label>("Captions").Text);
        AudioStreamPlayerServer.Stop(pattern: "Steps");
        GD.Print("Caption after the steps: ", GetNode<Label>("Captions").Text);

        // 6. Let a file decide.
        var commands = new Godot.Collections.Array<AudioCommand>();
        CsvDeserializer.DeserializeFromFileInto(path: Res + "cutscene.csv", target: commands);
        var sounds = new AudioCommands { Commands = commands };
        AudioStreamPlayerServer.Play(pattern: "Steps");
        AudioStreamPlayerServer.Play(pattern: "Radio");
        GD.Print("Whole file: ", AudioStreamPlayerServer.ExecuteCommands(commands: sounds));
        GD.Print("Only the radio: ", AudioStreamPlayerServer.Execute(command: sounds.FindCommand(name: "radio_off")));
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
        GD.Print("Steps at ", GetNode<AudioStreamPlayer3D>("Goblin/Steps").VolumeDb, " dB, radio plays: ", GetNode<AudioStreamPlayer3D>("House/Radio").Playing);

        GetTree().Quit();
    }

    public override void _ExitTree()
    {
        AudioStreamPlayerServer.Singleton.PlayingChanged -= OnPlayingChanged;
    }

    private void OnPlayingChanged(Node player, bool playing)
    {
        if (player.Name == "Steps")
        {
            GetNode<Label>("Captions").Text = playing ? "[steps]" : "";
        }
    }
}
