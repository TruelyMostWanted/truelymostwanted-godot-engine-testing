using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AudioPlaylistNavigation;

/// <summary>
/// Full API test of Audio Playlist Navigation (#1577): RestartTrack(), PlayPreviousTrack(), PlayNextTrack(),
/// FinishTrack() and PlayTrack() of the three players and of AudioStreamPlayerServer, and LoopTrack of the playlist.
/// Same tests as scripts/gd/Test.gd. Runs headless with the dummy audio driver: it checks signals and positions, not sound.
/// A check waits for TrackChanged, not for a fixed time.
/// </summary>
public partial class Test : FeatureTest
{
    private const string RadioPath = "res://resources/radio.tres";
    private static readonly string[] SongNames = ["forest", "river", "desert", "night"];
    // Longest wait for a signal.
    private const ulong TimeoutMsec = 5000;

    /// <summary>One player in the tree and what its signals said. The three players share only Node.</summary>
    private sealed class Radio
    {
        public Node Node;
        public Action Play;
        public Action<int> Next;
        public Action<int> Previous;
        public Action<int> PlayTrack;
        public Action Restart;
        public Action Finish;
        public Func<long> Index;
        public Func<double> Position;
        public Func<AudioStream> CurrentStream;
        public readonly List<long> Tracks = [];
        public int Finished;
        // Changes where number, stream or position did not belong to the song of the signal.
        public int WrongInfo;

        public long Last => Tracks.Count > 0 ? Tracks[^1] : -1;

        public void OnTrackChanged(long index, AudioStream stream)
        {
            Tracks.Add(index);
            if (Index() != index || CurrentStream() != stream || Position() >= 0.5)
            {
                WrongInfo++;
            }
        }
    }

    protected override async Task RunTests()
    {
        TestApi();
        await TestSteps(Plain(Playlist(5)), "");
        await TestSteps(In2D(Playlist(5)), "REQ-22: AudioStreamPlayer2D, ");
        await TestSteps(In3D(Playlist(5)), "REQ-22: AudioStreamPlayer3D, ");
        await TestPlayerStays();
        await TestEndsOfTheList();
        await TestRandomOrder();
        await TestChange();
        await TestNothingPlays();
        await TestPause();
        await TestTwoPlayers();
        await TestSongInformation();
        await TestRestartAndFinish();
        await TestServer();
        await TestRepeatOne();
        await TestSavedList();
    }

    private void TestApi()
    {
        string[] calls = ["restart_track", "play_previous_track", "play_next_track", "finish_track", "play_track"];
        foreach (string call in calls)
        {
            foreach (string type in new[] { "AudioStreamPlayer", "AudioStreamPlayer2D", "AudioStreamPlayer3D" })
            {
                Expect(ClassDB.ClassHasMethod(type, call), $"REQ-23: {type} has {call}()");
            }
            Expect(ClassDB.ClassHasMethod("AudioStreamPlayerServer", call), $"REQ-23: AudioStreamPlayerServer has {call}()");
        }
    }

    // REQ-1, REQ-2, REQ-3, REQ-10, and with a 2D and a 3D player REQ-22
    private async Task TestSteps(Radio radio, string prefix)
    {
        await Start(radio);
        radio.Next(1);
        await WaitChange(radio, 1);
        ExpectEqual(radio.Last, 1L, prefix + "REQ-1: PlayNextTrack() goes one song forward");
        radio.Next(2);
        await WaitChange(radio, 2);
        ExpectEqual(radio.Last, 3L, prefix + "REQ-1: PlayNextTrack(2) goes two songs forward");
        radio.Previous(1);
        await WaitChange(radio, 3);
        ExpectEqual(radio.Last, 2L, prefix + "REQ-2: PlayPreviousTrack() goes one song back");
        radio.Previous(2);
        await WaitChange(radio, 4);
        ExpectEqual(radio.Last, 0L, prefix + "REQ-2: PlayPreviousTrack(2) goes two songs back");
        radio.PlayTrack(4);
        await WaitChange(radio, 5);
        ExpectEqual(radio.Last, 4L, prefix + "REQ-3: PlayTrack(4) goes to the last song");
        radio.PlayTrack(1);
        await WaitChange(radio, 6);
        ExpectEqual(radio.Last, 1L, prefix + "REQ-3: PlayTrack(1) goes to the second song");
        radio.Next(1);
        radio.Next(1);
        await WaitUntil(() => radio.Last == 3);
        ExpectEqual(radio.Last, 3L, prefix + "REQ-10: two quick calls land two songs further");
        radio.Node.Free();
    }

