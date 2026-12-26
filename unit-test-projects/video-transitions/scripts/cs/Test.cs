using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.VideoTransitions;

/// <summary>
/// Changes between films (#1417): VideoStreamTransition and VideoStreamPlayer.TransitionTo(). Same tests as scripts/gd/Test.gd.
/// A headless run checks state, signals, sound and errors, then starts this scene in a window once per renderer to check the pixels.
/// The project has a list of its own and one for the web and phones (project.godot). They are read at the start and cleared,
/// so the other checks run without a list. A second run with "++ missing" checks a broken list. The export check exports
/// the GDScript scene and runs it from the pack: an exported C# scene needs a solution file, which the project does not have.
/// Each film has its own tone, so the sound says which films are audible and how loud.
/// Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.
/// </summary>
public partial class Test : FeatureTest
{
    private const string ListSetting = "video/transitions/default_list";
    private const string Scene = "res://scenes/test_cs.tscn";
    private const string FilmA = "res://resources/film_a.webm";
    private const string FilmB = "res://resources/film_b.webm";
    private const string FilmWide = "res://resources/film_wide.webm";
    private const string FilmOgv = "res://resources/film_a.ogv";
    private const string SubtitleFile = "res://resources/film_b.srt";
    private const string FilmAlpha = "res://resources/film_alpha.webm";
    private const string ExportedScene = "res://scenes/test_gd.tscn";
    private const string Preset = "Windows Desktop";
    private const string NullError = "Cannot change to a null stream; use stop() to end the video.";
    private const string OpenError = "The film res://resources/missing.webm cannot be opened. The old film goes on.";
    private const string ShaderError = "The material of the transition is missing or has no texture_blit shader. A crossfade is used.";
    private static readonly string[] Renderers = ["forward_plus", "mobile", "gl_compatibility"];
    /// <summary>The tones of film_a, film_b and film_wide in Hz.</summary>
    private static readonly double[] Tones = [440.0, 1000.0, 1700.0];

    private readonly ErrorLog _log = new();
    private readonly AudioEffectCapture _capture = new();
    private double _time;
    /// <summary>The strength of one tone at full volume.</summary>
    private double _full = 1.0;
    /// <summary>The files that the checks wrote into user://.</summary>
    private readonly List<string> _saved = new();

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

    /// <summary>Writes down what the signals of one player say.</summary>
    private sealed class Watch
    {
        public readonly List<string> Events = new();
        public readonly List<VideoStream> Streams = new();
        public int Finished;
        public int PlayingChanges;

        public Watch(VideoStreamPlayer player)
        {
            player.StreamChanged += stream =>
            {
                Streams.Add(stream);
                Events.Add("stream_changed");
            };
            player.TransitionFinished += () => Events.Add("transition_finished");
            player.Finished += () => Finished++;
            player.PlayingChanged += _ => PlayingChanges++;
        }
    }

    /// <summary>A format of an extension: one green picture, no sound.</summary>
    private partial class SolidStream : VideoStream
    {
        public override VideoStreamPlayback _InstantiatePlayback() => new SolidPlayback();
    }

    private partial class SolidPlayback : VideoStreamPlayback
    {
        private readonly ImageTexture _texture;
        private bool _playing;
        private bool _paused;
        private double _position;

        public SolidPlayback()
        {
            var image = Image.CreateEmpty(width: 320, height: 180, useMipmaps: false, format: Image.Format.Rgba8);
            image.Fill(Colors.Green);
            _texture = ImageTexture.CreateFromImage(image);
        }

        public override void _Play() => _playing = true;

        public override void _Stop()
        {
            _playing = false;
            _position = 0.0;
        }

        public override bool _IsPlaying() => _playing;

        public override void _SetPaused(bool paused) => _paused = paused;

        public override bool _IsPaused() => _paused;

        public override double _GetLength() => 30.0;

        public override double _GetPlaybackPosition() => _position;

        public override void _Seek(double time) => _position = time;

        public override void _SetAudioTrack(int idx)
        {
        }

        public override Texture2D _GetTexture() => _texture;

        public override void _Update(double delta)
        {
            if (_playing && !_paused)
            {
                _position += delta;
            }
        }

        public override int _GetChannels() => 0;

        public override int _GetMixRate() => 0;
    }

    public override void _Process(double delta)
    {
        _time += delta;
    }

    protected override async Task RunTests()
    {
        ProcessMode = ProcessModeEnum.Always; // Goes on while a test pauses the game.
        OS.AddLogger(logger: _log);
        string[] args = OS.GetCmdlineUserArgs();
        string run = args.Length == 0 ? "" : args[0];
        Variant[] lists = ReadLists();
        UseLists(["", default, default]);
        if (run == "missing")
        {
            await TestMissingList();
        }
        else if (DisplayServer.GetName() != "headless")
        {
            GD.Print($"  renderer: {RenderingServer.GetCurrentRenderingMethod()}");
            await TestPictureInEveryFrame();
            await TestPictureThroughColor();
            await TestShaderPictures();
            await TestNoJump();
            await TestOldPictureStays();
            await TestEverySurface();
            await TestHalfTransparent();
        }
        else
        {
            AddBus();
            await MeasureFullVolume();
            TestFiles();
            await TestCall();
            await TestCut();
            await TestSoundOfAChange();
            await TestThroughColor();
            await TestSameFilm();
            await TestThirdFilm();
            await TestTurnedAround();
            await TestPause();
            await TestOtherCalls();
            await TestOldFilmEndsEarly();
            await TestNothingPlays();
            await TestSignals();
            await TestSubtitles();
            await TestSize();
            await TestErrors();
            await TestFormats();
            await TestSavedTransition();
            await TestProjectLists(lists);
            await TestOrderOfTheLists();
            TestFilmsByPath();
            TestSecondRunWithBrokenList();
            TestExport();
            TestInWindows();
            AudioServer.RemoveBus(AudioServer.GetBusIndex("Film"));
            foreach (string path in _saved)
            {
                DirAccess.RemoveAbsolute(path: path);
            }
        }
        ExpectEqual(_log.Take(), "", "no other error or warning");
        OS.RemoveLogger(logger: _log);
    }

    // REQ-47
    private void TestFiles()
    {
        var modes = new Dictionary<string, VideoStreamTransition.ModeEnum>
        {
            ["cut"] = VideoStreamTransition.ModeEnum.Cut,
            ["crossfade"] = VideoStreamTransition.ModeEnum.Crossfade,
            ["black"] = VideoStreamTransition.ModeEnum.FadeOutIn,
            ["wipe"] = VideoStreamTransition.ModeEnum.Shader,
        };
        foreach (var (fileName, mode) in modes)
        {
            ExpectEqual(TransitionFile(fileName).Mode, mode, $"REQ-47: {fileName}.tres loads with its mode");
        }
        ShaderMaterial material = TransitionFile("wipe").Material;
        Expect(material != null && material.Shader.GetMode() == Shader.Mode.TextureBlit, "REQ-47: wipe.tres has a texture_blit shader");
    }

