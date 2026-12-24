using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.VideoPlaylists;

/// <summary>
/// Lists of films (#1564): VideoStreamPlaylist as stream of a VideoStreamPlayer. Same tests as scripts/gd/Test.gd.
/// A headless run checks order, signals, sound and errors, then starts this scene in a window once per renderer to check the pixels.
/// Each film takes two seconds and has its own tone, so the sound says which films are audible.
/// Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.
/// </summary>
public partial class Test : FeatureTest
{
    private const string ListSetting = "video/transitions/default_list";
    private const string Scene = "res://scenes/test_cs.tscn";
    private const string Studio = "res://resources/studio.webm";
    private const string EngineFilm = "res://resources/engine.webm";
    private const string Story = "res://resources/story.ogv";
    private const string SubtitleFile = "res://resources/story.srt";
    private const string SavedList = "user://video_playlists_cs.tres";
    private const string OpenError = "The film res://resources/missing.webm cannot be opened. The playlist goes on with the next one.";
    private static readonly string[] Renderers = ["forward_plus", "mobile", "gl_compatibility"];
    /// <summary>The tones of studio, engine and story in Hz.</summary>
    private static readonly double[] Tones = [440.0, 1000.0, 1700.0];

    private readonly ErrorLog _log = new();
    private readonly AudioEffectCapture _capture = new();
    private double _time;
    /// <summary>The strength of one tone at full volume.</summary>
    private double _full = 1.0;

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
        public readonly List<long> Tracks = new();
        public readonly List<VideoStream> Streams = new();
        public int Finished;
        public int TracksAtEnd = -1;
        public int StreamChanges;

        public Watch(VideoStreamPlayer player)
        {
            player.TrackChanged += (index, stream) =>
            {
                Tracks.Add(index);
                Streams.Add(stream);
            };
            player.Finished += () =>
            {
                Finished++;
                TracksAtEnd = Tracks.Count;
            };
            player.StreamChanged += _ => StreamChanges++;
        }

