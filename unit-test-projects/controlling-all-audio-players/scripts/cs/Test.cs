using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ControllingAllAudioPlayers;

/// <summary>
/// Full API test of Controlling All Audio Players (AudioStreamPlayerServer and AudioCommand on players). Same tests as scripts/gd/Test.gd.
/// REQ-22: playing and stopping goes through the server, without a cast. It checks state, not sound.
/// Some checks print an ERROR or a WARNING by design. The last check fails if there was one that no check expects.
/// </summary>
public partial class Test : FeatureTest
{
    private const string DataDir = "user://controlling-all-audio-players-cs";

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

        /// <summary>Returns the lines since the last call.</summary>
        public List<string> Take()
        {
            lock (_lines)
            {
                List<string> taken = _lines.ToList();
                _lines.Clear();
                return taken;
            }
        }
    }

    /// <summary>The level of the guide, step 4.</summary>
    private partial class MusicLevel : Node
    {
        public AudioStream Music { get; set; }

        public override void _Ready()
        {
            AudioStreamPlayer player = AudioStreamPlayerServer.GetOrAddGlobalPlayer(name: "Music");
            if (player.Stream != Music)
            {
                player.CrossfadeTo(stream: Music, duration: 2.0f);
            }
        }
    }

    private readonly ErrorLog _errors = new();
    private readonly List<string> _heard = new();
    private readonly AudioStreamWav _song = Silence(30.0);
    private Node _level;
    private Node _house;
    private AudioStreamPlayer _radio;
    private AudioStreamPlayer _fridge;
    private AudioStreamPlayer _goblinSteps;
    private AudioStreamPlayer _orcSteps;

    protected override async Task RunTests()
    {
        OS.AddLogger(_errors);
        AudioStreamPlayerServer.Singleton.PlayingChanged += OnPlayingChanged;
        TestFirstScene(); // Before the first await: still inside _Ready() of the first scene.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await TestSceneChange();
        Func<Task>[] tests = [
            Sync(TestList), Sync(TestLeaveAndFree), Sync(TestRenameAndMove), Sync(TestPatterns),
            Sync(TestPlayingPlayers), Sync(TestControl), Sync(Test2DAnd3D), TestFadeOut, Sync(TestNothingFound),
            Sync(TestWrongInput), Sync(TestSignal), TestRunningSound, TestCommandFile, Sync(TestCommandTypes),
            Sync(TestCommandErrors),
        ];
        foreach (Func<Task> test in tests)
        {
            NewLevel();
            await test();
        }
        _level.Free();
        ExpectEqual(string.Join("\n", _errors.Take()), "", "no other error or warning");
        AudioStreamPlayerServer.Singleton.PlayingChanged -= OnPlayingChanged;
        OS.RemoveLogger(_errors);
    }

    private static Func<Task> Sync(Action test)
    {
        return () =>
        {
            test();
            return Task.CompletedTask;
        };
    }

    private static AudioStreamWav Silence(double seconds)
    {
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = 44100,
            Data = new byte[(int)(seconds * 44100.0) * 2],
        };
    }

    private static Node AddNode(Node parent, string nodeName)
    {
        var node = new Node { Name = nodeName };
        parent.AddChild(node);
        return node;
    }

    private AudioStreamPlayer AddPlayer(Node parent, string playerName)
    {
        var player = new AudioStreamPlayer { Name = playerName, Stream = _song };
        parent.AddChild(player);
        return player;
    }

    /// <summary>The level of the guide, silent.</summary>
    private void NewLevel()
    {
        _level?.Free();
        _level = AddNode(GetTree().Root, "Level");
        _house = AddNode(_level, "House");
        _radio = AddPlayer(_house, "Radio");
        _fridge = AddPlayer(_house, "Fridge");
        _goblinSteps = AddPlayer(AddNode(_level, "Goblin"), "Steps");
        _orcSteps = AddPlayer(AddNode(_level, "Orc"), "Steps");
        TakeHeard();
    }

    private void OnPlayingChanged(Node player, bool playing)
    {
        _heard.Add($"{player.Name} {playing}");
    }

    /// <summary>The calls of PlayingChanged since the last call.</summary>
    private string TakeHeard()
    {
        string taken = string.Join(", ", _heard);
        _heard.Clear();
        return taken;
    }

    /// <summary>Exactly these players in this order.</summary>
    private void ExpectPlayers(IEnumerable<Node> found, Node[] expected, string message)
    {
        Expect(found.SequenceEqual(expected), message);
    }

    private async Task Wait(double seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    }

    private static AudioCommand Command(AudioCommand.CommandEnum type, StringName channel)
    {
        return new AudioCommand { Command = type, Channel = channel };
    }

    // REQ-18
    private void TestFirstScene()
    {
        AudioStreamPlayer music = AudioStreamPlayerServer.GetOrAddGlobalPlayer("Music");
        ExpectEqual(music.GetPath().ToString(), "/root/GlobalPlayers/Music", "REQ-18: a global player exists in the first _Ready()");
        Expect(music.Stream == null, "REQ-18: a new global player has no stream");
        music.Stream = _song;
        ExpectEqual(AudioStreamPlayerServer.Play("Music"), 1, "REQ-18: the music starts in the first _Ready()");
        Expect(music.Playing, "REQ-18: the music plays");
    }

    // REQ-16, REQ-17
    private async Task TestSceneChange()
    {
        GetTree().CurrentScene = null; // This test stays in the tree when the scene changes.
        AudioStreamPlayer music = AudioStreamPlayerServer.GetOrAddGlobalPlayer("Music");
        AudioStreamPlayback playback = music.GetStreamPlayback();
        TakeHeard();
        await ChangeLevel(_song);
        ExpectEqual(TakeHeard(), "Birds True", "REQ-16: the forest starts, the music has no gap");
        await ChangeLevel(_song);
        ExpectEqual(TakeHeard(), "Birds False, Birds True", "REQ-16: only the players of the old scene stop");
        Expect(music.Playing && music.GetStreamPlayback() == playback, "REQ-16: the same playback goes on");
        AudioStreamWav otherSong = Silence(30.0);
        await ChangeLevel(otherSong);
        ExpectEqual(TakeHeard(), "Birds False, Birds True", "REQ-16: another song has no gap");
        Expect(music.Stream == otherSong && music.IsFading(), "REQ-16: another song cross-fades");
        await ChangeLevel(_song);
        Expect(AudioStreamPlayerServer.GetOrAddGlobalPlayer("Music") == music, "REQ-17: back in the forest it is the same player");
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("Music"), [music], "REQ-17: there is only one music player");
        GetTree().UnloadCurrentScene();
        music.Free();
        ExpectEqual(AudioStreamPlayerServer.GetPlayers().Count, 0, "REQ-2: a freed global player is not in the list");
    }

    private async Task ChangeLevel(AudioStream music)
    {
        var level = new MusicLevel { Music = music };
        AddPlayer(level, "Birds").Autoplay = true;
        GetTree().ChangeSceneToNode(level);
        await ToSignal(GetTree(), SceneTree.SignalName.SceneChanged);
    }

    private void TestList()
    {
        ExpectPlayers(AudioStreamPlayerServer.GetPlayers(), [_radio, _fridge, _goblinSteps, _orcSteps], "REQ-1: every player is in the list, in the order of entering");
        var door2D = new AudioStreamPlayer2D();
        _level.AddChild(door2D);
        var door3D = new AudioStreamPlayer3D();
        _level.AddChild(door3D);
        ExpectPlayers(AudioStreamPlayerServer.GetPlayers().Skip(4), [door2D, door3D], "REQ-1: 2D and 3D players too");
    }

    private void TestLeaveAndFree()
    {
        _house.RemoveChild(_radio);
        Expect(AudioStreamPlayerServer.FindPlayer("Radio") == null, "REQ-2: a player outside the tree is not found");
        _house.AddChild(_radio);
        Expect(AudioStreamPlayerServer.FindPlayer("Radio") == _radio, "REQ-2: back in the tree it is found");
        _goblinSteps.Play();
        _goblinSteps.Free();
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("Steps"), [_orcSteps], "REQ-2: a freed player is gone");
        ExpectEqual(AudioStreamPlayerServer.GetPlayingPlayers().Count, 0, "REQ-2: a freed player does no harm");
    }

    private void TestRenameAndMove()
    {
        _radio.Name = "Speaker";
        Expect(AudioStreamPlayerServer.FindPlayer("Speaker") == _radio, "REQ-3: found under the new name");
        Expect(AudioStreamPlayerServer.FindPlayer("Radio") == null, "REQ-3: not under the old name");
        _radio.Reparent(AddNode(_level, "Cave"));
        Expect(AudioStreamPlayerServer.FindPlayer("/root/Level/Cave/Speaker") == _radio, "REQ-3: found under the new path");
        Expect(AudioStreamPlayerServer.FindPlayer("/root/Level/House/Speaker") == null, "REQ-3: not under the old path");
    }

    private void TestPatterns()
    {
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("Steps"), [_goblinSteps, _orcSteps], "REQ-4: a name finds all players with it");
        Expect(AudioStreamPlayerServer.FindPlayer("Steps") == _goblinSteps, "REQ-4: FindPlayer gives the first one");
        ExpectEqual(AudioStreamPlayerServer.FindPlayers("steps").Count, 0, "REQ-4: upper and lower case matter");
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("/root/Level/Orc/Steps"), [_orcSteps], "REQ-5: a path finds one player");
        Expect(AudioStreamPlayerServer.FindPlayer(_radio.GetPath()) == _radio, "REQ-5: a NodePath works too");
        AudioStreamPlayer radio2 = AddPlayer(_house, "Radio2");
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("Radio*"), [_radio, radio2], "REQ-6: * is any text, also none");
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("Radio?"), [radio2], "REQ-6: ? is one character");
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("/root/Level/House/*"), [_radio, _fridge, radio2], "REQ-6: a path with an open end");
        ExpectPlayers(AudioStreamPlayerServer.FindPlayers("*/House/Radio"), [_radio], "REQ-6: a path with an open start");
    }

    private void TestPlayingPlayers()
    {
        ExpectEqual(AudioStreamPlayerServer.GetPlayingPlayers().Count, 0, "REQ-7: nothing plays");
        _radio.Play();
        _orcSteps.Play();
        ExpectPlayers(AudioStreamPlayerServer.GetPlayingPlayers(), [_radio, _orcSteps], "REQ-7: only those that play");
        _radio.StreamPaused = true;
        ExpectPlayers(AudioStreamPlayerServer.GetPlayingPlayers(), [_orcSteps], "REQ-7: a paused one is left out");
        ExpectEqual(AudioStreamPlayerServer.GetPlayers().Count, 4, "REQ-7: all players");
    }

    private void TestControl()
    {
        _fridge.Stream = null;
        ExpectEqual(AudioStreamPlayerServer.Play("*"), 3, "REQ-8: Play skips a player without a stream");
        ExpectEqual(AudioStreamPlayerServer.Pause("/root/Level/House/*"), 1, "REQ-8: Pause counts only playing players");
        Expect(_radio.StreamPaused, "REQ-8: the radio is paused");
        ExpectEqual(AudioStreamPlayerServer.Pause("Radio"), 0, "REQ-8: a paused player is not paused again");
        ExpectEqual(AudioStreamPlayerServer.Resume("*"), 1, "REQ-8: Resume counts only paused players");
        Expect(_radio.Playing && !_radio.StreamPaused, "REQ-8: the radio plays again");
        ExpectEqual(AudioStreamPlayerServer.Stop("Steps"), 2, "REQ-8: Stop reaches both enemies");
        ExpectEqual(AudioStreamPlayerServer.Stop("Steps"), 0, "REQ-8: a silent player is not stopped again");
        ExpectPlayers(AudioStreamPlayerServer.GetPlayingPlayers(), [_radio], "REQ-8: the radio was not touched");
    }

    private void Test2DAnd3D()
    {
        var door2D = new AudioStreamPlayer2D { Name = "Door", Stream = _song };
        AddNode(_level, "Room").AddChild(door2D);
        var door3D = new AudioStreamPlayer3D { Name = "Door", Stream = _song };
        AddNode(_level, "Cellar").AddChild(door3D);
        ExpectEqual(AudioStreamPlayerServer.Play("Door"), 2, "REQ-8: Play reaches 2D and 3D players");
        Expect(door2D.Playing && door3D.Playing, "REQ-8: both doors play");
        ExpectEqual(AudioStreamPlayerServer.Stop("Door"), 2, "REQ-8: Stop reaches 2D and 3D players");
        Expect(!door2D.Playing && !door3D.Playing, "REQ-8: both doors are silent");
    }

    private async Task TestFadeOut()
    {
        AudioStreamPlayerServer.Play("Steps");
        _orcSteps.StreamPaused = true;
        ExpectEqual(AudioStreamPlayerServer.Stop(pattern: "Steps", fadeTime: 0.2f), 2, "REQ-9: Stop with a fade counts both");
        Expect(!_orcSteps.HasStreamPlayback(), "REQ-9: a paused player stops at once");
        Expect(_goblinSteps.IsFading(), "REQ-9: a playing one fades out");
        ExpectPlayers(AudioStreamPlayerServer.GetPlayingPlayers(), [_goblinSteps], "REQ-9: it still plays while it fades");
        await Wait(0.5);
        Expect(!_goblinSteps.HasStreamPlayback(), "REQ-9: it stops at the end of the fade");
    }

    private void TestNothingFound()
    {
        Expect(AudioStreamPlayerServer.FindPlayer("Dragon") == null, "REQ-10: FindPlayer gives null");
        ExpectEqual(AudioStreamPlayerServer.FindPlayers("/root/Level/Dragon").Count, 0, "REQ-10: FindPlayers gives an empty list");
        ExpectEqual(AudioStreamPlayerServer.Play("Dragon"), 0, "REQ-10: Play gives 0");
        ExpectEqual(AudioStreamPlayerServer.Stop("Dragon"), 0, "REQ-10: Stop gives 0");
        ExpectEqual(AudioStreamPlayerServer.Pause("Dragon"), 0, "REQ-10: Pause gives 0");
        ExpectEqual(AudioStreamPlayerServer.Resume("Dragon"), 0, "REQ-10: Resume gives 0");
        ExpectEqual(_errors.Take().Count, 0, "REQ-10: nothing found is no error");
    }

    private void TestWrongInput()
    {
        _radio.Play();
        // Each method, true if it gives nothing.
        var methods = new Dictionary<string, Func<string, bool>>
        {
            ["FindPlayer"] = pattern => AudioStreamPlayerServer.FindPlayer(pattern) == null,
            ["FindPlayers"] = pattern => AudioStreamPlayerServer.FindPlayers(pattern).Count == 0,
            ["Play"] = pattern => AudioStreamPlayerServer.Play(pattern) == 0,
            ["Stop"] = pattern => AudioStreamPlayerServer.Stop(pattern) == 0,
            ["Pause"] = pattern => AudioStreamPlayerServer.Pause(pattern) == 0,
            ["Resume"] = pattern => AudioStreamPlayerServer.Resume(pattern) == 0,
        };
        foreach ((string method, Func<string, bool> givesNothing) in methods)
        {
            foreach (string pattern in new[] { "", "House/Radio" })
            {
                Expect(givesNothing(pattern), $"REQ-11: {method}(\"{pattern}\") gives nothing");
                ExpectEqual(_errors.Take().Count, 1, $"REQ-11: {method}(\"{pattern}\") gives one error");
            }
        }
        ExpectEqual(AudioStreamPlayerServer.Play("Steps", -1.0f), 0, "REQ-11: a negative position plays nothing");
        ExpectEqual(_errors.Take().Count, 1, "REQ-11: a negative position gives an error");
        foreach (string wrongName in new[] { "", "Music/Forest" })
        {
            Expect(AudioStreamPlayerServer.GetOrAddGlobalPlayer(wrongName) == null, $"REQ-11: no global player \"{wrongName}\"");
            ExpectEqual(_errors.Take().Count, 1, $"REQ-11: the name \"{wrongName}\" gives an error");
        }
        ExpectPlayers(AudioStreamPlayerServer.GetPlayingPlayers(), [_radio], "REQ-11: nothing changed");
        ExpectEqual(AudioStreamPlayerServer.GetPlayers().Count, 4, "REQ-11: no player was added");
    }

    private void TestSignal()
    {
        _radio.PlayingChanged += playing => _heard.Add($"own {playing}");
        _radio.Play();
        ExpectEqual(TakeHeard(), "own True, Radio True", "REQ-12: a start, right after the signal of the player");
        _radio.Play();
        ExpectEqual(TakeHeard(), "", "REQ-12: nothing if it plays already");
        _radio.StreamPaused = true;
        ExpectEqual(TakeHeard(), "own False, Radio False", "REQ-12: a pause");
        _radio.StreamPaused = false;
        ExpectEqual(TakeHeard(), "own True, Radio True", "REQ-12: the end of the pause");
        _radio.Stop();
        ExpectEqual(TakeHeard(), "own False, Radio False", "REQ-12: a stop");
        _orcSteps.Play();
        _orcSteps.GetParent().RemoveChild(_orcSteps);
        ExpectEqual(TakeHeard(), "Steps True, Steps False", "REQ-12: a player that leaves the tree");
        _orcSteps.Free();
    }

    private async Task TestRunningSound()
    {
        AudioStreamPlayerServer.Play(pattern: "Fridge", fromPosition: 5.0f);
        Expect(_fridge.GetPlaybackPosition() >= 4.9f, "REQ-8: Play starts at the position");
        TakeHeard();
        _radio.Stream = Silence(0.05);
        _radio.Play();
        ulong deadline = Time.GetTicksMsec() + 5000;
        while (_radio.HasStreamPlayback() && Time.GetTicksMsec() < deadline)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ExpectEqual(TakeHeard(), "Radio True, Radio False", "REQ-12: the end of the sound");
    }

    private async Task TestCommandFile()
    {
        DirAccess.MakeDirRecursiveAbsolute(DataDir);
        string songPath = DataDir.PathJoin("boss.tres");
        ResourceSaver.Save(Silence(30.0), songPath);
        string csvPath = DataDir.PathJoin("cutscene.csv");
        using (FileAccess file = FileAccess.Open(csvPath, FileAccess.ModeFlags.Write))
        {
            file.StoreLine("command_name,channel,command,stream_path,volume_db,fade_time");
            file.StoreLine("quiet_steps,Steps,Set Volume,,-18.0,0.0");
            file.StoreLine("radio_off,/root/Level/House/Radio,Fade Out,,0.0,0.2");
            file.StoreLine($"boss_music,Fridge,Cross Fade,{songPath},0.0,0.2");
        }
        var commands = new Godot.Collections.Array<AudioCommand>();
        ExpectEqual(CsvDeserializer.DeserializeFromFileInto(csvPath, commands), Error.Ok, "REQ-13: the CSV file gives audio commands");
        var sounds = new AudioCommands { Commands = commands };
        AudioStreamPlayerServer.Play("*");
        ExpectEqual(AudioStreamPlayerServer.Execute(sounds.FindCommand("quiet_steps")), Error.Ok, "REQ-13: Execute runs one command of the file");
        Expect(_goblinSteps.VolumeDb == -18.0f && _orcSteps.VolumeDb == -18.0f, "REQ-13: by name, both enemies are quiet");
        Expect(!_radio.IsFading(), "REQ-13: the other commands did not run");
        ExpectEqual(AudioStreamPlayerServer.ExecuteCommands(sounds), Error.Ok, "REQ-13: ExecuteCommands runs the file");
        Expect(_radio.IsFading(), "REQ-13: by path, the radio fades out");
        ExpectEqual(_fridge.Stream.ResourcePath, songPath, "REQ-13: the fridge has the stream of the file");
        await Wait(0.5);
        ExpectPlayers(AudioStreamPlayerServer.GetPlayingPlayers(), [_fridge, _goblinSteps, _orcSteps], "REQ-13: the radio is off");
        DirAccess.RemoveAbsolute(csvPath);
        DirAccess.RemoveAbsolute(songPath);
    }

    private void TestCommandTypes()
    {
        // Each command and how many of the four players play after it.
        (AudioCommand.CommandEnum Type, int Playing)[] steps = [
            (AudioCommand.CommandEnum.Play, 4), (AudioCommand.CommandEnum.Pause, 0),
            (AudioCommand.CommandEnum.Resume, 4), (AudioCommand.CommandEnum.Toggle, 0),
            (AudioCommand.CommandEnum.Toggle, 4), (AudioCommand.CommandEnum.Seek, 4), (AudioCommand.CommandEnum.Stop, 0),
            (AudioCommand.CommandEnum.FadeIn, 4), (AudioCommand.CommandEnum.StopAll, 0),
        ];
        foreach ((AudioCommand.CommandEnum type, int playing) in steps)
        {
            ExpectEqual(AudioStreamPlayerServer.Execute(Command(type, "*")), Error.Ok, $"REQ-13: {type} runs");
            ExpectEqual(AudioStreamPlayerServer.GetPlayingPlayers().Count, playing, $"REQ-13: playing players after {type}");
        }
        AudioCommand pitch = Command(AudioCommand.CommandEnum.SetPitch, "Radio");
        pitch.PitchScale = 0.5f;
        AudioStreamPlayerServer.Execute(pitch);
        ExpectEqual(_radio.PitchScale, 0.5f, "REQ-13: SetPitch");
    }

    private void TestCommandErrors()
    {
        AudioCommand volume = Command(AudioCommand.CommandEnum.SetVolume, "Steps");
        volume.VolumeDb = -6.0f;
        var list = new AudioCommands();
        list.AddCommand(Command(AudioCommand.CommandEnum.Play, "Radio"));
        list.AddCommand(Command(AudioCommand.CommandEnum.PlayNext, "Radio"));
        list.AddCommand(volume);
        ExpectEqual(AudioStreamPlayerServer.ExecuteCommands(list), Error.Unavailable, "REQ-14: a queue command gives an error");
        Expect(string.Join("\n", _errors.Take()).Contains("AudioMixerServer"), "REQ-14: the error names AudioMixerServer");
        Expect(_radio.Playing && _orcSteps.VolumeDb == -6.0f, "REQ-14: the others of the list still run");
        ExpectEqual(AudioStreamPlayerServer.Execute(Command(AudioCommand.CommandEnum.Seek, "Steps")), Error.Unavailable, "REQ-14: nothing plays that could seek");
        ExpectEqual(_errors.Take().Count, 1, "REQ-14: Seek gives an error");
        ExpectEqual(AudioStreamPlayerServer.Execute(null), Error.InvalidParameter, "REQ-11: no command");
        ExpectEqual(AudioStreamPlayerServer.ExecuteCommands(null), Error.InvalidParameter, "REQ-11: no list of commands");
        ExpectEqual(_errors.Take().Count, 2, "REQ-11: both give an error");
        for (int i = 0; i < 2; i++)
        {
            ExpectEqual(AudioStreamPlayerServer.Execute(Command(AudioCommand.CommandEnum.Stop, "Dragon")), Error.DoesNotExist, "REQ-10: a command for nobody");
        }
        ExpectEqual(_errors.Take().Count, 1, "REQ-10: one warning per pattern");
    }
}