    // REQ-22
    private async Task TestPlayerStays()
    {
        Radio radio = Plain(Playlist(3));
        var plain = (AudioStreamPlayer)radio.Node;
        await Start(radio);
        plain.VolumeDb = -6.0f;
        plain.FadeIn(30.0f);
        radio.Next(1);
        await WaitChange(radio, 1);
        ExpectEqual(plain.VolumeDb, -6.0f, "REQ-22: AudioStreamPlayer keeps its volume at a change");
        Expect(plain.IsFading(), "REQ-22: AudioStreamPlayer keeps its running fade at a change");
        plain.Free();

        radio = In2D(Playlist(3));
        var player2D = (AudioStreamPlayer2D)radio.Node;
        await Start(radio);
        player2D.Position = new Vector2(10, 20);
        player2D.VolumeDb = -6.0f;
        player2D.FadeIn(30.0f);
        radio.Next(1);
        await WaitChange(radio, 1);
        ExpectEqual(player2D.VolumeDb, -6.0f, "REQ-22: AudioStreamPlayer2D keeps its volume at a change");
        ExpectEqual(player2D.Position, new Vector2(10, 20), "REQ-22: AudioStreamPlayer2D keeps its place at a change");
        Expect(player2D.IsFading(), "REQ-22: AudioStreamPlayer2D keeps its running fade at a change");
        player2D.Free();

        radio = In3D(Playlist(3));
        var player3D = (AudioStreamPlayer3D)radio.Node;
        await Start(radio);
        player3D.Position = new Vector3(1, 2, 3);
        player3D.VolumeDb = -6.0f;
        player3D.FadeIn(30.0f);
        radio.Next(1);
        await WaitChange(radio, 1);
        ExpectEqual(player3D.VolumeDb, -6.0f, "REQ-22: AudioStreamPlayer3D keeps its volume at a change");
        ExpectEqual(player3D.Position, new Vector3(1, 2, 3), "REQ-22: AudioStreamPlayer3D keeps its place at a change");
        Expect(player3D.IsFading(), "REQ-22: AudioStreamPlayer3D keeps its running fade at a change");
        player3D.Free();
    }

    // REQ-4, REQ-5
    private async Task TestEndsOfTheList()
    {
        Radio around = Plain(Playlist(5));
        await Start(around);
        around.PlayTrack(4);
        await WaitChange(around, 1);
        around.Next(1);
        await WaitChange(around, 2);
        ExpectEqual(around.Last, 0L, "REQ-4: forward from the last song leads to the first one");
        around.Previous(1);
        await WaitChange(around, 3);
        ExpectEqual(around.Last, 4L, "REQ-4: back from the first song leads to the last one");
        around.Next(7);
        await WaitChange(around, 4);
        ExpectEqual(around.Last, 1L, "REQ-4: forward goes around also by more songs than the list has");
        around.Previous(7);
        await WaitChange(around, 5);
        ExpectEqual(around.Last, 4L, "REQ-4: back goes around also by more songs than the list has");
        around.Node.Free();

        AudioStreamPlaylist playlist = Playlist(3);
        playlist.Loop = false;
        playlist.FadeTime = 0.2f;
        Radio once = Plain(playlist);
        await Start(once);
        once.PlayTrack(2);
        await WaitChange(once, 1);
        once.Previous(5);
        await WaitChange(once, 2);
        ExpectEqual(once.Last, 0L, "REQ-5: back stops at the first song");
        once.Previous(1);
        once.Next(1);
        await WaitChange(once, 3);
        Expect(once.Tracks.SequenceEqual([0L, 2L, 0L, 1L]), "REQ-5: back at the first song lets it go on");
        once.PlayTrack(2);
        await WaitChange(once, 4);
        once.Next(1);
        await WaitUntil(() => once.Finished > 0);
        ExpectEqual(once.Finished, 1, "REQ-5: forward from the last song ends the list and the script hears it");
        Expect(!((AudioStreamPlayer)once.Node).Playing, "REQ-5: the player stops at the end of the list");
        once.Node.Free();
    }