        /// <summary>The numbers of the films that started, such as "0 1 2".</summary>
        public string Order => string.Join(" ", Tracks);
    }

    /// <summary>A format of an extension: one green picture for one second, no sound.</summary>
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

        public override double _GetLength() => 1.0;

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
                if (_position >= 1.0)
                {
                    _playing = false;
                }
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
        ProjectSettings.SetSetting(ListSetting, "");
        if (DisplayServer.GetName() != "headless")
        {
            GD.Print($"  renderer: {RenderingServer.GetCurrentRenderingMethod()}");
            await TestPictureInEveryFrame();
            await TestPictureOfAFilmThatStartsAgain();
        }
        else
        {
            AddBus();
            await MeasureFullVolume();
            TestFiles();
            await TestOneAfterTheOther();
            await TestRandomOrder();
            await TestListRepeats();
            await TestFilmRepeats();
            await TestLoopOfThePlayer();
            await TestTransitions();
            await TestFormats();
            await TestMissingFilm();
            await TestPause();
            await TestEndOfTheList();
            await TestAnyFilm();
            await TestForwardAndBack();
            await TestEndsWithoutARepeat();
            await TestBackInARandomOrder();
            await TestQuickCalls();
            await TestStartAgain();
            await TestEndAFilm();
            await TestCallsWhileAFilmRepeats();
            await TestCallsIfNothingPlays();
            await TestCallsDuringAChange();
            await TestJumpInTime();
            await TestSubtitles();
            await TestCutscene();
            if (OS.HasFeature(tagName: "pc")) // A phone or the web cannot start the project a second time.
            {
                TestInWindows();
            }
            AudioServer.RemoveBus(AudioServer.GetBusIndex("Film"));
        }
        ExpectEqual(_log.Take(), "", "no other error or warning");
        OS.RemoveLogger(logger: _log);
    }

    // REQ-43
    private void TestFiles()
    {
        var list = new VideoStreamPlaylist();
        Expect(list.Loop && !list.LoopTrack && !list.Shuffle, "REQ-43: a new list repeats as a whole and repeats no single film");
        Expect(ListFile("gallery").Loop, "REQ-43: a file without a line for it repeats as a whole");
        Expect(!ListFile("intro").Loop, "REQ-43: a file with loop = false does not");
        list.Streams = [Film(Studio), Film(Story)];
        list.Loop = false;
        list.LoopTrack = true;
        list.Shuffle = true;
        ExpectEqual(ResourceSaver.Save(resource: list, path: SavedList), Error.Ok, "REQ-43: a list can be saved");
        var saved = ResourceLoader.Load<VideoStreamPlaylist>(path: SavedList, typeHint: "", cacheMode: ResourceLoader.CacheMode.Ignore);
        Expect(!saved.Loop && saved.LoopTrack && saved.Shuffle, "REQ-43: a saved list keeps its settings");
        Expect(saved.Streams.SequenceEqual(list.Streams), "REQ-43: and its films");
        DirAccess.RemoveAbsolute(path: SavedList);
    }

    // REQ-1, REQ-3, REQ-5
    private async Task TestOneAfterTheOther()
    {
        VideoStreamPlaylist intro = ListFile("intro");
        VideoStream[] films = intro.Streams.ToArray();
        var player = new VideoStreamPlayer
        {
            Bus = "Film",
            SpeedScale = 2f,
            Stream = intro,
            Autoplay = true,
        };
        var watch = new Watch(player);
        AddChild(player);
        Expect(player.IsPlaying(), "REQ-1: autoplay starts the list");
        ExpectEqual(player.GetCurrentTrackIndex(), 0, "REQ-1: with its first film");
        ExpectEqual(player.GetCurrentTrackStream(), films[0], "REQ-1: which is the current one");
        bool alwaysPlaying = true;
        bool rightFilm = true;
        double end = _time + 6.0;
        while (watch.Finished == 0 && _time < end)
        {
            if (player.GetCurrentTrackIndex() >= 0)
            {
                rightFilm = rightFilm && player.GetCurrentTrackStream() == films[player.GetCurrentTrackIndex()];
                alwaysPlaying = alwaysPlaying && player.IsPlaying();
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ExpectEqual(watch.Order, "0 1 2", "REQ-3: the films come in the order of the list");
        Expect(watch.Streams.SequenceEqual(films), "REQ-5: track_changed names each film that starts");
        Expect(alwaysPlaying, "REQ-1: the player plays all the time");
        Expect(rightFilm, "REQ-1: index and film of the player always belong together");
        Expect(watch.Finished == 1 && watch.TracksAtEnd == 3, "REQ-5: finished comes after the last film");
        Expect(!player.IsPlaying() && player.GetCurrentTrackIndex() == -1 && player.GetCurrentTrackStream() == null, "REQ-1: the list is over");
        await Wait(0.5);
        Expect(watch.Finished == 1 && watch.Tracks.Count == 3, "REQ-5: finished comes once");
        ExpectEqual(watch.StreamChanges, 0, "REQ-5: stream_changed does not come between the films");
        ExpectEqual(player.Stream, intro, "REQ-1: the list is still the stream of the player");
        player.Free();
    }

    // REQ-3
    private async Task TestRandomOrder()
    {
        GD.Seed(seed: 1564);
        var list = (VideoStreamPlaylist)ListFile("gallery").Duplicate();
        list.Shuffle = true;
        VideoStreamPlayer player = AddPlayer(list, 4f);
        var watch = new Watch(player);
        player.Play();
        const int Rounds = 5;
        await WaitUntil(() => watch.Tracks.Count >= 3 * Rounds, 15.0);
        int wholeRounds = 0;
        bool otherOrder = false;
        for (int i = 0; i < Rounds; i++)
        {
            long[] oneRound = watch.Tracks.Skip(3 * i).Take(3).ToArray();
            otherOrder = otherOrder || !oneRound.SequenceEqual([0L, 1L, 2L]);
            Array.Sort(oneRound);
            if (oneRound.SequenceEqual([0L, 1L, 2L]))
            {
                wholeRounds++;
            }
        }
        ExpectEqual(wholeRounds, Rounds, "REQ-3: in a random order each film comes once per round");
        Expect(otherOrder, $"REQ-3: the order is not the one of the list ({watch.Order})");
        player.Free();
    }

    // REQ-4
    private async Task TestListRepeats()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("gallery"), 4f);
        var watch = new Watch(player);
        player.Play();
        await WaitUntil(() => watch.Tracks.Count >= 5);
        ExpectEqual(watch.Order, "0 1 2 0 1", "REQ-4: after the last film the list starts again");
        Expect(watch.Finished == 0 && player.IsPlaying(), "REQ-4: finished does not come");
        player.Free();
    }

    // REQ-35
    private async Task TestFilmRepeats()
    {
        var list = (VideoStreamPlaylist)ListFile("gallery").Duplicate();
        list.LoopTrack = true;
        VideoStreamPlayer player = AddPlayer(list, 4f);
        var watch = new Watch(player);
        player.Play();
        await WaitUntil(() => watch.Tracks.Count >= 3);
        ExpectEqual(watch.Order, "0 0 0", "REQ-35: with loop and loop_track the film repeats");
        list.LoopTrack = false;
        list.Loop = false;
        await WaitUntil(() => watch.Finished > 0);
        ExpectEqual(watch.Order, "0 0 0 1 2", "REQ-35: without both the list goes on");
        ExpectEqual(watch.Finished, 1, "REQ-35: and ends after its last film");
        player.Free();
    }

    // REQ-42. The warning of the node is checked by a unit test of the engine: a script cannot read it.
    private async Task TestLoopOfThePlayer()
    {
        VideoStreamPlayer player = AddPlayer(Film(Studio), 4f);
        player.Loop = true;
        var watch = new Watch(player);
        player.Play();
        await Wait(1.2);
        Expect(player.IsPlaying() && watch.Finished == 0, "REQ-42: loop of the player repeats a single film");
        player.Stop();
        player.Stream = ListFile("intro");
        player.Play();
        await WaitUntil(() => watch.Finished > 0);
        ExpectEqual(watch.Finished, 1, "REQ-42: with a list it does nothing, the list ends");
        await Wait(0.6);
        Expect(!player.IsPlaying(), "REQ-42: and does not start again");
        player.Free();
    }

    // REQ-16
    private async Task TestTransitions()
    {
        var crossfade = GD.Load<VideoStreamTransition>(path: "res://resources/crossfade.tres");
        var cut = new VideoStreamTransition { Mode = VideoStreamTransition.ModeEnum.Cut };
        (VideoStreamTransitions Player, VideoStreamTransitions Project, bool IsCrossfade, string Name)[] cases =
        [
            (null, null, false, "without a transition it cuts"),
            (Transitions(null, crossfade), null, true, "the list of the player is asked"),
            (null, Transitions(null, crossfade), true, "the list of the project is asked"),
            (Transitions(null, cut), Transitions(null, crossfade), false, "the list of the player comes first"),
            (Transitions(null, cut), Transitions(crossfade, null), true, "a rule for both films comes before the default"),
        ];
        for (int i = 0; i < cases.Length; i++)
        {
            var (playerList, projectList, isCrossfade, name) = cases[i];
            string path = "";
            if (projectList != null)
            {
                path = $"user://video_playlists_transitions_cs_{i}.tres"; // The player loads the list again only for another path.
                ResourceSaver.Save(resource: projectList, path: path);
            }
            ProjectSettings.SetSetting(ListSetting, path);
            var list = new VideoStreamPlaylist { Streams = [Film(Studio), Film(EngineFilm)], Loop = false };
            VideoStreamPlayer player = AddPlayer(list);
            player.Transitions = playerList;
            var watch = new Watch(player);
            player.Play();
            await WaitUntil(() => watch.Tracks.Count == 2 || player.IsTransitioning());
            if (isCrossfade)
            {
                await Wait(0.15);
                double[] tones = await Listen();
                Expect(player.IsTransitioning() && tones[0] > 0.3 && tones[1] > 0.3, $"REQ-16: {name}, both films are heard ({tones[0]:F2} and {tones[1]:F2})");
            }
            else
            {
                await Wait(0.1);
                Expect(!player.IsTransitioning(), $"REQ-16: {name}, no change runs");
                double[] tones = await Listen();
                Expect(tones[0] < 0.1 && tones[1] > 0.8, $"REQ-16: {name}, only the new film is heard ({tones[0]:F2} and {tones[1]:F2})");
            }
            ExpectEqual(watch.Order, "0 1", $"REQ-16: {name}, the second film plays");
            player.Free();
            if (path != "")
            {
                DirAccess.RemoveAbsolute(path: path);
            }
        }
        ProjectSettings.SetSetting(ListSetting, "");
    }

    // REQ-27
    private async Task TestFormats()
    {
        ExpectEqual(_log.Take(), "", "no error until here");
        var solid = new SolidStream();
        var list = new VideoStreamPlaylist
        {
            Streams = [solid, Film(Studio), Film(Story), solid, Film(Story), Film(EngineFilm)],
            Loop = false,
        };
        VideoStreamPlayer player = AddPlayer(list, 4f);
        var watch = new Watch(player);
        player.Play();
        await WaitUntil(() => watch.Finished > 0);
        ExpectEqual(watch.Order, "0 1 2 3 4 5", "REQ-27: WebM, Ogg Theora and a format of an extension in one list");
        ExpectEqual(_log.Take(), "", "REQ-27: no error with mixed formats");
        player.Free();
    }

    // REQ-22
    private async Task TestMissingFilm()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("broken"), 2f);
        var watch = new Watch(player);
        AnnounceError("a film of the list that is missing");
        player.Play();
        await WaitUntil(() => watch.Finished > 0);
        ExpectEqual(watch.Order, "0 2", "REQ-22: a film that cannot be opened is passed over");
        ExpectEqual(_log.Take(), OpenError, "REQ-22: it gives one error");
        ExpectEqual(watch.Finished, 1, "REQ-22: the list ends as always");
        player.Free();
    }

    // REQ-24
    private async Task TestPause()
    {
        foreach (string kind in new[] { "the player", "the game" })
        {
            VideoStreamPlayer player = AddPlayer(ListFile("intro"));
            var watch = new Watch(player);
            player.Play();
            // The next film is open already: that happens half a second before the end.
            await WaitUntil(() => player.StreamPosition >= 1.7);
            Pause(player, kind, true);
            await Wait(0.1);
            double positionPaused = player.StreamPosition;
            await Wait(0.7);
            Expect(player.GetCurrentTrackIndex() == 0 && watch.Tracks.Count == 1, $"REQ-24: the list stands still while {kind} is paused");
            ExpectEqual(player.StreamPosition, positionPaused, $"REQ-24: the film too, {kind}");
            double[] tones = await Listen();
            Expect(tones.Max() < 0.05, $"REQ-24: no sound in the pause, {kind}");
            double start = _time;
            Pause(player, kind, false);
            await WaitUntil(() => watch.Tracks.Count == 2);
            double seconds = _time - start;
            ExpectEqual(watch.Order, "0 1", $"REQ-24: then the next film comes, {kind}");
            Expect(seconds < 0.6, $"REQ-24: the list went on from the same point, {kind} (rest {seconds:F2} s)");
            await Wait(0.2);
            Expect(player.StreamPosition > 0.05 && player.StreamPosition < 0.5, $"REQ-24: the next film starts at its start, {kind} (at {player.StreamPosition:F2} s)");
            player.Free();
        }
    }

    // REQ-25
    private async Task TestEndOfTheList()
    {
        foreach (string callName in new[] { "stop()", "another film", "leaving the scene" })
        {
            VideoStreamPlayer player = AddPlayer(ListFile("gallery"));
            var watch = new Watch(player);
            player.Play();
            await WaitUntil(() => player.StreamPosition >= 1.7); // The next film is open already.
            switch (callName)
            {
                case "stop()":
                    player.Stop();
                    break;
                case "another film":
                    player.Stream = Film(Story);
                    break;
                default:
                    RemoveChild(player);
                    break;
            }
            Expect(!player.IsPlaying() && player.GetCurrentTrackIndex() == -1, $"REQ-25: {callName} ends the list");
            await Wait(0.2);
            double[] tones = await Listen();
            Expect(tones.Max() < 0.05, $"REQ-25: no sound stays behind after {callName}");
            await Wait(0.4);
            ExpectEqual(watch.Order, "0", $"REQ-25: no other film comes after {callName}");
            player.Free();
        }
    }

    // REQ-6
    private async Task TestAnyFilm()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("gallery"));
        player.Transitions = Transitions(null, Crossfade);
        var watch = new Watch(player);
        player.PlayTrack(index: 1);
        await ChangeOver(player);
        ExpectEqual(watch.Order, "1", "REQ-6: if nothing plays, the list starts with the chosen film");
        await Wait(0.2);
        player.PlayTrack(index: 0);
        await Wait(0.1);
        Expect(player.IsTransitioning(), "REQ-6: a call changes with the transition of the lists");
        await ChangeOver(player);
        ExpectEqual(watch.Order, "1 0", "REQ-6: the chosen film plays");
        ExpectEqual(player.GetCurrentTrackStream(), Film(Studio), "REQ-6: and is the current one");
        player.Free();
    }

    // REQ-7, REQ-8
    private async Task TestForwardAndBack()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("gallery"));
        player.Play();
        (int Amount, int Index, string Name)[] steps =
        [
            (1, 1, "REQ-7: one film forward"),
            (-1, 0, "REQ-7: one film back"),
            (2, 2, "REQ-7: two films forward"),
            (1, 0, "REQ-8: forward from the last film leads to the first one"),
            (-1, 2, "REQ-8: back from the first film leads to the last one"),
            (7, 0, "REQ-8: forward by more films than the list has"),
            (-8, 1, "REQ-8: back by more films than the list has"),
        ];
        foreach (var (amount, index, name) in steps)
        {
            await Go(player, amount);
            ExpectEqual(player.GetCurrentTrackIndex(), index, name);
        }
        player.Free();
    }

    // REQ-9
    private async Task TestEndsWithoutARepeat()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("intro"));
        var watch = new Watch(player);
        player.Play();
        await Go(player, 2);
        await Go(player, -5);
        ExpectEqual(watch.Order, "0 2 0", "REQ-9: back stops at the first film");
        await Wait(0.3);
        await Go(player, -1);
        Expect(watch.Tracks.Count == 3 && player.StreamPosition > 0.1, "REQ-9: back at the first film lets it go on");
        await Go(player, 2);
        await Go(player, 1);
        Expect(watch.Finished == 1 && !player.IsPlaying(), "REQ-9: forward from the last film ends the list");
        ExpectEqual(watch.Order, "0 2 0 2", "REQ-9: and no other film starts");
        player.Free();
    }

    // REQ-10
    private async Task TestBackInARandomOrder()
    {
        GD.Seed(seed: 1564);
        var list = (VideoStreamPlaylist)ListFile("gallery").Duplicate();
        list.Shuffle = true;
        VideoStreamPlayer player = AddPlayer(list);
        var watch = new Watch(player);
        player.Play();
        for (int i = 0; i < 5; i++) // Into the second round.
        {
            await Go(player, 1);
        }
        long[] forward = watch.Tracks.ToArray();
        watch.Tracks.Clear();
        for (int i = 0; i < 5; i++)
        {
            await Go(player, -1);
        }
        ExpectEqual(watch.Order, string.Join(" ", Enumerable.Reverse(forward).Skip(1)), "REQ-10: back leads through the films that were shown, also from the last round");
        watch.Tracks.Clear();
        for (int i = 0; i < 5; i++)
        {
            await Go(player, 1);
        }
        ExpectEqual(watch.Order, string.Join(" ", forward.Skip(1)), "REQ-10: forward leads through the same films again");
        player.Free();
    }

    // REQ-12
    private async Task TestQuickCalls()
    {
        foreach (bool withCrossfade in new[] { false, true })
        {
            string kind = withCrossfade ? "with a crossfade" : "with a cut";
            VideoStreamPlayer player = AddPlayer(ListFile("gallery"));
            if (withCrossfade)
            {
                player.Transitions = Transitions(null, Crossfade);
            }
            player.Play();
            await Wait(0.1);
            player.PlayNextTrack();
            player.PlayNextTrack();
            await ChangeOver(player);
            ExpectEqual(player.GetCurrentTrackIndex(), 2, $"REQ-12: two quick calls lead two films further, {kind}");
            player.Free();
        }
    }

    // REQ-32
    private async Task TestStartAgain()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("gallery"));
        var watch = new Watch(player);
        player.Play();
        await Go(player, 1);
        await Wait(0.5);
        player.RestartTrack();
        Expect(player.IsPlaying() && player.StreamPosition < 0.2, $"REQ-32: the film starts again (at {player.StreamPosition:F2} s)");
        await ChangeOver(player);
        ExpectEqual(watch.Order, "0 1 1", "REQ-32: TrackChanged names the same film again");
        await Go(player, 1);
        ExpectEqual(watch.Order, "0 1 1 2", "REQ-32: the order stays");
        player.Free();
    }

    // REQ-33
    private async Task TestEndAFilm()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("intro"));
        player.Transitions = Transitions(Crossfade, null);
        var watch = new Watch(player);
        player.Play();
        await Wait(0.1);
        player.FinishTrack();
        await Wait(0.1);
        Expect(player.IsTransitioning(), "REQ-33: the change is the same as at the end of the film");
        await ChangeOver(player);
        player.FinishTrack();
        await ChangeOver(player);
        ExpectEqual(watch.Order, "0 1 2", "REQ-33: the next film comes");
        player.FinishTrack();
        Expect(watch.Finished == 1 && !player.IsPlaying(), "REQ-33: ending the last film ends the list");
        player.Stream = ListFile("gallery");
        player.PlayTrack(index: 2);
        player.FinishTrack();
        await ChangeOver(player);
        ExpectEqual(player.GetCurrentTrackIndex(), 0, "REQ-33: if the list repeats, the first film comes");
        player.Free();
    }

    // REQ-34, REQ-38
    private async Task TestCallsWhileAFilmRepeats()
    {
        var list = (VideoStreamPlaylist)ListFile("gallery").Duplicate();
        list.LoopTrack = true;
        VideoStreamPlayer player = AddPlayer(list, 4f);
        var watch = new Watch(player);
        player.Play();
        await Go(player, 1);
        ExpectEqual(watch.Order, "0 1", "REQ-34: forward leads to the next film, also while a film repeats");
        await WaitUntil(() => watch.Tracks.Count >= 4);
        ExpectEqual(watch.Order, "0 1 1 1", "REQ-34: then this one repeats");
        await Wait(0.1);
        watch.Tracks.Clear();
        player.FinishTrack();
        Expect(player.IsPlaying() && player.StreamPosition < 0.2, $"REQ-38: ending the film starts it again (at {player.StreamPosition:F2} s)");
        await ChangeOver(player);
        ExpectEqual(watch.Order, "1", "REQ-38: the same film, once");
        player.Free();
    }

    // REQ-37
    private async Task TestCallsIfNothingPlays()
    {
        (string Name, Action<VideoStreamPlayer> Call)[] calls = [("RestartTrack", p => p.RestartTrack()), ("FinishTrack", p => p.FinishTrack())];
        foreach (var (name, call) in calls)
        {
            VideoStreamPlayer player = AddPlayer(ListFile("intro"));
            var watch = new Watch(player);
            call(player);
            await ChangeOver(player);
            Expect(player.IsPlaying() && watch.Order == "0", $"REQ-37: if nothing plays, {name}() starts the list with its first film");
            player.Free();
        }
    }

    // REQ-37
    private async Task TestCallsDuringAChange()
    {
        // The films that start: the first one, the one that comes in, and the one after the call.
        (string Name, Action<VideoStreamPlayer> Call, string Order)[] calls = [("RestartTrack", p => p.RestartTrack(), "0 1 1"), ("FinishTrack", p => p.FinishTrack(), "0 1 2")];
        foreach (var (name, call, order) in calls)
        {
            VideoStreamPlayer player = AddPlayer(ListFile("intro"));
            player.Transitions = Transitions(null, Crossfade);
            var watch = new Watch(player);
            player.Play();
            await Wait(0.1);
            player.PlayNextTrack();
            await Wait(0.2);
            Expect(player.IsTransitioning(), $"REQ-37: a change runs before {name}()");
            call(player);
            await ChangeOver(player);
            ExpectEqual(watch.Order, order, $"REQ-37: during a change, {name}() counts for the film that comes in");
            player.Free();
        }
    }

    // REQ-25
    private async Task TestJumpInTime()
    {
        VideoStreamPlayer player = AddPlayer(ListFile("intro"));
        var watch = new Watch(player);
        player.Play();
        await WaitUntil(() => player.StreamPosition >= 1.7);
        player.StreamPosition = 0.5;
        await Wait(0.6);
        ExpectEqual(watch.Order, "0", "REQ-25: a jump in time stays in the film that plays");
        Expect(player.StreamPosition > 0.7 && player.StreamPosition < 1.6, $"REQ-25: it goes on from there (at {player.StreamPosition:F2} s)");
        double length = player.GetStreamLength();
        Expect(length > 1.8 && length < 2.2, $"REQ-25: the length is the one of the film ({length:F2} s)");
        await WaitUntil(() => watch.Tracks.Count == 2);
        ExpectEqual(watch.Order, "0 1", "REQ-25: at its end the next film comes");
        player.Free();
    }

    // REQ-14
    private async Task TestSubtitles()
    {
        VideoStream story = Film(Story);
        story.SubtitlePath = SubtitleFile;
        var list = new VideoStreamPlaylist { Streams = [Film(Studio), story, Film(EngineFilm)], Loop = false };
        VideoStreamPlayer player = AddPlayer(list, 2f);
        var events = new List<string>();
        var subtitles = new SubtitlePlayer();
        subtitles.SegmentStarted += segment => events.Add($"{segment.Text} starts in film {player.GetCurrentTrackIndex()}");
        subtitles.SegmentEnded += segment => events.Add($"{segment.Text} ends");
        AddChild(subtitles);
        subtitles.SyncNode = subtitles.GetPathTo(player);
        var watch = new Watch(player);
        player.Play();
        await WaitUntil(() => watch.Tracks.Count == 3);
        await Wait(0.3);
        ExpectEqual(string.Join(", ", events), "Story starts in film 1, Story ends", "REQ-14: subtitles are shown only with the film they belong to");
        story.SubtitlePath = "";
        subtitles.Free();
        player.Free();
    }

    // REQ-15
    private async Task TestCutscene()
    {
        var cutscene = GD.Load<Cutscene>(path: "res://resources/intro_cutscene.tres");
        Expect(cutscene.Validate().Length == 0 && cutscene.GetSource() == Cutscene.Source.Video, "REQ-15: a saved list is the video of a cutscene");
        foreach (bool skipped in new[] { false, true })
        {
            VideoStreamPlayer player = AddPlayer(null, 4f);
            var watch = new Watch(player);
            var events = new List<string>();
            var cutscenes = new CutscenePlayer { Cutscene = cutscene };
            cutscenes.Skipped += () => events.Add("skipped");
            cutscenes.Finished += () => events.Add("finished");
            AddChild(cutscenes);
            cutscenes.VideoPlayer = cutscenes.GetPathTo(player);
            cutscenes.Play();
            if (skipped)
            {
                await WaitUntil(() => watch.Tracks.Count == 2);
                cutscenes.Skip();
                await Wait(0.7);
                ExpectEqual(watch.Order, "0 1", "REQ-15: skipping ends the whole list");
                ExpectEqual(string.Join(", ", events), "skipped, finished", "REQ-15: and the cutscene");
            }
            else
            {
                await WaitUntil(() => events.Contains("finished"));
                ExpectEqual(watch.Order, "0 1 2", "REQ-15: the cutscene shows all films of the list");
                ExpectEqual(string.Join(", ", events), "finished", "REQ-15: it ends after the last film");
            }
            Expect(!player.IsPlaying() && !cutscenes.IsPlaying(), "REQ-15: nothing plays afterwards");
            cutscenes.Free();
            player.Free();
        }
    }

    // REQ-2, REQ-4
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

    // REQ-2, REQ-4
    private async Task TestPictureInEveryFrame()
    {
        foreach (bool withCrossfade in new[] { false, true })
        {
            string kind = withCrossfade ? "with crossfades" : "with cuts";
            var screen = new DrawableTexture2D();
            VideoStreamPlayer player = AddPlayer(ListFile("gallery"), 2f);
            player.TargetTexture = screen;
            player.OutputMode = VideoStreamPlayer.OutputModeEnum.DirectAndTexture;
            if (withCrossfade)
            {
                player.Transitions = Transitions(null, GD.Load<VideoStreamTransition>(path: "res://resources/crossfade.tres"));
            }
            var watch = new Watch(player);
            player.Play();
            await Wait(0.3);
            int frames = 0;
            int empty = 0;
            int emptyAfterRepeat = 0;
            double end = _time + 8.0;
            while (watch.Tracks.Count < 5 && _time < end)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                frames++;
                if (IsOpaque(screen.GetImage()) && IsShown(GetViewport().GetTexture().GetImage()))
                {
                    continue;
                }
                if (watch.Tracks.Count > 3)
                {
                    emptyAfterRepeat++;
                }
                else
                {
                    empty++;
                }
            }
            ExpectEqual(watch.Order, "0 1 2 0 1", $"REQ-4: {kind}, the list starts again");
            Expect(frames > 20 && empty == 0, $"REQ-2: {kind}, the player and its texture have a picture in every frame ({empty} of {frames} empty)");
            ExpectEqual(emptyAfterRepeat, 0, $"REQ-4: {kind}, no empty frame when the list starts again");
            player.Free();
        }
    }

    // REQ-32, REQ-38
    private async Task TestPictureOfAFilmThatStartsAgain()
    {
        (string Name, Action<VideoStreamPlayer> Call, string Requirement)[] calls = [("RestartTrack", p => p.RestartTrack(), "REQ-32"), ("FinishTrack", p => p.FinishTrack(), "REQ-38")];
        foreach (var (name, call, requirement) in calls)
        {
            var screen = new DrawableTexture2D();
            var list = (VideoStreamPlaylist)ListFile("gallery").Duplicate();
            list.LoopTrack = true;
            VideoStreamPlayer player = AddPlayer(list);
            player.TargetTexture = screen;
            player.OutputMode = VideoStreamPlayer.OutputModeEnum.DirectAndTexture;
            var watch = new Watch(player);
            player.Play();
            await Wait(0.3);
            int empty = 0;
            for (int i = 0; i < 30; i++)
            {
                if (i % 10 == 0)
                {
                    call(player);
                }
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (!IsOpaque(screen.GetImage()) || !IsShown(GetViewport().GetTexture().GetImage()))
                {
                    empty++;
                }
            }
            ExpectEqual(watch.Order, "0 0 0 0", $"{requirement}: {name}() starts the film again");
            ExpectEqual(empty, 0, $"{requirement}: {name}() shows no empty frame");
            player.Free();
        }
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
        VideoStreamPlayer player = AddPlayer(Film(Studio));
        player.Play();
        await Wait(0.4);
        double[] tones = await Listen();
        _full = tones[0];
        Expect(_full > 0.02, $"the sound of the films can be measured ({_full:F3})");
        player.Free();
    }

    /// <summary>The strength of the three tones on the bus of the films, 1.0 is full volume.</summary>
    private async Task<double[]> Listen(double seconds = 0.1)
    {
        _capture.ClearBuffer();
        await Wait(seconds);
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

    private static VideoStream Film(string path) => GD.Load<VideoStream>(path: path);

    private static VideoStreamTransition Crossfade => GD.Load<VideoStreamTransition>(path: "res://resources/crossfade.tres");

    private static VideoStreamPlaylist ListFile(string fileName) => GD.Load<VideoStreamPlaylist>(path: $"res://resources/{fileName}.tres");

    /// <summary>A list of transitions with a rule for studio to engine and a default. Null: without it.</summary>
    private static VideoStreamTransitions Transitions(VideoStreamTransition fromStudioToEngine, VideoStreamTransition defaultTransition)
    {
        var transitions = new VideoStreamTransitions { DefaultTransition = defaultTransition };
        if (fromStudioToEngine != null)
        {
            transitions.AddRule(rule: new VideoStreamTransitionRule { FromPath = Studio, ToPath = EngineFilm, Transition = fromStudioToEngine });
        }
        return transitions;
    }

    /// <summary>A player that does not play yet.</summary>
    private VideoStreamPlayer AddPlayer(VideoStream stream, float speed = 1f)
    {
        var player = new VideoStreamPlayer
        {
            ProcessMode = ProcessModeEnum.Pausable,
            SpeedScale = speed,
            Bus = "Film",
            Stream = stream,
        };
        AddChild(player);
        return player;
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

    /// <summary>Whether the window shows more than its background where the player is.</summary>
    private static bool IsShown(Image window)
    {
        Color background = window.GetPixel(window.GetWidth() - 1, window.GetHeight() - 1);
        for (int x = 10; x < 320; x += 50)
        {
            for (int y = 10; y < 180; y += 40)
            {
                if (!window.GetPixel(x, y).IsEqualApprox(background))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Goes forward, or back with a negative amount.</summary>
    private async Task Go(VideoStreamPlayer player, int amount)
    {
        if (amount > 0)
        {
            player.PlayNextTrack(amount: amount);
        }
        else
        {
            player.PlayPreviousTrack(amount: -amount);
        }
        await ChangeOver(player);
    }

    private Task ChangeOver(VideoStreamPlayer player) => WaitUntil(() => !player.IsTransitioning());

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

    private async Task WaitUntil(Func<bool> condition, double seconds = 8.0)
    {
        double end = _time + seconds;
        while (_time < end && !condition())
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
