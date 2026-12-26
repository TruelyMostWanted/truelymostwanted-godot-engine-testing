using System;
using Godot;

namespace TruelyInteractive.VideoCommands;

/// <summary>
/// Minimal example of Video Commands: the snippets of the wiki guide (steps 2 to 5), in order.
/// In a window the TV comes back at the end, so that the remote can be tried.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Commands
/// </summary>
public partial class Example : Node3D
{
    [Export] public Godot.VideoCommands SceneEnd { get; set; }

    public override async void _Ready()
    {
        var tv = GetNode<VideoStreamPlayer>(path: "TV");
        var film = GetNode<VideoStreamPlayer>(path: "Film");
        tv.TrackChanged += (index, _) => ShowTrack(index: (int)index);
        ShowTrack(index: tv.GetCurrentTrackIndex());
        GetNode<Button>(path: "Remote/Next").GrabFocus(hideFocus: true);

        // 2. Run one command per button
        var commands = new Godot.Collections.Array<VideoCommand>();
        CsvDeserializer.DeserializeFromFileInto(path: "res://video-commands/resources/remote.csv", target: commands);
        var remote = new Godot.VideoCommands { Commands = commands };
        string[,] pairs = { { "Restart", "restart" }, { "Back", "back" }, { "Next", "skip" }, { "End", "end" } };
        for (int i = 0; i < pairs.GetLength(dimension: 0); i++)
        {
            VideoCommand command = remote.FindCommand(name: pairs[i, 1]);
            GetNode<Button>(path: "Remote/" + pairs[i, 0]).Pressed += () => tv.Execute(command: command);
        }
        foreach (Node button in GetNode(path: "Remote").GetChildren())
        {
            await ToSignal(GetTree().CreateTimer(timeSec: 1.0), SceneTreeTimer.SignalName.Timeout);
            button.EmitSignal(BaseButton.SignalName.Pressed);
            await ToSignal(GetTree().CreateTimer(timeSec: 0.5), SceneTreeTimer.SignalName.Timeout);
            GD.Print($"{button.Name}: film {tv.GetCurrentTrackIndex() + 1}");
        }

        // 3. Lower the film sound for a voice line
        var voice = new VideoCommand();
        voice.Command = VideoCommand.CommandEnum.SetVolume;
        voice.VolumeDb = -12.0f;
        voice.FadeTime = 0.5f;
        tv.Execute(command: voice);
        await ToSignal(GetTree().CreateTimer(timeSec: 1.0), SceneTreeTimer.SignalName.Timeout);
        GD.Print(FormattableString.Invariant($"The film sound is at {tv.VolumeDb:F1} dB"));

        // 4. End a cutscene with a list: the AnimationPlayer calls OnEnd()
        tv.Stop();
        ShowCutscene(shown: true);
        film.Play();
        GetNode<AnimationPlayer>(path: "AnimationPlayer").Play(name: "scene");
        await ToSignal(GetTree().CreateTimer(timeSec: 3.5), SceneTreeTimer.SignalName.Timeout);
        GD.Print(FormattableString.Invariant($"The cutscene shows {film.Stream.ResourcePath.GetFile()} at {film.VolumeDb:F1} dB"));

        // 5. Slow replay
        var slow = new VideoCommand();
        slow.Command = VideoCommand.CommandEnum.SetSpeed;
        slow.SpeedScale = 0.5f;
        film.Execute(command: slow);
        GD.Print("Speed: ", film.SpeedScale);
        await ToSignal(GetTree().CreateTimer(timeSec: 1.0), SceneTreeTimer.SignalName.Timeout);
        slow.SpeedScale = 1.0f;
        film.Execute(command: slow);
        GD.Print("Speed: ", film.SpeedScale);

        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
            return;
        }
        film.Stop();
        ShowCutscene(shown: false);
        tv.VolumeDb = 0.0f;
        tv.Play();
    }

    public override void _Process(double delta)
    {
        float volume = GetNode<VideoStreamPlayer>(path: "Film").VolumeDb;
        GetNode<ProgressBar>(path: "Voice/Volume").Value = volume;
        GetNode<Label>(path: "Voice/Decibel").Text = $"{Mathf.RoundToInt(volume)} dB";
    }

    public void OnEnd()
    {
        Error error = GetNode<VideoStreamPlayer>(path: "Film").ExecuteCommands(commands: SceneEnd);
        if (error != Error.Ok)
        {
            GD.PushWarning(message: $"The cutscene ended with {error}.");
        }
    }

    private void ShowTrack(int index)
    {
        var films = (VideoStreamPlaylist)GetNode<VideoStreamPlayer>(path: "TV").Stream;
        GetNode<Label>(path: "Title").Text = films.GetStreamName(index: index);
        GetNode<Label>(path: "Count").Text = $"{index + 1} / {films.Streams.Count}";
    }

    private void ShowCutscene(bool shown)
    {
        GetNode<Control>(path: "Remote").Visible = !shown;
        GetNode<Control>(path: "Voice").Visible = shown;
        GetNode<Control>(path: "Caption").Visible = shown;
        if (shown)
        {
            GetNode<Label>(path: "Title").Text = "Ending";
            GetNode<Label>(path: "Count").Text = "1 / 1";
        }
    }
}