    // REQ-6, REQ-26
    private async Task TestRandomOrder()
    {
        AudioStreamPlaylist playlist = Playlist(4);
        playlist.Shuffle = true;
        Radio radio = Plain(playlist);
        await Start(radio);
        for (int i = 0; i < 5; i++) // Into the second round.
        {
            radio.Next(1);
            await WaitChange(radio, radio.Tracks.Count);
        }
        List<long> heard = [.. radio.Tracks];
        for (int i = 0; i < 5; i++)
        {
            radio.Previous(1);
            await WaitChange(radio, radio.Tracks.Count);
        }
        Expect(radio.Tracks.Skip(6).SequenceEqual(heard.Take(5).Reverse()), "REQ-6: back leads to the songs heard before, also in the last round");
        for (int i = 0; i < 5; i++)
        {
            radio.Next(1);
            await WaitChange(radio, radio.Tracks.Count);
        }
        Expect(radio.Tracks.Skip(11).SequenceEqual(heard.Skip(1)), "REQ-6: forward then plays the same songs again");

        long before = radio.Tracks[^2];
        long current = radio.Last;
        radio.Restart();
        await WaitChange(radio, radio.Tracks.Count);
        ExpectEqual(radio.Last, current, "REQ-26: RestartTrack() starts the same song in a random order");
        radio.Previous(1);
        await WaitChange(radio, radio.Tracks.Count);
        ExpectEqual(radio.Last, before, "REQ-26: the order of the list stays after RestartTrack()");
        radio.Node.Free();
    }

    // REQ-11, REQ-14
    private async Task TestChange()
    {
        AudioStreamPlaylist playlist = Playlist(2);
        playlist.FadeTime = 2.0f;
        Radio radio = Plain(playlist);
        await Start(radio);
        ulong start = Time.GetTicksMsec();
        radio.Next(1);
        await WaitChange(radio, 1);
        Expect(Time.GetTicksMsec() - start < 800, "REQ-11: with the fade of the list the new song starts at once");
        radio.Node.Free();

        var transition = new AudioStreamTransition
        {
            Mode = AudioStreamTransition.ModeEnum.FadeOutIn,
            FadeOutDuration = 1.5f,
            FadeInDuration = 0.0f,
        };
        radio = Plain(playlist);
        // Read when the playlist starts.
        ((AudioStreamPlayer)radio.Node).Transitions = new AudioStreamTransitions { DefaultTransition = transition };
        await Start(radio);
        // Before the first song sounds, a call has nothing to fade out.
        await WaitUntil(() => radio.Position() > 0.0);
        start = Time.GetTicksMsec();
        radio.Next(1);
        await WaitChange(radio, 1);
        Expect(radio.Last == 1 && Time.GetTicksMsec() - start >= 1200, "REQ-11: the transition found for the two songs is used, the new one starts after its fade out");
        radio.Node.Free();

        playlist = Playlist(2);
        playlist.FadeTime = 10.0f;
        radio = Plain(playlist);
        await Start(radio);
        await WaitUntil(() => radio.Position() >= 0.5);
        double position = radio.Position();
        radio.Next(1);
        await WaitChange(radio, 1);
        radio.Previous(1);
        await WaitChange(radio, 2);
        ExpectEqual(radio.Last, 0L, "REQ-14: back to the song that can still be heard");
        Expect(radio.Position() >= position, "REQ-14: it goes on where it is and does not start again");
        radio.Node.Free();
    }