    // REQ-15, REQ-16
    private async Task TestCall()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        var watch = new Watch(player);
        var film = GD.Load<VideoStream>(path: FilmB);
        ulong ticks = Time.GetTicksMsec();
        double start = _time;
        player.TransitionTo(stream: film);
        Expect(Time.GetTicksMsec() - ticks < 500, "REQ-15: one line changes the film, the script does not wait");
        Expect(player.IsTransitioning(), "REQ-15: the change runs after the call");
        await WaitUntil(() => !player.IsTransitioning());
        double seconds = _time - start;
        Expect(seconds > 0.8 && seconds < 1.4, $"REQ-16: without a transition and a list it takes one second (measured {seconds:F2})");
        Expect(player.Stream == film && watch.Events.Contains("transition_finished"), "REQ-15: the new film is there at the end");
        player.Stream = GD.Load<VideoStream>(path: FilmA);
        player.Play();
        player.TransitionTo(stream: film);
        await Wait(0.45);
        double[] tones = await Listen();
        Expect(IsCrossfade(tones[0], tones[1]), $"REQ-16: it is a crossfade ({tones[0]:F2} and {tones[1]:F2} in the middle)");
        player.Free();
    }

    // REQ-10
    private async Task TestCut()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        var watch = new Watch(player);
        var film = GD.Load<VideoStream>(path: FilmB);
        await Wait(0.2);
        player.TransitionTo(stream: film, transition: TransitionFile("cut"));
        Expect(player.Stream == film && player.IsPlaying(), "REQ-10: a cut starts the new film at once");
        await Wait(0.2);
        Expect(!player.IsTransitioning(), "REQ-10: and is over at once");
        ExpectEqual(watch.Events.Count(name => name == "transition_finished"), 1, "REQ-10: transition_finished comes once");
        double[] tones = await Listen();
        Expect(tones[0] < 0.1 && tones[1] > 0.8, $"REQ-10: only the new film is heard, at full volume ({tones[0]:F2} and {tones[1]:F2})");
        player.Free();
    }

    // REQ-11, REQ-13
    private async Task TestSoundOfAChange()
    {
        foreach (string fileName in new[] { "crossfade", "wipe" })
        {
            string requirement = fileName == "crossfade" ? "REQ-11" : "REQ-13";
            VideoStreamPlayer player = AddPlayer(FilmA);
            await Wait(0.2);
            double start = _time;
            player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile(fileName), 1.0));
            double[] tones = await Listen();
            Expect(tones[0] > 0.8 && tones[1] < 0.35, $"{requirement}: {fileName}, the old film is loud at the start ({tones[0]:F2} and {tones[1]:F2})");
            await Wait(0.45 - (_time - start));
            tones = await Listen();
            Expect(IsCrossfade(tones[0], tones[1]), $"{requirement}: {fileName}, both sounds are equally loud together in the middle ({tones[0]:F2} and {tones[1]:F2})");
            await WaitUntil(() => !player.IsTransitioning());
            double seconds = _time - start;
            Expect(seconds > 0.8 && seconds < 1.4, $"{requirement}: {fileName}, picture and sound take the duration (measured {seconds:F2})");
            await Wait(0.15);
            tones = await Listen();
            Expect(tones[0] < 0.1 && tones[1] > 0.8, $"{requirement}: {fileName}, only the new film is heard at the end ({tones[0]:F2} and {tones[1]:F2})");
            player.Free();
        }
    }

    // REQ-12
    private async Task TestThroughColor()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        VideoStream old = player.Stream;
        var watch = new Watch(player);
        var film = GD.Load<VideoStream>(path: FilmB);
        await Wait(0.2);
        double start = _time;
        player.TransitionTo(stream: film, transition: TransitionFile("black"));
        Expect(player.Stream == old && watch.Streams.Count == 0, "REQ-12: the old film goes on until only the color is visible");
        int together = 0;
        double changedAfter = -1.0;
        while (player.IsTransitioning() && _time - start < 3.0)
        {
            double[] tones = await Listen(0.05);
            if (tones[0] > 0.25 && tones[1] > 0.25)
            {
                together++;
            }
            if (changedAfter < 0.0 && watch.Streams.Count > 0)
            {
                changedAfter = _time - start;
            }
        }
        ExpectEqual(together, 0, "REQ-12: both films are never heard together");
        Expect(changedAfter > 0.35 && changedAfter < 0.8, $"REQ-12: the new film starts after the fade out (measured {changedAfter:F2})");
        double seconds = _time - start;
        Expect(seconds > 0.8 && seconds < 1.6, $"REQ-12: then it comes out of the color (measured {seconds:F2})");
        Expect(player.Stream == film, "REQ-12: the new film is there at the end");
        player.Free();
    }

    // REQ-17
    private async Task TestSameFilm()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        var watch = new Watch(player);
        await Wait(0.5);
        double positionBefore = player.StreamPosition;
        player.TransitionTo(stream: player.Stream);
        Expect(!player.IsTransitioning(), "REQ-17: the same film again is no change");
        await Wait(0.2);
        Expect(player.StreamPosition > positionBefore, "REQ-17: it goes on and does not start again");
        Expect(watch.Events.Count == 0, "REQ-17: no signal comes");
        var film = GD.Load<VideoStream>(path: FilmB);
        player.TransitionTo(stream: film, transition: Copy(TransitionFile("crossfade"), 1.0));
        await Wait(0.5);
        positionBefore = player.StreamPosition;
        player.TransitionTo(stream: film, transition: Copy(TransitionFile("crossfade"), 1.0));
        await Wait(0.1);
        Expect(player.StreamPosition > positionBefore, "REQ-17: asked for twice, the new film does not start again");
        await WaitUntil(() => !player.IsTransitioning(), 0.7);
        Expect(!player.IsTransitioning(), "REQ-17: and the change does not start again");
        ExpectEqual(watch.Streams.Count, 1, "REQ-17: stream_changed came once");
        player.Free();
    }

    // REQ-18
    private async Task TestThirdFilm()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        var third = GD.Load<VideoStream>(path: FilmWide);
        await Wait(0.2);
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 1.0));
        await Wait(0.4);
        player.TransitionTo(stream: third, transition: Copy(TransitionFile("crossfade"), 1.0));
        Expect(player.Stream == third && player.IsTransitioning(), "REQ-18: a third film starts a new change");
        await Wait(0.2);
        double[] tones = await Listen();
        Expect(tones[0] < 0.1 && tones[1] < 0.1, $"REQ-18: both films before are silent ({tones[0]:F2} and {tones[1]:F2})");
        Expect(tones[2] > 0.15, $"REQ-18: the third film is heard ({tones[2]:F2})");
        await WaitUntil(() => !player.IsTransitioning());
        Expect(player.Stream == third && !player.IsTransitioning(), "REQ-18: the change ends at the third film");
        player.Free();
    }

    // REQ-19
    private async Task TestTurnedAround()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        VideoStream old = player.Stream;
        await Wait(0.2);
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 1.0));
        await Wait(0.6);
        double start = _time;
        player.TransitionTo(stream: old, transition: Copy(TransitionFile("crossfade"), 1.0));
        double[] tones = await Listen(0.05);
        Expect(tones[0] < 0.85 && tones[1] > 0.5, $"REQ-19: the sound goes back from where it is ({tones[0]:F2} and {tones[1]:F2})");
        await WaitUntil(() => !player.IsTransitioning());
        double seconds = _time - start;
        Expect(seconds > 0.35 && seconds < 0.85, $"REQ-19: it runs backwards as long as it ran (measured {seconds:F2})");
        Expect(player.Stream == old && player.StreamPosition > 0.9, $"REQ-19: the old film was never stopped (at {player.StreamPosition:F2} s)");
        player.Free();
    }

    // REQ-20
    private async Task TestPause()
    {
        foreach (string kind in new[] { "the player", "the game" })
        {
            VideoStreamPlayer player = AddPlayer(FilmA);
            await Wait(0.2);
            player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 1.0));
            await Wait(0.4);
            Pause(player, kind, true);
            await Wait(0.2);
            double positionPaused = player.StreamPosition;
            await Wait(0.6);
            double[] tones = await Listen();
            Expect(player.IsTransitioning(), $"REQ-20: the change stands still while {kind} is paused");
            ExpectEqual(player.StreamPosition, positionPaused, $"REQ-20: the film too, {kind}");
            Expect(tones[0] < 0.05 && tones[1] < 0.05, $"REQ-20: and both sounds, {kind}");
            double start = _time;
            Pause(player, kind, false);
            await Wait(0.1);
            tones = await Listen(0.05);
            Expect(tones[0] > 0.3 && tones[1] > 0.3, $"REQ-20: both sounds go on, {kind} ({tones[0]:F2} and {tones[1]:F2})");
            await WaitUntil(() => !player.IsTransitioning());
            double seconds = _time - start;
            Expect(seconds > 0.35 && seconds < 0.9, $"REQ-20: the change goes on from the same point, {kind} (rest {seconds:F2} s)");
            player.Free();
        }
        VideoStreamPlayer always = AddPlayer(FilmA);
        always.ProcessMode = ProcessModeEnum.Always;
        GetTree().Paused = true;
        always.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 0.5));
        await Wait(0.8);
        Expect(!always.IsTransitioning(), "REQ-20: a player that always runs plays on in a paused game");
        GetTree().Paused = false;
        always.Free();
    }

    // REQ-22
    private async Task TestOtherCalls()
    {
        foreach (string callName in new[] { "stop()", "play()", "stream_position", "stream", "leaving the scene" })
        {
            VideoStreamPlayer player = AddPlayer(FilmA);
            await Wait(0.2);
            player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 1.0));
            await Wait(0.3);
            switch (callName)
            {
                case "stop()":
                    player.Stop();
                    break;
                case "play()":
                    player.Play();
                    break;
                case "stream_position":
                    player.StreamPosition = 0.5;
                    break;
                case "stream":
                    player.Stream = GD.Load<VideoStream>(path: FilmWide);
                    break;
                default:
                    RemoveChild(player);
                    break;
            }
            await Wait(0.2);
            double[] tones = await Listen();
            Expect(!player.IsTransitioning(), $"REQ-22: {callName} ends the change");
            Expect(tones[0] < 0.05, $"REQ-22: after {callName} no sound of the old film stays ({tones[0]:F2})");
            if (callName == "play()" || callName == "stream_position")
            {
                Expect(tones[1] > 0.8, $"REQ-22: after {callName} only the new film counts, at full volume ({tones[1]:F2})");
            }
            else
            {
                Expect(tones[1] < 0.05, $"REQ-22: after {callName} no sound of the new film stays ({tones[1]:F2})");
            }
            player.Free();
        }
    }

    // REQ-23
    private async Task TestOldFilmEndsEarly()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        player.Loop = false;
        var watch = new Watch(player);
        await WaitUntil(() => player.StreamPosition >= 1.7);
        double start = _time;
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 1.0));
        await Wait(0.6);
        Expect(player.IsTransitioning() && player.IsPlaying(), "REQ-23: the change goes on after the old film ended");
        await WaitUntil(() => !player.IsTransitioning());
        double seconds = _time - start;
        Expect(seconds > 0.8 && seconds < 1.4, $"REQ-23: it takes its whole duration (measured {seconds:F2})");
        ExpectEqual(watch.Finished, 0, "REQ-23: finished is not emitted for the old film");
        player.Free();
    }

    // REQ-24
    private async Task TestNothingPlays()
    {
        VideoStreamPlayer player = AddPlayer("");
        var watch = new Watch(player);
        var film = GD.Load<VideoStream>(path: FilmB);
        player.TransitionTo(stream: film, transition: TransitionFile("black"));
        Expect(player.Stream == film && player.IsPlaying(), "REQ-24: with nothing playing the new film starts without a wait");
        Expect(watch.Streams.Count == 1 && watch.Streams[0] == film, "REQ-24: stream_changed comes at once");
        await WaitUntil(() => !player.IsTransitioning());
        Expect(!player.IsTransitioning(), "REQ-24: the change ends");
        player.Free();
    }

    // REQ-25
    private async Task TestSignals()
    {
        foreach (string fileName in new[] { "cut", "crossfade", "black" })
        {
            VideoStreamPlayer player = AddPlayer(FilmA);
            var watch = new Watch(player);
            await Wait(0.2);
            player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: TransitionFile(fileName));
            bool alwaysPlaying = player.IsPlaying();
            double end = _time + 3.0;
            while (player.IsTransitioning() && _time < end)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                alwaysPlaying = alwaysPlaying && player.IsPlaying();
            }
            await Wait(0.1);
            ExpectEqual(string.Join(", ", watch.Events), "stream_changed, transition_finished", $"REQ-25: {fileName}, the start of the new film and the end of the change, once each");
            Expect(alwaysPlaying && watch.PlayingChanges == 0 && watch.Finished == 0, $"REQ-25: {fileName}, the player counts as playing all the time");
            player.Free();
        }
    }

    // REQ-7
    private async Task TestSubtitles()
    {
        var film = GD.Load<VideoStream>(path: FilmB);
        film.SubtitlePath = SubtitleFile;
        VideoStreamPlayer player = AddPlayer(FilmA);
        var texts = new List<string>();
        var subtitles = new SubtitlePlayer();
        subtitles.SegmentStarted += segment => texts.Add(segment.Text);
        AddChild(subtitles);
        subtitles.SyncNode = subtitles.GetPathTo(player);
        await Wait(0.2);
        player.TransitionTo(stream: film, transition: TransitionFile("black"));
        await Wait(0.2);
        Expect(texts.Count == 0, "REQ-7: no subtitle of the new film during the fade out");
        await WaitUntil(() => player.Stream == film);
        await Wait(0.1);
        Expect(player.IsTransitioning(), "REQ-7: the change is still running");
        ExpectEqual(string.Join(", ", texts), "Film B", "REQ-7: from the start of the new film on, its subtitles are shown");
        film.SubtitlePath = "";
        subtitles.Free();
        player.Free();
    }

    // REQ-37
    private async Task TestSize()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = AddPlayer(FilmA);
        player.TargetTexture = screen;
        player.OutputMode = VideoStreamPlayer.OutputModeEnum.DirectAndTexture; // A player that does not draw itself has no size.
        await Wait(0.2);
        ExpectEqual(player.GetCombinedMinimumSize(), new Vector2(320, 180), "REQ-37: the size of the old film");
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmWide), transition: Copy(TransitionFile("crossfade"), 1.0));
        await Wait(0.3);
        Expect(player.IsTransitioning(), "REQ-37: the change is running");
        ExpectEqual(player.GetCombinedMinimumSize(), new Vector2(320, 136), "REQ-37: the size of the new film counts for the player");
        ExpectEqual(screen.GetSize(), new Vector2(320, 136), "REQ-37: and for the texture");
        player.Free();
    }

    // REQ-39
    private async Task TestErrors()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        VideoStream old = player.Stream;
        await Wait(0.2);
        ExpectEqual(_log.Take(), "", "no error until here");

        AnnounceError("a null stream");
        player.TransitionTo(stream: null);
        Expect(_log.Take().Contains(NullError), "REQ-39: no film gives its error");
        Expect(player.Stream == old && player.IsPlaying() && !player.IsTransitioning(), "REQ-39: the old film goes on without a film");

        AnnounceError("a film that cannot be opened");
        var broken = new VideoStreamWebm { File = "res://resources/missing.webm" };
        player.TransitionTo(stream: broken);
        Expect(_log.Take().Contains(OpenError), "REQ-39: a broken file gives its error");
        double positionBefore = player.StreamPosition;
        await Wait(0.2);
        Expect(player.Stream == old && !player.IsTransitioning() && player.StreamPosition > positionBefore, "REQ-39: the old film goes on with a broken file");

        var canvasShader = new Shader { Code = "shader_type canvas_item;" };
        var canvasMaterial = new ShaderMaterial { Shader = canvasShader };
        foreach (ShaderMaterial material in new[] { null, canvasMaterial })
        {
            string kind = material == null ? "without a material" : "with a canvas_item shader";
            VideoStreamTransition wrong = Copy(TransitionFile("wipe"), 1.0);
            wrong.Material = material;
            player.Stream = old;
            player.Play();
            await Wait(0.2);
            AnnounceError("a shader transition " + kind);
            player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: wrong);
            Expect(_log.Take().Contains(ShaderError), $"REQ-39: {kind} gives its error");
            await Wait(0.45);
            double[] tones = await Listen();
            Expect(player.IsTransitioning() && IsCrossfade(tones[0], tones[1]), $"REQ-39: {kind} a crossfade is used ({tones[0]:F2} and {tones[1]:F2})");
            await WaitUntil(() => !player.IsTransitioning());
        }

        var transition = new VideoStreamTransition();
        foreach (string property in new[] { "duration", "fade_in_duration", "fade_out_duration" })
        {
            foreach (double value in new[] { -1.0, double.NaN })
            {
                AnnounceError($"{property} = {value}");
                transition.Set(property, value);
                Expect(_log.Take() != "" && transition.Get(property).AsDouble() == 1.0, $"REQ-39: {property} = {value} gives an error and changes nothing");
            }
        }
        AnnounceError("mode = 99");
        transition.Set("mode", 99);
        Expect(_log.Take() != "" && transition.Mode == VideoStreamTransition.ModeEnum.Crossfade, "REQ-39: an unknown mode gives an error and changes nothing");
        player.Free();
    }

    // REQ-48
    private async Task TestFormats()
    {
        var solid = new SolidStream();
        var webm = GD.Load<VideoStream>(path: FilmA);
        var ogv = GD.Load<VideoStream>(path: FilmOgv);
        var other = GD.Load<VideoStream>(path: FilmB);
        (VideoStream From, VideoStream To, string Name)[] changes =
        [
            (webm, ogv, "WebM to Ogg Theora"),
            (ogv, other, "Ogg Theora to WebM"),
            (webm, solid, "WebM to a format of an extension"),
            (solid, other, "a format of an extension to WebM"),
        ];
        foreach (var (from, to, name) in changes)
        {
            VideoStreamPlayer player = AddPlayer("");
            player.Stream = from;
            player.Play();
            await Wait(0.2);
            player.TransitionTo(stream: to, transition: Copy(TransitionFile("crossfade"), 0.5));
            bool started = player.IsTransitioning();
            await WaitUntil(() => !player.IsTransitioning());
            Expect(started && !player.IsTransitioning() && player.Stream == to && player.IsPlaying(), $"REQ-48: {name}");
            player.Free();
        }
        ExpectEqual(_log.Take(), "", "REQ-48: no error with another format");
    }

    // REQ-9
    private async Task TestSavedTransition()
    {
        var transition = new VideoStreamTransition
        {
            Mode = VideoStreamTransition.ModeEnum.FadeOutIn,
            Duration = 0.125f,
            FadeOutDuration = 0.25f,
            FadeInDuration = 0.5f,
            Color = new Color(0.25f, 0.5f, 0.125f, 1.0f),
        };
        var saved = ResourceLoader.Load<VideoStreamTransition>(path: Save(transition, "saved"), cacheMode: ResourceLoader.CacheMode.Ignore);
        Expect(saved != transition && saved.Mode == transition.Mode && saved.Duration == 0.125f && saved.FadeOutDuration == 0.25f && saved.FadeInDuration == 0.5f && saved.Color == transition.Color, "REQ-9: the file keeps how one film turns into the next");
        foreach (var (from, to) in new[] { (FilmA, FilmB), (FilmB, FilmOgv) })
        {
            VideoStreamPlayer player = AddPlayer(from);
            VideoStream old = player.Stream;
            var film = GD.Load<VideoStream>(path: to);
            await Wait(0.2);
            double start = _time;
            player.TransitionTo(stream: film, transition: saved);
            bool throughColor = player.Stream == old && player.IsTransitioning();
            await WaitUntil(() => !player.IsTransitioning());
            double seconds = _time - start;
            Expect(throughColor && player.Stream == film && seconds > 0.55 && seconds < 1.1, $"REQ-9: the file is used from {from.GetFile()} to {to.GetFile()} (measured {seconds:F2} s)");
            player.Free();
        }
    }

    // REQ-26, REQ-27, REQ-49: the lists of project.godot. The one for the web and phones has no rule, so
    // the rule for film_wide (a crossfade) tells both apart: without it the change goes through black.
    private async Task TestProjectLists(Variant[] lists)
    {
        UseLists(lists);
        bool weak = OS.HasFeature(tagName: "web") || OS.HasFeature(tagName: "mobile");
        VideoStreamPlayer[] players = [AddPlayer(FilmA), AddPlayer(FilmA)];
        for (int i = 0; i < players.Length; i++)
        {
            ExpectEqual(await KindOfChange(players[i], FilmB), "color", $"REQ-26: player {i + 1} uses the list of the project without a script");
            ExpectEqual(await KindOfChange(players[i], FilmWide), weak ? "color" : "mix", $"REQ-49: player {i + 1} uses the list that fits this platform");
        }
        VideoStreamPlayer own = players[0];
        own.Transitions = GD.Load<VideoStreamTransitions>(path: "res://resources/tv_channels.tres");
        ExpectEqual(await KindOfChange(own, FilmB), "cut", "REQ-27: the rule of the own list of one player");
        ExpectEqual(await KindOfChange(own, FilmOgv), "mix", "REQ-27: the general transition of its own list");
        ExpectEqual(await KindOfChange(players[1], FilmOgv), "color", "REQ-27: the other player keeps the list of the project");
        foreach (VideoStreamPlayer player in players)
        {
            player.Free();
        }
        UseLists(["", default, default]);
    }

    // REQ-28: each transition takes its own number of seconds. Each step takes away the one that counted before.
    private async Task TestOrderOfTheLists()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        var own = new VideoStreamTransitions { DefaultTransition = Copy(TransitionFile("crossfade"), 5.0) };
        own.AddRule(rule: Rule("", FilmB, Copy(TransitionFile("crossfade"), 3.0))); // Less close than the rule of the project.
        player.Transitions = own;
        var project = new VideoStreamTransitions { DefaultTransition = Copy(TransitionFile("crossfade"), 6.0) };
        project.AddRule(rule: Rule(FilmA, FilmB, Copy(TransitionFile("crossfade"), 4.0)));
        string path = Save(project, "order");
        ProjectSettings.SetSetting(ListSetting, path);
        project = GD.Load<VideoStreamTransitions>(path: path);

        Engine.TimeScale = 5.0; // Changes of several seconds in a short time.
        ExpectEqual(await SecondsOfChange(player, Copy(TransitionFile("crossfade"), 2.0)), 2, "REQ-28: first the transition in the call");
        ExpectEqual(await SecondsOfChange(player), 3, "REQ-28: then the rule of the player");
        own.RemoveRule(index: 0);
        ExpectEqual(await SecondsOfChange(player), 4, "REQ-28: then the rule of the project");
        project.RemoveRule(index: 0);
        ExpectEqual(await SecondsOfChange(player), 5, "REQ-28: then the general transition of the player");
        player.Transitions = null;
        ExpectEqual(await SecondsOfChange(player), 6, "REQ-28: then the general transition of the project");
        Engine.TimeScale = 1.0;
        ProjectSettings.SetSetting(ListSetting, "");
        player.Free();
    }

    // REQ-31
    private void TestFilmsByPath()
    {
        const string filmPath = "user://video_transitions_cs_film.webm";
        ExpectEqual(DirAccess.CopyAbsolute(from: FilmB, to: filmPath), Error.Ok, $"the film is copied to {filmPath}");
        _saved.Add(filmPath);
        var list = new VideoStreamTransitions();
        VideoStreamTransitionRule rule = Rule("", filmPath, TransitionFile("cut"));
        list.AddRule(rule: rule);
        var saved = ResourceLoader.Load<VideoStreamTransitions>(path: Save(list, "films"), cacheMode: ResourceLoader.CacheMode.Ignore);
        Expect(saved.Rules.Count == 1 && !ResourceLoader.HasCached(path: filmPath), "REQ-31: opening the list opens no film");
        var film = GD.Load<VideoStream>(path: filmPath);
        Expect(ResourceLoader.HasCached(path: filmPath) && saved.FindRule(from: null, to: film) != null, "REQ-31: the film of the rule is opened only by me, and the rule fits it");

        long id = ResourceUid.CreateId();
        ResourceUid.AddId(id: id, path: "res://films/before.webm");
        rule.ToPath = ResourceUid.IdToText(id: id);
        Expect(list.FindRule(from: null, to: Film("res://films/before.webm")) == rule, "REQ-31: a rule names a film by uid://");
        ResourceUid.SetId(id: id, path: "res://films/moved/after.webm");
        Expect(list.FindRule(from: null, to: Film("res://films/moved/after.webm")) == rule, "REQ-31: a film that moved to another folder is still found");
        ResourceUid.RemoveId(id: id);
    }

    // REQ-45: a second run, so a broken list cannot reach the other checks.
    private void TestSecondRunWithBrokenList()
    {
        string text = RunAgain("REQ-45", ["--path", ProjectSettings.GlobalizePath(path: "res://"), Scene, "++", "missing"]);
        Expect(text.Contains("PASS  REQ-45") && !text.Contains("FAIL  "), "REQ-45: a missing or broken list of the project gives one error and changes work as without it");
    }

    private async Task TestMissingList()
    {
        var film = GD.Load<VideoStream>(path: FilmB);
        foreach (string broken in new[] { "res://resources/missing.tres", "res://resources/black.tres" })
        {
            ProjectSettings.SetSetting(ListSetting, broken);
            VideoStreamPlayer player = AddPlayer(FilmA);
            VideoStreamPlayer other = AddPlayer(FilmA);
            VideoStream old = player.Stream;
            await Wait(0.2);
            ExpectEqual(_log.Take(), "", $"REQ-45: {broken.GetFile()}, no error before the first change");
            AnnounceError($"the list {broken} cannot be used");
            double start = _time;
            player.TransitionTo(stream: film);
            other.TransitionTo(stream: film);
            string error = _log.Take();
            Expect(error.Split(broken).Length == 2 && !error.Contains('\n'), $"REQ-45: {broken.GetFile()}, one error that names the file (got: {error})");
            await Wait(0.2);
            Expect(player.Stream == film && player.Stream != old && player.IsTransitioning(), $"REQ-45: {broken.GetFile()}, both films play as without a list");
            await WaitUntil(() => !player.IsTransitioning() && !other.IsTransitioning());
            double seconds = _time - start;
            Expect(seconds > 0.8 && seconds < 1.4, $"REQ-45: {broken.GetFile()}, a crossfade of one second (measured {seconds:F2})");
            player.Transitions = GD.Load<VideoStreamTransitions>(path: "res://resources/tv_channels.tres");
            ExpectEqual(await KindOfChange(player, FilmB), "cut", $"REQ-45: {broken.GetFile()}, the own list of a player still counts");
            player.Free();
            other.Free();
        }
        ProjectSettings.SetSetting(ListSetting, "");
    }

    // REQ-46: the preset exports only test_gd.tscn (export_presets.cfg). That scene then runs from the pack.
    private void TestExport()
    {
        string pack = ProjectSettings.GlobalizePath(path: "user://video_transitions_cs.pck");
        if (FileAccess.FileExists(path: pack))
        {
            DirAccess.RemoveAbsolute(path: pack);
        }
        var output = new Godot.Collections.Array();
        OS.Execute(path: OS.GetExecutablePath(), arguments: ["--headless", "--path", ProjectSettings.GlobalizePath(path: "res://"), "--export-pack", Preset, pack], output: output, readStderr: true);
        if (!Expect(FileAccess.FileExists(path: pack), "REQ-46: the project is exported with only the test scene"))
        {
            GD.Print(output[0].AsString());
            return;
        }
        _saved.Add(pack);
        // Not from the project folder: a file that the pack lacks would be read from the disk there.
        string text = RunAgain("REQ-46", ["--path", OS.GetUserDataDir(), "--main-pack", pack, ExportedScene, "++", "exported"]);
        Expect(text.Contains("PASS  REQ-46: the exported game has the list") && !text.Contains("FAIL  "), "REQ-46: the exported game has the list although I export only one scene");
    }

    // REQ-2, REQ-12, REQ-13, REQ-18, REQ-19, REQ-23, REQ-36, REQ-37, REQ-38
    private void TestInWindows()
    {
        foreach (string renderer in Renderers)
        {
            string[] args = ["--rendering-method", renderer, "--audio-driver", "Dummy", "--path", ProjectSettings.GlobalizePath("res://"), Scene];
            var output = new Godot.Collections.Array();
            int code = OS.Execute(OS.GetExecutablePath(), args, output, true);
            string text = output[0].AsString();
            GD.Print(text);
            ExpectEqual(code, 0, $"REQ-2: all picture checks pass in a window with {renderer}");
            Expect(text.Contains("renderer: " + renderer), $"REQ-2: the window uses {renderer}");
            Expect(!text.Contains("ERROR:"), $"REQ-2: {renderer}, no error in the console of the window");
        }
    }

    // REQ-2
    private async Task TestPictureInEveryFrame()
    {
        foreach (string fileName in new[] { "cut", "crossfade", "black", "wipe" })
        {
            foreach (var (from, to) in new[] { (FilmA, FilmB), (FilmB, FilmOgv) })
            {
                var screen = new DrawableTexture2D();
                VideoStreamPlayer player = await AddShownPlayer(from, screen);
                player.TransitionTo(stream: GD.Load<VideoStream>(path: to), transition: Copy(TransitionFile(fileName), 0.2));
                int frames = 0;
                int empty = 0;
                int after = 0;
                double end = _time + 3.0;
                while (after < 5 && _time < end)
                {
                    Image image = await NextPicture(screen);
                    frames++;
                    if (!IsOpaque(image))
                    {
                        empty++;
                    }
                    if (!player.IsTransitioning())
                    {
                        after++;
                    }
                }
                Expect(after == 5 && empty == 0, $"REQ-2: {from.GetFile()} to {to.GetFile()}, {fileName}: a picture in every frame ({empty} of {frames} empty)");
                player.Free();
            }
        }
    }

    // REQ-12
    private async Task TestPictureThroughColor()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = await AddShownPlayer(FilmA, screen);
        VideoStreamTransition throughRed = Copy(TransitionFile("black"), 0.8);
        throughRed.Color = Colors.Red;
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: throughRed);
        bool redAtStart = IsRed(await NextPicture(screen));
        int redFrames = 0;
        double end = _time + 3.0;
        while (player.IsTransitioning() && _time < end)
        {
            if (IsRed(await NextPicture(screen)))
            {
                redFrames++;
            }
        }
        Expect(!redAtStart && redFrames > 0, $"REQ-12: the old picture turns into the color ({redFrames} frames of only the color)");
        Expect(!IsRed(await NextPicture(screen)), "REQ-12: the new film comes out of it");
        player.Free();
    }

    // REQ-13
    private async Task TestShaderPictures()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = await AddShownPlayer(FilmA, screen);
        // Left half: the progress. Right half: how much both pictures differ.
        VideoStreamTransition probe = Probe("UV.x < 0.5 ? vec4(progress, 0.0, 0.0, 1.0) : vec4(abs(texture(old_picture, UV).rgb - texture(new_picture, UV).rgb), 1.0)", 1.0);
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: probe);
        var values = new List<float>();
        float difference = 0f;
        double end = _time + 3.0;
        while (player.IsTransitioning() && _time < end)
        {
            Image image = await NextPicture(screen);
            if (!player.IsTransitioning())
            {
                break;
            }
            values.Add(image.GetPixel(10, 90).R);
            for (int x = 170; x < 320; x += 10)
            {
                difference = Mathf.Max(difference, image.GetPixel(x, 90).Luminance);
            }
        }
        Expect(values.Count > 5 && values.SequenceEqual(values.OrderBy(value => value)) && values[0] < 0.35f && values[^1] > 0.65f, "REQ-13: the shader gets a progress that rises from 0 to 1");
        Expect(difference > 0.2f, $"REQ-13: the shader gets two different pictures ({difference:F2})");
        player.Free();
    }

    // REQ-18, REQ-19
    private async Task TestNoJump()
    {
        foreach (string kind in new[] { "a third film", "turned around" })
        {
            var screen = new DrawableTexture2D();
            VideoStreamPlayer player = await AddShownPlayer(FilmA, screen);
            VideoStream old = player.Stream;
            player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Copy(TransitionFile("crossfade"), 1.0));
            await Wait(0.5);
            player.SpeedScale = 0f; // Films and change stand still: only a jump can change the picture.
            await NextPicture(screen);
            Image before = await NextPicture(screen);
            VideoStream next = kind == "turned around" ? old : GD.Load<VideoStream>(path: FilmWide);
            player.TransitionTo(stream: next, transition: Copy(TransitionFile("crossfade"), 1.0));
            for (int i = 0; i < 3; i++)
            {
                await NextPicture(screen);
            }
            Image after = await NextPicture(screen);
            if (after.GetSize() != before.GetSize())
            {
                after.Resize(before.GetWidth(), before.GetHeight());
            }
            float difference = Difference(before, after);
            string requirement = kind == "turned around" ? "REQ-19" : "REQ-18";
            Expect(difference < 0.05f, $"{requirement}: {kind}, the picture does not jump (difference {difference:F3})");
            player.Free();
        }
    }

    // REQ-23, REQ-37
    private async Task TestOldPictureStays()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = await AddShownPlayer(FilmA, screen);
        player.Loop = false;
        await WaitUntil(() => player.StreamPosition >= 1.7);
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmWide), transition: Probe("texture(old_picture, UV)", 1.0));
        await Wait(0.7);
        Image image = await NextPicture(screen);
        Expect(player.IsTransitioning() && CountColors(image) > 3, "REQ-23: the last picture of the old film stays");
        Expect(image.GetSize() == new Vector2I(320, 136) && IsOpaque(image), "REQ-37: the old picture is stretched to the size of the new film");
        player.Free();
    }

    // REQ-36: red left of the progress, blue right of it, on the player and on everything that shows its texture.
    private async Task TestEverySurface()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = await AddShownPlayer(FilmA, screen);
        player.OutputMode = VideoStreamPlayer.OutputModeEnum.DirectAndTexture;
        player.Expand = true;
        player.Size = new Vector2(320, 180);
        var picture = new TextureRect
        {
            Texture = screen,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Position = new Vector2(400, 0),
            Size = new Vector2(320, 180),
        };
        AddChild(picture);
        var camera = new Camera3D { Position = new Vector3(0, 0, 5) };
        AddChild(camera);
        var sprite = new Sprite3D { Texture = screen, PixelSize = 0.01f, Position = new Vector3(0, -1.5f, 0) };
        AddChild(sprite);

        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: Probe("UV.x < progress ? vec4(1.0, 0.0, 0.0, 1.0) : vec4(0.0, 0.0, 1.0, 1.0)", 1.0));
        await Wait(0.5);
        player.SpeedScale = 0f; // The change stands still in the middle.
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        Image image = GetViewport().GetTexture().GetImage();
        (string Name, Vector2 Left, Vector2 Right)[] surfaces =
        [
            ("the player", new Vector2(48, 90), new Vector2(272, 90)),
            ("a TextureRect", new Vector2(448, 90), new Vector2(672, 90)),
            ("a Sprite3D", camera.UnprojectPosition(worldPoint: new Vector3(-1.1f, -1.5f, 0)), camera.UnprojectPosition(worldPoint: new Vector3(1.1f, -1.5f, 0))),
        ];
        foreach (var (name, leftPoint, rightPoint) in surfaces)
        {
            Color left = image.GetPixelv((Vector2I)leftPoint);
            Color right = image.GetPixelv((Vector2I)rightPoint);
            Expect(player.IsTransitioning() && left.R > 0.8f && left.B < 0.2f && right.B > 0.8f && right.R < 0.2f, $"REQ-36: the change is on {name} (left {left}, right {right})");
        }
        sprite.Free();
        camera.Free();
        picture.Free();
        player.Free();
    }

    // REQ-38: the film is red with an alpha of 0.5.
    private async Task TestHalfTransparent()
    {
        foreach (string kind in new[] { "a crossfade", "a transparent color" })
        {
            var screen = new DrawableTexture2D();
            VideoStreamPlayer player = await AddShownPlayer(FilmAlpha, screen);
            var other = new VideoStreamWebm { File = FilmAlpha };
            VideoStreamTransition transition = Copy(TransitionFile(kind == "a crossfade" ? "crossfade" : "black"), 1.0);
            transition.Color = Colors.Transparent;
            player.TransitionTo(stream: other, transition: transition);
            int frames = 0;
            bool red = true;
            float lowest = 1f;
            float highest = 0f;
            double end = _time + 3.0;
            while (player.IsTransitioning() && _time < end)
            {
                Color pixel = (await NextPicture(screen)).GetPixel(160, 90);
                frames++;
                lowest = Mathf.Min(lowest, pixel.A);
                highest = Mathf.Max(highest, pixel.A);
                if (pixel.A > 0.05f && (pixel.R < 0.9f || pixel.G > 0.1f || pixel.B > 0.1f))
                {
                    red = false;
                }
            }
            Expect(frames > 5 && red && highest < 0.56f, $"REQ-38: with {kind} the color stays and the film gets no more opaque (alpha {lowest:F2} to {highest:F2})");
            if (kind == "a crossfade")
            {
                Expect(lowest > 0.44f, $"REQ-38: with a crossfade the alpha stays (lowest {lowest:F2})");
            }
            else
            {
                Expect(lowest < 0.2f, $"REQ-38: through a transparent color the alpha falls (lowest {lowest:F2})");
            }
            Color after = (await NextPicture(screen)).GetPixel(160, 90);
            Expect(after.R > 0.9f && Mathf.Abs(after.A - 0.5f) < 0.06f, $"REQ-38: after {kind} the new film is half transparent red ({after})");
            player.Free();
        }
    }

    /// <summary>Runs this project again and returns its console.</summary>
    private string RunAgain(string requirement, string[] args)
    {
        var output = new Godot.Collections.Array();
        int code = OS.Execute(path: OS.GetExecutablePath(), arguments: ["--headless", .. args], output: output, readStderr: true);
        string text = output[0].AsString();
        GD.Print(text);
        ExpectEqual(code, 0, $"{requirement}: the second run \"{args[^1]}\" ends without a failed check");
        return text;
    }

    /// <summary>The list of the project setting and its overrides for the web and for phones.</summary>
    private static Variant[] ReadLists() =>
    [
        ProjectSettings.GetSetting(name: ListSetting, defaultValue: ""),
        ProjectSettings.GetSetting(name: ListSetting + ".web"),
        ProjectSettings.GetSetting(name: ListSetting + ".mobile"),
    ];

    /// <summary>Sets them. An override that is null is removed: an override wins over the setting.</summary>
    private static void UseLists(Variant[] lists)
    {
        ProjectSettings.SetSetting(ListSetting, lists[0]);
        ProjectSettings.SetSetting(ListSetting + ".web", lists[1]);
        ProjectSettings.SetSetting(ListSetting + ".mobile", lists[2]);
    }

    /// <summary>How the change from film_a looks after 0.2 s: "cut" is over, "color" still has the old film, "mix" plays both.</summary>
    private async Task<string> KindOfChange(VideoStreamPlayer player, string film)
    {
        player.Stream = GD.Load<VideoStream>(path: FilmA);
        player.Play();
        await Wait(0.2);
        VideoStream old = player.Stream;
        player.TransitionTo(stream: GD.Load<VideoStream>(path: film));
        await Wait(0.2);
        if (!player.IsTransitioning())
        {
            return player.Stream == old ? "none" : "cut";
        }
        return player.Stream == old ? "color" : "mix";
    }

    /// <summary>Whole seconds of a change from film_a to film_b.</summary>
    private async Task<int> SecondsOfChange(VideoStreamPlayer player, VideoStreamTransition transition = null)
    {
        player.Stream = GD.Load<VideoStream>(path: FilmA);
        player.Play();
        await Wait(0.2);
        double start = _time;
        player.TransitionTo(stream: GD.Load<VideoStream>(path: FilmB), transition: transition);
        await WaitUntil(() => !player.IsTransitioning(), 10.0);
        return Mathf.RoundToInt(_time - start);
    }

    private static VideoStreamTransitionRule Rule(string fromPath, string toPath, VideoStreamTransition transition) =>
        new() { FromPath = fromPath, ToPath = toPath, Transition = transition };

    /// <summary>A film made in a script. A rule finds it by its file, which is never opened here.</summary>
    private static VideoStream Film(string path) => new VideoStreamWebm { File = path };

    private string Save(Resource resource, string fileName)
    {
        string path = $"user://video_transitions_cs_{fileName}.tres";
        ExpectEqual(ResourceSaver.Save(resource: resource, path: path), Error.Ok, $"{path} is saved");
        _saved.Add(path);
        return path;
    }

    private void AddBus()
    {
        AudioServer.AddBus();
        int bus = AudioServer.BusCount - 1;
        AudioServer.SetBusName(bus, "Film");
        AudioServer.AddBusEffect(bus, _capture);
    }

    private async Task MeasureFullVolume()
    {
        VideoStreamPlayer player = AddPlayer(FilmA);
        await Wait(0.4);
        double[] tones = await Listen();
        _full = tones[0];
        Expect(_full > 0.02, $"the sound of the films can be measured ({_full:F3})");
        player.Free();
    }

    /// <summary>
    /// The strength of the three tones on the bus of the films, 1.0 is full volume. Without a sound card the engine mixes
    /// 4096 frames (0.09 s) at once: a shorter time can pass without any sound data, so this waits for the next block.
    /// </summary>
    private async Task<double[]> Listen(double seconds = 0.1)
    {
        _capture.ClearBuffer();
        await Wait(seconds);
        await WaitUntil(() => _capture.GetFramesAvailable() > 0, 1.0);
        if (_capture.GetFramesAvailable() == 0)
        {
            Expect(false, "the bus of the films delivers sound data");
        }
        Vector2[] frames = _capture.GetBuffer(_capture.GetFramesAvailable());
        var result = new double[Tones.Length];
        for (int t = 0; t < Tones.Length; t++)
        {
            double step = Math.Tau * Tones[t] / AudioServer.GetMixRate();
            double real = 0.0;
            double imaginary = 0.0;
            for (int i = 0; i < frames.Length; i++)
            {
                real += frames[i].X * Math.Cos(step * i);
                imaginary += frames[i].X * Math.Sin(step * i);
            }
            result[t] = 2.0 * Math.Sqrt(real * real + imaginary * imaginary) / Math.Max(frames.Length, 1) / _full;
        }
        return result;
    }

    /// <summary>Equal loudness: both are audible, and their powers add up to one film. A linear fade gives 0.5 in the middle.</summary>
    private static bool IsCrossfade(double old, double next)
    {
        double power = old * old + next * next;
        return old > 0.4 && next > 0.4 && power > 0.75 && power < 1.25;
    }

    private static VideoStreamTransition TransitionFile(string fileName) => GD.Load<VideoStreamTransition>(path: $"res://resources/{fileName}.tres");

    /// <summary>A copy of a transition that takes the given seconds in every mode.</summary>
    private static VideoStreamTransition Copy(VideoStreamTransition source, double seconds)
    {
        var transition = (VideoStreamTransition)source.Duplicate();
        transition.Duration = (float)seconds;
        transition.FadeOutDuration = (float)(seconds / 2.0);
        transition.FadeInDuration = (float)(seconds / 2.0);
        return transition;
    }

    /// <summary>A shader transition that writes the given color.</summary>
    private static VideoStreamTransition Probe(string color, double seconds)
    {
        var shader = new Shader
        {
            Code = $"shader_type texture_blit;\nrender_mode blend_disabled;\nuniform sampler2D old_picture : hint_blit_source0;\nuniform sampler2D new_picture : hint_blit_source1;\nuniform float progress;\nvoid blit() {{\n\tCOLOR0 = {color};\n}}\n",
        };
        return new VideoStreamTransition
        {
            Mode = VideoStreamTransition.ModeEnum.Shader,
            Material = new ShaderMaterial { Shader = shader },
            Duration = (float)seconds,
        };
    }

    /// <summary>A looping player of a film. An empty path is a player without a film.</summary>
    private VideoStreamPlayer AddPlayer(string path)
    {
        var player = new VideoStreamPlayer
        {
            ProcessMode = ProcessModeEnum.Pausable,
            Loop = true,
            Bus = "Film",
        };
        AddChild(player);
        if (path != "")
        {
            player.Stream = GD.Load<VideoStream>(path: path);
            player.Play();
        }
        return player;
    }

    /// <summary>A player whose film is already in its texture.</summary>
    private async Task<VideoStreamPlayer> AddShownPlayer(string path, DrawableTexture2D screen)
    {
        VideoStreamPlayer player = AddPlayer("");
        player.TargetTexture = screen;
        player.Stream = GD.Load<VideoStream>(path: path);
        player.Play();
        await Wait(0.3);
        return player;
    }

    private async Task<Image> NextPicture(DrawableTexture2D screen)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return screen.GetImage();
    }

    private static bool IsOpaque(Image image)
    {
        if (image == null || image.IsEmpty())
        {
            return false;
        }
        Vector2I last = image.GetSize() - Vector2I.One;
        Vector2I[] pixels = [Vector2I.Zero, new(last.X, 0), new(0, last.Y), last, last / 2];
        return pixels.All(pixel => image.GetPixelv(pixel).A >= 0.99f);
    }

    private static bool IsRed(Image image)
    {
        for (int x = 0; x < image.GetWidth(); x += 8)
        {
            for (int y = 0; y < image.GetHeight(); y += 8)
            {
                Color color = image.GetPixel(x, y);
                if (color.R < 0.95f || color.G > 0.05f || color.B > 0.05f)
                {
                    return false;
                }
            }
        }
        return true;
    }

    /// <summary>The number of different colors in a grid of pixels.</summary>
    private static int CountColors(Image image)
    {
        var colors = new HashSet<Color>();
        for (int x = 0; x < image.GetWidth(); x += 8)
        {
            for (int y = 0; y < image.GetHeight(); y += 8)
            {
                colors.Add(image.GetPixel(x, y));
            }
        }
        return colors.Count;
    }

    /// <summary>The mean difference of two pictures of one size, 0 to 1.</summary>
    private static float Difference(Image first, Image second)
    {
        float sum = 0f;
        int count = 0;
        for (int x = 0; x < first.GetWidth(); x += 4)
        {
            for (int y = 0; y < first.GetHeight(); y += 4)
            {
                sum += Mathf.Abs(first.GetPixel(x, y).Luminance - second.GetPixel(x, y).Luminance);
                count++;
            }
        }
        return sum / count;
    }

    private void Pause(VideoStreamPlayer player, string kind, bool paused)
    {
        if (kind == "the game")
        {
            GetTree().Paused = paused;
        }
        else
        {
            player.Paused = paused;
        }
    }

    private static void AnnounceError(string cause) => GD.Print($"  The next ERROR is an expected error: {cause}");

    private async Task Wait(double seconds)
    {
        double end = _time + seconds;
        while (_time < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task WaitUntil(Func<bool> condition, double seconds = 5.0)
    {
        double end = _time + seconds;
        while (_time < end && !condition())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
