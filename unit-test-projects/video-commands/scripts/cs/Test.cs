using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.VideoCommands;

/// <summary>
/// Video commands on a film player (#1602): VideoCommand, VideoCommands, VideoStreamPlayer.Execute() and ExecuteCommands().
/// Same tests as scripts/gd/Test.gd. film_a and film_b are WebM, film_c is Ogg Theora, 2 s each; films.tres is a list of all three.
/// Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.
/// </summary>
public partial class Test : FeatureTest
{
    private const string FilmA = "res://resources/film_a.webm";
    private const string FilmB = "res://resources/film_b.webm";
    private const string Films = "res://resources/films.tres";
    private const string Fade = "res://resources/fade_black.tres";
    private const string Remote = "res://resources/remote.csv";

    private readonly ErrorLog _log = new();
    private double _time;

    /// <summary>Keeps the text of every error and warning.</summary>
    private partial class ErrorLog : Logger
    {
        private readonly List<string> _lines = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (_lines)
            {
                _lines.Add(rationale == "" ? code : rationale);
            }
        }

        public string Take()
        {
            lock (_lines)
            {
                var text = string.Join("\n", _lines);
                _lines.Clear();
                return text;
            }
        }
    }

    public override void _Process(double delta)
    {
        _time += delta;
    }

    protected override async Task RunTests()
    {
        OS.AddLogger(logger: _log);
        await TestSameAsTheCalls();
        await TestList();
        await TestPlay();
        await TestStopPauseResumeToggle();
        await TestNextAndPrevious();
        await TestTrackByNumber();
        await TestRestartAndFinish();
        await TestSeek();
        await TestVolume();
        await TestTransition();
        await TestFindCommand();
        TestByName();
        await TestNoWorkWhileIdle();
        ExpectEqual(_log.Take(), "", "no other error or warning");
        OS.RemoveLogger(logger: _log);
    }

    private async Task TestSameAsTheCalls()
    {
        var film = GD.Load<VideoStream>(path: FilmB);
        var fade = GD.Load<VideoStreamTransition>(path: Fade);
        var cases = new List<(string Name, VideoCommand Command, Action<VideoStreamPlayer> Call)>
        {
            ("Play", new VideoCommand { Command = VideoCommand.CommandEnum.Play, StreamPath = FilmB, Position = 0.5f }, player =>
            {
                player.Stream = film;
                player.Play();
                player.StreamPosition = 0.5;
            }),
            ("Stop", new VideoCommand { Command = VideoCommand.CommandEnum.Stop }, player => player.Stop()),
            ("Pause", new VideoCommand { Command = VideoCommand.CommandEnum.Pause }, player => player.Paused = true),
            ("Resume", new VideoCommand { Command = VideoCommand.CommandEnum.Resume }, player => player.Paused = false),
            ("Toggle", new VideoCommand { Command = VideoCommand.CommandEnum.Toggle }, player => player.Stop()),
            ("Play Track", new VideoCommand { Command = VideoCommand.CommandEnum.PlayTrack, TrackIndex = 2 }, player => player.PlayTrack(index: 2)),
            ("Play Next", new VideoCommand { Command = VideoCommand.CommandEnum.PlayNext }, player => player.PlayNextTrack()),
            ("Play Previous", new VideoCommand { Command = VideoCommand.CommandEnum.PlayPrevious }, player => player.PlayPreviousTrack()),
            ("Set Volume", new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -12.0f }, player => player.VolumeDb = -12.0f),
            ("Set Speed", new VideoCommand { Command = VideoCommand.CommandEnum.SetSpeed, SpeedScale = 0.5f }, player => player.SpeedScale = 0.5f),
            ("Seek", new VideoCommand { Command = VideoCommand.CommandEnum.Seek, Position = 1.0f }, player => player.StreamPosition = 1.0),
            ("Restart Track", new VideoCommand { Command = VideoCommand.CommandEnum.RestartTrack }, player => player.RestartTrack()),
            ("Finish Track", new VideoCommand { Command = VideoCommand.CommandEnum.FinishTrack }, player => player.FinishTrack()),
            ("Transition To", new VideoCommand { Command = VideoCommand.CommandEnum.TransitionTo, StreamPath = FilmB, TransitionPath = Fade }, player => player.TransitionTo(stream: film, transition: fade)),
        };
        ExpectEqual(cases.Count, 14, "REQ-1: every command is compared");
        foreach (var (name, command, call) in cases)
        {
            VideoStreamPlayer withCommand = AddPlayer(Films);
            VideoStreamPlayer withCall = AddPlayer(Films);
            await Wait(0.4);
            if (name == "Resume")
            {
                withCommand.Paused = true;
                withCall.Paused = true;
            }
            ExpectEqual(withCommand.Execute(command: command), Error.Ok, $"REQ-1: '{name}' runs");
            call(withCall);
            ExpectEqual(State(withCommand), State(withCall), $"REQ-1: '{name}' does the same as its call");
            await Wait(0.2);
            ExpectEqual(State(withCommand), State(withCall), $"REQ-1: '{name}' is still the same 0.2 s later");
            double[] positions = [withCommand.StreamPosition, withCall.StreamPosition];
            Expect(Math.Abs(positions[0] - positions[1]) < 0.15, $"REQ-1: '{name}' is at the same place of the film ({positions[0]:F2} and {positions[1]:F2})");
            if (name == "Transition To")
            {
                await WaitUntil(() => !withCommand.IsTransitioning() && !withCall.IsTransitioning());
                Expect(withCommand.Stream == film && withCall.Stream == film, "REQ-1: 'Transition To' ends at the same film");
            }
            withCommand.Free();
            withCall.Free();
        }
    }

    private async Task TestList()
    {
        VideoStreamPlayer player = AddPlayer(Films);
        await Wait(0.2);
        var list = new Godot.VideoCommands();
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.PlayTrack, TrackIndex = 0 });
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.PlayNext });
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -3.0f });
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -6.0f });
        ExpectEqual(list.Commands.Count, 4, "REQ-2: AddCommand() adds at the end");
        ExpectEqual(player.ExecuteCommands(commands: list), Error.Ok, "REQ-2: a list without a mistake gives Ok");
        ExpectVolume(player, -6.0f, "REQ-2: the last volume counts, so the order is kept");
        await WaitUntil(() => player.GetCurrentTrackIndex() == 1);
        ExpectEqual(player.GetCurrentTrackIndex(), 1, "REQ-2: first film 0, then the next one");

        list = new Godot.VideoCommands();
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetSpeed, SpeedScale = 0.0f });
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.Play, StreamPath = "res://resources/missing.webm" });
        list.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -9.0f });
        GD.Print("  expected errors: a speed of 0 and a missing file");
        ExpectEqual(player.ExecuteCommands(commands: list), Error.InvalidParameter, "REQ-2: the first error comes back");
        string errors = _log.Take();
        Expect(errors.Contains("'Set Speed' needs a speed above 0, got 0."), "REQ-2: the message names the speed");
        Expect(errors.Contains("res://resources/missing.webm"), "REQ-2: the second mistake gives its error too");
        ExpectVolume(player, -9.0f, "REQ-2: the commands after a mistake still run");
        Expect(player.IsPlaying() && player.SpeedScale == 1.0f, "REQ-2: a command with a mistake changes nothing");
        player.Free();
    }

    private async Task TestPlay()
    {
        VideoStreamPlayer player = AddPlayer(FilmA, playing: false);
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.Play, StreamPath = FilmB, Position = 1.0f }), Error.Ok, "REQ-3: Play runs with a path");
        ExpectEqual(player.Stream.ResourcePath, FilmB, "REQ-3: the film of the path is set");
        await Wait(0.2);
        Expect(player.IsPlaying(), "REQ-3: it plays");
        Expect(player.StreamPosition > 0.8 && player.StreamPosition < 1.6, $"REQ-3: from the position (now at {player.StreamPosition:F2} s)");
        player.Stop();
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.Play, Position = 0.5f }), Error.Ok, "REQ-3: Play runs without a path");
        ExpectEqual(player.Stream.ResourcePath, FilmB, "REQ-3: the film that is set stays");
        await Wait(0.2);
        Expect(player.IsPlaying(), "REQ-3: and plays");
        Expect(player.StreamPosition > 0.3 && player.StreamPosition < 1.1, $"REQ-3: from the position (now at {player.StreamPosition:F2} s)");
        player.Free();
    }

    private async Task TestStopPauseResumeToggle()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        await Wait(0.2);
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.Pause });
        Expect(player.Paused, "REQ-4: Pause pauses");
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.Resume });
        Expect(!player.Paused && player.IsPlaying(), "REQ-4: Resume goes on");
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.Stop });
        Expect(!player.IsPlaying(), "REQ-4: Stop stops");
        var toggle = new VideoCommand { Command = VideoCommand.CommandEnum.Toggle };
        player.Execute(command: toggle);
        Expect(player.IsPlaying(), "REQ-4: Toggle plays a stopped player");
        player.Execute(command: toggle);
        Expect(!player.IsPlaying(), "REQ-4: Toggle stops a player that plays");
        player.Play();
        player.Paused = true;
        player.Execute(command: toggle);
        Expect(!player.IsPlaying(), "REQ-4: Toggle stops a paused player");
        player.Free();
    }

    private async Task TestNextAndPrevious()
    {
        VideoStreamPlayer player = AddPlayer(Films);
        await Wait(0.2);
        await ExpectTrack(player, VideoCommand.CommandEnum.PlayNext, 1, "REQ-5: Play Next goes one film forward");
        await ExpectTrack(player, VideoCommand.CommandEnum.PlayNext, 2, "REQ-5: and one more");
        await ExpectTrack(player, VideoCommand.CommandEnum.PlayPrevious, 1, "REQ-5: Play Previous goes one film back");
        player.Free();
    }

    private async Task TestTrackByNumber()
    {
        VideoStreamPlayer player = AddPlayer(Films);
        await Wait(0.2);
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.PlayTrack, TrackIndex = 2 }), Error.Ok, "REQ-6: Play Track runs");
        await WaitUntil(() => player.GetCurrentTrackIndex() == 2);
        ExpectEqual(player.GetCurrentTrackIndex(), 2, "REQ-6: the film with this number plays");
        player.Free();
    }

    private async Task TestRestartAndFinish()
    {
        var films = (VideoStreamPlaylist)GD.Load<VideoStreamPlaylist>(path: Films).Duplicate();
        films.Loop = false;
        VideoStreamPlayer player = AddPlayer(Films, playing: false);
        player.Stream = films;
        int finished = 0;
        player.Finished += () => finished++;
        player.Play();
        await Wait(1.0);
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.RestartTrack });
        await Wait(0.1);
        Expect(player.StreamPosition < 0.6, $"REQ-7: Restart Track starts the film again (now at {player.StreamPosition:F2} s)");
        ExpectEqual(player.GetCurrentTrackIndex(), 0, "REQ-7: it is the same film");
        await ExpectTrack(player, VideoCommand.CommandEnum.FinishTrack, 1, "REQ-7: Finish Track ends the film, the next one comes");
        await ExpectTrack(player, VideoCommand.CommandEnum.FinishTrack, 2, "REQ-7: and again");
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.FinishTrack });
        await WaitUntil(() => finished > 0);
        ExpectEqual(finished, 1, "REQ-7: at the last film without loop, the list is over");
        Expect(!player.IsPlaying(), "REQ-7: and the player stops");
        player.Free();
    }

    private async Task TestSeek()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        await Wait(0.2);
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.Seek, Position = 1.2f }), Error.Ok, "REQ-9: Seek runs");
        await Wait(0.1);
        Expect(player.StreamPosition > 1.0 && player.StreamPosition < 1.7, $"REQ-9: the film is at the time (now at {player.StreamPosition:F2} s)");
        Expect(player.IsPlaying(), "REQ-9: and goes on");
        player.Free();
    }

    private async Task TestVolume()
    {
        VideoStreamPlayer player = AddPlayer(Films);
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -20.0f, FadeTime = 1.0f }), Error.Ok, "REQ-10: Set Volume runs");
        Expect(player.VolumeDb > -2.0f, $"REQ-10: the move starts where the volume stands ({player.VolumeDb:F1} dB)");
        await Wait(0.5);
        Expect(player.VolumeDb < -7.0f && player.VolumeDb > -13.0f, $"REQ-10: it is on its way at half of the time ({player.VolumeDb:F1} dB)");
        await Wait(0.7);
        ExpectVolume(player, -20.0f, "REQ-10: it ends exactly at the volume");
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -5.0f, FadeTime = -1.0f });
        ExpectVolume(player, -5.0f, "REQ-10: a negative time sets it at once");
        player.Free();
    }

    private async Task TestTransition()
    {
        var film = GD.Load<VideoStream>(path: FilmB);
        VideoStreamPlayer player = AddPlayer(FilmA);
        VideoStream old = player.Stream;
        await Wait(0.2);
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.TransitionTo, StreamPath = FilmB, TransitionPath = Fade }), Error.Ok, "REQ-14: Transition To runs with a transition");
        Expect(player.IsTransitioning() && player.Stream == old, "REQ-14: the old film fades out first, as fade_black.tres says");
        await WaitUntil(() => !player.IsTransitioning());
        Expect(player.Stream == film && player.IsPlaying(), "REQ-14: then the new film plays");
        player.Free();

        player = AddPlayer(FilmA);
        old = player.Stream;
        player.Transitions = new VideoStreamTransitions { DefaultTransition = GD.Load<VideoStreamTransition>(path: Fade) };
        await Wait(0.2);
        ExpectEqual(player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.TransitionTo, StreamPath = FilmB }), Error.Ok, "REQ-14: Transition To runs without a transition");
        Expect(player.IsTransitioning() && player.Stream == old, "REQ-14: the list of the player gives the fade through black");
        await WaitUntil(() => !player.IsTransitioning());
        Expect(player.Stream == film, "REQ-14: and the new film is there at the end");
        player.Free();
    }

    private async Task TestFindCommand()
    {
        var commands = new Godot.Collections.Array<VideoCommand>();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(path: Remote, target: commands), Error.Ok, "REQ-19: the CSV file gives video commands");
        var remote = new Godot.VideoCommands { Commands = commands };
        var kinds = new Dictionary<string, VideoCommand.CommandEnum>
        {
            ["restart"] = VideoCommand.CommandEnum.RestartTrack,
            ["back"] = VideoCommand.CommandEnum.PlayPrevious,
            ["skip"] = VideoCommand.CommandEnum.PlayNext,
            ["end"] = VideoCommand.CommandEnum.FinishTrack,
        };
        foreach (var (name, kind) in kinds)
        {
            VideoCommand command = remote.FindCommand(name: name);
            Expect(command != null && command.Command == kind, $"REQ-19: '{name}' is found by its name");
        }
        Expect(remote.FindCommand(name: "louder") == null, "REQ-19: a name that no command has gives null");
        Expect(remote.FindCommand(name: "") == null, "REQ-19: an empty name gives null");
        remote.AddCommand(command: new VideoCommand { Command = VideoCommand.CommandEnum.Stop, CommandName = "skip" });
        ExpectEqual(remote.FindCommand(name: "skip").Command, VideoCommand.CommandEnum.PlayNext, "REQ-19: the first of two equal names is found");
        VideoStreamPlayer player = AddPlayer(Films);
        await Wait(0.2);
        ExpectEqual(player.Execute(command: remote.FindCommand(name: "skip")), Error.Ok, "REQ-19: the found command runs");
        await WaitUntil(() => player.GetCurrentTrackIndex() == 1);
        ExpectEqual(player.GetCurrentTrackIndex(), 1, "REQ-19: and shows the next film");
        player.Free();
    }

    /// <summary>As the C++ of the guide does: every name as text.</summary>
    private void TestByName()
    {
        Node player = AddPlayer(FilmA);
        var command = ClassDB.Instantiate("VideoCommand").As<Resource>();
        command.Set("command", 8);
        command.Set("volume_db", -12.0);
        ExpectEqual(player.Call("execute", command).As<Error>(), Error.Ok, "REQ-22: execute() runs by its name");
        ExpectVolume(player, -12.0f, "REQ-22: with the values set by name");
        command.Set("volume_db", -3.0);
        var list = ClassDB.Instantiate("VideoCommands").As<Resource>();
        list.Call("add_command", command);
        ExpectEqual(player.Call("execute_commands", list).As<Error>(), Error.Ok, "REQ-22: execute_commands() runs by its name");
        ExpectVolume(player, -3.0f, "REQ-22: and runs the list");
        player.Free();
    }

    private async Task TestNoWorkWhileIdle()
    {
        VideoStreamPlayer untouched = AddPlayer(FilmA, playing: false);
        VideoStreamPlayer player = AddPlayer(FilmA, playing: false);
        ExpectEqual(player.IsProcessingInternal(), untouched.IsProcessingInternal(), "REQ-23: a player without a command does no extra work");
        player.Execute(command: new VideoCommand { Command = VideoCommand.CommandEnum.SetVolume, VolumeDb = -20.0f, FadeTime = 0.2f });
        await Wait(0.5);
        ExpectVolume(player, -20.0f, "REQ-23: a volume move runs on a stopped player too");
        ExpectEqual(player.IsProcessingInternal(), untouched.IsProcessingInternal(), "REQ-23: after the move the player does no extra work");
        player.Free();
        untouched.Free();
    }

    private VideoStreamPlayer AddPlayer(string path, bool playing = true)
    {
        var player = new VideoStreamPlayer { Stream = GD.Load<VideoStream>(path: path) };
        AddChild(node: player);
        if (playing)
        {
            player.Play();
        }
        return player;
    }

    /// <summary>What a command can change, without the position: that one moves on between two calls.</summary>
    private static string State(VideoStreamPlayer player)
        => $"playing {player.IsPlaying()}, paused {player.Paused}, film {player.Stream.ResourcePath.GetFile()}, track {player.GetCurrentTrackIndex()}, {player.VolumeDb:F1} dB, speed {player.SpeedScale:F1}, change {player.IsTransitioning()}";

    private async Task ExpectTrack(VideoStreamPlayer player, VideoCommand.CommandEnum kind, int index, string message)
    {
        player.Execute(command: new VideoCommand { Command = kind });
        await WaitUntil(() => player.GetCurrentTrackIndex() == index);
        ExpectEqual(player.GetCurrentTrackIndex(), index, message);
    }

    /// <summary>The player keeps the volume linear, so its value in dB is not exact to the last digit.</summary>
    private void ExpectVolume(Node player, float volumeDb, string message)
    {
        float now = player.Get("volume_db").AsSingle();
        Expect(Math.Abs(now - volumeDb) < 0.001f, $"{message} (expected {volumeDb} dB, got {now} dB)");
    }

    private async Task Wait(double seconds)
    {
        double end = _time + seconds;
        while (_time < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>Gives up after 3 seconds; the check after it is red then.</summary>
    private async Task WaitUntil(Func<bool> condition)
    {
        double end = _time + 3.0;
        while (!condition() && _time < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