    // REQ-15, REQ-28
    private async Task TestNothingPlays()
    {
        Radio radio = Plain(Playlist(4));
        var player = (AudioStreamPlayer)radio.Node;
        AddChild(player);
        (string Message, Action Call)[] calls =
        [
            ("REQ-15: PlayNextTrack(3)", () => radio.Next(3)),
            ("REQ-15: PlayPreviousTrack(2)", () => radio.Previous(2)),
            ("REQ-28: RestartTrack()", radio.Restart),
            ("REQ-28: FinishTrack()", radio.Finish),
        ];
        foreach ((string message, Action call) in calls)
        {
            int count = radio.Tracks.Count;
            call();
            await WaitChange(radio, count);
            ExpectEqual(radio.Last, 0L, $"{message} starts the list with its first song if nothing plays");
            Expect(player.Playing, $"{message} starts the player");
            player.Stop();
        }
        int before = radio.Tracks.Count;
        radio.PlayTrack(2);
        await WaitChange(radio, before);
        ExpectEqual(radio.Last, 2L, "REQ-15: PlayTrack(2) starts the list with that song if nothing plays");
        player.Free();
    }

    // REQ-16
    private async Task TestPause()
    {
        Radio radio = Plain(Playlist(3));
        var player = (AudioStreamPlayer)radio.Node;
        await Start(radio);
        player.StreamPaused = true;
        radio.Next(1);
        for (int i = 0; i < 10; i++)
        {
            await Frame();
        }
        Expect(radio.Tracks.SequenceEqual([0L]), "REQ-16: in a pause the chosen song does not start yet");
        player.StreamPaused = false;
        await WaitChange(radio, 1);
        ExpectEqual(radio.Last, 1L, "REQ-16: the chosen song comes when the sound goes on");
        player.Free();
    }

    // REQ-19
    private async Task TestTwoPlayers()
    {
        AudioStreamPlaylist playlist = Playlist(4);
        Radio first = Plain(playlist);
        Radio second = Plain(playlist);
        await Start(first);
        await Start(second);
        first.Next(1);
        await WaitChange(first, 1);
        second.PlayTrack(3);
        await WaitChange(second, 1);
        Expect(first.Index() == 1 && second.Index() == 3, "REQ-19: two players with the same list stand at different songs");
        first.Node.Free();
        second.Node.Free();
    }

    // REQ-21
    private async Task TestSongInformation()
    {
        Radio radio = Plain(Playlist(3));
        await Start(radio);
        radio.Next(1);
        await WaitChange(radio, 1);
        radio.Previous(1);
        await WaitChange(radio, 2);
        Expect(radio.Tracks.SequenceEqual([0L, 1L, 0L]), "REQ-21: the script hears which song starts");
        ExpectEqual(radio.WrongInfo, 0, "REQ-21: number, stream and position belong to that song");
        radio.Node.Free();
    }

    // REQ-24, REQ-26, REQ-27
    private async Task TestRestartAndFinish()
    {
        Radio radio = Plain(Playlist(2));
        await Start(radio);
        await WaitUntil(() => radio.Position() >= 1.0);
        radio.Restart();
        await WaitChange(radio, 1);
        Expect(radio.Tracks.SequenceEqual([0L, 0L]), "REQ-26: RestartTrack() starts the song again and the script hears it");
        Expect(radio.Position() < 0.5, "REQ-26: the song starts from its start");
        radio.Finish();
        await WaitChange(radio, 2);
        ExpectEqual(radio.Last, 1L, "REQ-27: FinishTrack() goes on as at the end of the song");
        radio.Finish();
        await WaitChange(radio, 3);
        ExpectEqual(radio.Last, 0L, "REQ-27: with a list that repeats, the first song comes after the last one");
        ExpectEqual(radio.Last, 0L, $"REQ-24: a change runs on {OS.GetName()}");
        radio.Node.Free();

        AudioStreamPlaylist playlist = Playlist(2);
        playlist.Loop = false;
        playlist.FadeTime = 0.2f;
        radio = Plain(playlist);
        await Start(radio);
        radio.PlayTrack(1);
        await WaitChange(radio, 1);
        radio.Finish();
        await WaitUntil(() => radio.Finished > 0);
        ExpectEqual(radio.Finished, 1, "REQ-27: ending the last song ends a list that does not repeat");
        radio.Node.Free();
    }

