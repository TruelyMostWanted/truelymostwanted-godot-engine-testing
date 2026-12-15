using Godot;

namespace TruelyInteractive.AudioCommandsGuide;

/// <summary>Minimal example of Audio Commands: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    private const string Res = "res://audio-commands/resources/";

    private static AudioCommand Command(string commandName, string channel, AudioCommand.CommandEnum command, string path, float fadeTime)
    {
        return new AudioCommand
        {
            CommandName = commandName,
            Channel = channel,
            Command = command,
            StreamPath = path,
            FadeTime = fadeTime,
        };
    }

    public override void _Ready()
    {
        // Setup: the mixer channels the snippets use.
        AudioMixerServer.ApplyLayout(GD.Load<AudioMixerLayout>(Res + "mixer_layout.tres"));

        // Run a command.
        var birds = new AudioCommand
        {
            Channel = "ambience",
            Command = AudioCommand.CommandEnum.FadeIn,
            StreamPath = Res + "tone.tres",
            FadeTime = 3.0f,
            LoopMode = AudioCommand.LoopModeEnum.On,
        };
        Error err = AudioMixerServer.Execute(birds);
        if (err != Error.Ok)
        {
            GD.Print("Audio command failed: ", err);
        }
        GD.Print("Ambience playing: ", AudioMixerServer.IsPlaying("ambience"));

        // Build a soundboard in code (no text file: the CSV load is gone).
        var board = new AudioCommands();
        board.AddCommand(Command("horn", "pad_1", AudioCommand.CommandEnum.Toggle, Res + "tone.tres", 0.0f));
        board.AddCommand(Command("drums", "pad_2", AudioCommand.CommandEnum.Toggle, Res + "tone.tres", 0.5f));
        board.AddCommand(Command("applause", "pad_3", AudioCommand.CommandEnum.Toggle, Res + "tone.tres", 1.0f));
        AudioMixerServer.RegisterCommands(board);
        foreach (AudioCommand command in board.Commands)
        {
            StringName padName = command.CommandName;
            var button = new Button { Text = padName };
            button.Pressed += () => AudioMixerServer.ExecuteNamed(padName);
            GetNode("Pads").AddChild(button);
        }
        GD.Print("Pads: ", GetNode("Pads").GetChildCount());

        // Start the ambience of a level.
        var forest = new AudioCommands();
        AudioCommand music = Command("forest", "music", AudioCommand.CommandEnum.FadeIn, Res + "tone.tres", 3.0f);
        music.Group = "forest";
        forest.AddCommand(music);
        AudioMixerServer.RegisterCommands(forest);
        AudioMixerServer.ExecuteGroup("forest");
        GD.Print("Music playing: ", AudioMixerServer.IsPlaying("music"));
        // When the level ends:
        AudioMixerServer.UnregisterCommands(forest);

        // Let a mod replace a sound.
        AudioCommands baseGame = board;
        var mod = new AudioCommands();
        mod.AddCommand(Command("horn", "pad_1", AudioCommand.CommandEnum.Toggle, Res + "mod_horn.tres", 0.0f));
        AudioMixerServer.RegisterCommands(baseGame);
        AudioMixerServer.RegisterCommands(mod);
        AudioMixerServer.ExecuteNamed("horn");
        GD.Print("Pad 1 playing: ", AudioMixerServer.IsPlaying("pad_1"));

        // Avoid a hitch on the first press.
        board.PreloadStreams();
        GD.Print(board.GetPreloadedStreamCount(), " streams in memory");
        board.ClearPreloadedStreams();

        // Register commands at startup. The project setting Default Commands is left out: it would apply to every scene here.
        AudioMixerServer.Singleton.CommandExecuted += (commandName, command) => GD.Print($"Ran {commandName} on {command.Channel}");
        AudioMixerServer.ExecuteNamed("horn");

        GetTree().Quit();
    }
}