    // REQ-30
    private async Task TestServer()
    {
        List<Radio> radios = [];
        List<Node> houses = [];
        for (int i = 0; i < 3; i++)
        {
            var house = new Node { Name = $"House{i}" };
            AddChild(house);
            houses.Add(house);
        }
        for (int i = 0; i < 2; i++)
        {
            Radio radio = Plain(Playlist(4));
            radio.Node.Name = "Radio";
            houses[i].AddChild(radio.Node);
            radio.Play();
            await WaitChange(radio, 0);
            radios.Add(radio);
        }
        houses[2].AddChild(new AudioStreamPlayer { Name = "Radio", Stream = Silence(30.0) }); // No playlist: passed over.

        ExpectEqual((int)AudioStreamPlayerServer.PlayNextTrack(pattern: "*/Radio"), 2, "REQ-30: PlayNextTrack() reaches the players with a list");
        await ExpectAll(radios, 1, 1, "REQ-30: every radio goes forward");
        ExpectEqual((int)AudioStreamPlayerServer.PlayPreviousTrack("*/Radio"), 2, "REQ-30: PlayPreviousTrack() reaches them");
        await ExpectAll(radios, 2, 0, "REQ-30: every radio goes back");
        ExpectEqual((int)AudioStreamPlayerServer.PlayTrack("*/Radio", 2), 2, "REQ-30: PlayTrack() reaches them");
        await ExpectAll(radios, 3, 2, "REQ-30: every radio goes to the song");
        ExpectEqual((int)AudioStreamPlayerServer.RestartTrack("*/Radio"), 2, "REQ-30: RestartTrack() reaches them");
        await ExpectAll(radios, 4, 2, "REQ-30: every radio starts its song again");
        ExpectEqual((int)AudioStreamPlayerServer.FinishTrack("*/Radio"), 2, "REQ-30: FinishTrack() reaches them");
        await ExpectAll(radios, 5, 3, "REQ-30: every radio ends its song");
        ExpectEqual((int)AudioStreamPlayerServer.PlayNextTrack("*/NoRadio"), 0, "REQ-30: a pattern that fits no player reaches 0");
        foreach (Node house in houses)
        {
            house.Free();
        }
    }

    // REQ-31, REQ-32, REQ-33
    private async Task TestRepeatOne()
    {
        AudioStreamPlaylist playlist = Playlist(3, 1.0);
        playlist.LoopTrack = true;
        Radio radio = Plain(playlist);
        await Start(radio);
        await WaitChange(radio, 1);
        Expect(radio.Tracks.SequenceEqual([0L, 0L]), "REQ-31: at its end the song starts again and the script hears it");
        radio.Next(1);
        await WaitChange(radio, 2);
        ExpectEqual(radio.Last, 1L, "REQ-32: forward still goes to another song");
        radio.Previous(1);
        await WaitChange(radio, 3);
        ExpectEqual(radio.Last, 0L, "REQ-32: back still goes to another song");
        radio.PlayTrack(2);
        await WaitChange(radio, 4);
        ExpectEqual(radio.Last, 2L, "REQ-32: a number still goes to another song");
        await WaitChange(radio, 5);
        ExpectEqual(radio.Last, 2L, "REQ-32: that song then repeats");
        radio.Finish();
        await WaitChange(radio, 6);
        ExpectEqual(radio.Last, 2L, "REQ-33: ending a repeating song starts it again");
        radio.Restart();
        await WaitChange(radio, 7);
        ExpectEqual(radio.Last, 2L, "REQ-33: starting again works as before");
        playlist.LoopTrack = false;
        await WaitChange(radio, 8);
        ExpectEqual(radio.Last, 0L, "REQ-31: turned off, the list goes on at the end of the song");
        radio.Node.Free();
    }

    // REQ-37
    private async Task TestSavedList()
    {
        Expect(!new AudioStreamPlaylist().LoopTrack, "REQ-37: repeating one song is off at first");
        var playlist = GD.Load<AudioStreamPlaylist>(RadioPath);
        Expect(!playlist.LoopTrack, "REQ-37: a list saved without the setting loads with it off");
        IEnumerable<string> names = Enumerable.Range(0, playlist.Streams.Count).Select(i => playlist.GetStreamName(i));
        Expect(names.SequenceEqual(SongNames), "REQ-37: it loads its four songs");
        Radio radio = Plain(playlist);
        await Start(radio);
        await WaitChange(radio, 1);
        ExpectEqual(radio.Last, 1L, "REQ-37: at the end of the first song the second one comes, as before");
        radio.Node.Free();
    }

    private static Radio Plain(AudioStreamPlaylist playlist)
    {
        var player = new AudioStreamPlayer { Stream = playlist };
        var radio = new Radio
        {
            Node = player,
            Play = () => player.Play(),
            Next = amount => player.PlayNextTrack(amount),
            Previous = amount => player.PlayPreviousTrack(amount),
            PlayTrack = index => player.PlayTrack(index),
            Restart = () => player.RestartTrack(),
            Finish = () => player.FinishTrack(),
            Index = () => player.GetCurrentTrackIndex(),
            Position = () => player.GetTrackPosition(),
            CurrentStream = () => player.GetCurrentTrackStream(),
        };
        player.TrackChanged += radio.OnTrackChanged;
        player.Finished += () => radio.Finished++;
        return radio;
    }

    private static Radio In2D(AudioStreamPlaylist playlist)
    {
        var player = new AudioStreamPlayer2D { Stream = playlist };
        var radio = new Radio
        {
            Node = player,
            Play = () => player.Play(),
            Next = amount => player.PlayNextTrack(amount),
            Previous = amount => player.PlayPreviousTrack(amount),
            PlayTrack = index => player.PlayTrack(index),
            Restart = () => player.RestartTrack(),
            Finish = () => player.FinishTrack(),
            Index = () => player.GetCurrentTrackIndex(),
            Position = () => player.GetTrackPosition(),
            CurrentStream = () => player.GetCurrentTrackStream(),
        };
        player.TrackChanged += radio.OnTrackChanged;
        player.Finished += () => radio.Finished++;
        return radio;
    }

    private static Radio In3D(AudioStreamPlaylist playlist)
    {
        var player = new AudioStreamPlayer3D { Stream = playlist };
        var radio = new Radio
        {
            Node = player,
            Play = () => player.Play(),
            Next = amount => player.PlayNextTrack(amount),
            Previous = amount => player.PlayPreviousTrack(amount),
            PlayTrack = index => player.PlayTrack(index),
            Restart = () => player.RestartTrack(),
            Finish = () => player.FinishTrack(),
            Index = () => player.GetCurrentTrackIndex(),
            Position = () => player.GetTrackPosition(),
            CurrentStream = () => player.GetCurrentTrackStream(),
        };
        player.TrackChanged += radio.OnTrackChanged;
        player.Finished += () => radio.Finished++;
        return radio;
    }

    /// <summary>Adds the player to the tree, plays the list and waits for the first song.</summary>
    private async Task Start(Radio radio)
    {
        AddChild(radio.Node);
        radio.Play();
        await WaitChange(radio, 0);
    }

    /// <summary>A list of silent songs that changes without a fade.</summary>
    private static AudioStreamPlaylist Playlist(int songs, double seconds = 30.0)
    {
        var playlist = new AudioStreamPlaylist { FadeTime = 0.0f };
        for (int i = 0; i < songs; i++)
        {
            playlist.AddStream(Silence(seconds));
        }
        return playlist;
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

    /// <summary>Waits until TrackChanged came more than count times.</summary>
    private Task WaitChange(Radio radio, int count) => WaitUntil(() => radio.Tracks.Count > count);

    private async Task WaitUntil(Func<bool> done)
    {
        ulong deadline = Time.GetTicksMsec() + TimeoutMsec;
        while (!done() && Time.GetTicksMsec() < deadline)
        {
            await Frame();
        }
    }

    private async Task Frame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task ExpectAll(List<Radio> radios, int count, long index, string message)
    {
        foreach (Radio radio in radios)
        {
            await WaitChange(radio, count);
            ExpectEqual(radio.Last, index, message);
        }
    }
}
