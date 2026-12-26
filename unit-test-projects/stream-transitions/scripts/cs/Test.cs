using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.StreamTransitions;

/// <summary>
/// Changes between streams (#952). Same tests as scripts/gd/Test.gd.
/// Each "ERROR" in the console belongs to a line "expected error"; the last check finds any other one.
/// Engine.PrintErrorMessages stays on: without it the logger gets no errors.
/// </summary>
public partial class Test : FeatureTest
{
    private const string ListSetting = "audio/transitions/default_list";
    private const string Game = "user://stream_transitions_game_cs";
    /// <summary>A linear fade of n seconds has the gain time / n. After this time the gain says which transition runs.</summary>
    private const double LookAfter = 0.4;

    private readonly ErrorLog _log = new();
    private readonly List<string> _saved = new();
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

    /// <summary>Writes down what the signals of one player say.</summary>
    private sealed class Watch
    {
        public readonly AudioStreamPlayer Player;
        public readonly List<AudioStream> Streams = new();
        public readonly List<float> Gains = new();
        public readonly List<long> Tracks = new();
        public readonly List<double> TrackTimes = new();
        public readonly List<double> TrackPositions = new();
        public int Faded;
        public int Finished;
        public int PlayingChanges;

        public Watch(AudioStreamPlayer player)
        {
            Player = player;
            player.StreamChanged += stream =>
            {
                Streams.Add(stream);
                Gains.Add(player.GetFadeGain());
            };
            player.FadeFinished += () => Faded++;
            player.Finished += () => Finished++;
            player.PlayingChanged += _ => PlayingChanges++;
            player.TrackChanged += (index, _) =>
            {
                Tracks.Add(index);
                TrackTimes.Add(Time.GetTicksMsec() / 1000.0);
                TrackPositions.Add(player.GetTrackPosition());
            };
        }

        /// <summary>Seconds from the start of one track to the start of the next one.</summary>
        public double TrackGap(int number) => number + 1 < TrackTimes.Count ? TrackTimes[number + 1] - TrackTimes[number] : -1.0;
    }

    public override void _Process(double delta)
    {
        _time += delta;
    }

    protected override async Task RunTests()
    {
        ProcessMode = ProcessModeEnum.Always; // Goes on while a test pauses the game.
        OS.AddLogger(logger: _log);
        TestTransitionFile();
        TestClosestRule();
        TestEditList();
        TestSongsByPath();
        TestWholeApi();
        await TestOneLine();
        await TestCut();
        await TestCrossfade();
        await TestWithoutATransition();
        await TestFadeOutIn();
        await TestSameStream();
        await TestThirdStream();
        await TestTurnedAround();
        await TestPause();
        await TestOtherCalls();
        await TestOldStreamEndsEarly();
        await TestNothingPlays();
        await TestPlayer2D();
        await TestPlayer3D();
        await TestWrongValues();
        await TestOrderOfTheLists();
        await TestProjectList();
        await TestBrokenProjectList();
        await TestPlaylists();
        TestExport();
        ExpectEqual(_log.Take(), "", "no other error or warning");
        OS.RemoveLogger(logger: _log);
        foreach (var path in _saved)
        {
            DirAccess.RemoveAbsolute(path: path);
        }
    }

    // REQ-1, REQ-5
    private void TestTransitionFile()
    {
        var transition = new AudioStreamTransition();
        ExpectEqual(transition.Mode, AudioStreamTransition.ModeEnum.Crossfade, "a new transition is a crossfade");
        ExpectEqual(transition.Curve, AudioMixerServer.FadeCurve.EqualPower, "with equal power");
        ExpectEqual((transition.FadeOutDuration, transition.FadeInDuration), (1.0f, 1.0f), "and 1 second for each fade");
        ExpectEqual((int)AudioStreamTransition.ModeEnum.Max, 3, "there are 3 modes");
        transition.Mode = AudioStreamTransition.ModeEnum.FadeOutIn;
        transition.Curve = AudioMixerServer.FadeCurve.Linear;
        transition.FadeOutDuration = 1.5f;
        transition.FadeInDuration = 0.0f;
        var saved = ResourceLoader.Load<AudioStreamTransition>(path: Save(transition, "transition"), cacheMode: ResourceLoader.CacheMode.Ignore);
        ExpectEqual(saved.Mode, AudioStreamTransition.ModeEnum.FadeOutIn, "REQ-1: the file keeps the mode");
        ExpectEqual(saved.Curve, AudioMixerServer.FadeCurve.Linear, "REQ-1: the file keeps the curve");
        ExpectEqual((saved.FadeOutDuration, saved.FadeInDuration), (1.5f, 0.0f), "REQ-5: the file keeps two times, 0 is allowed");
    }

    // REQ-29, REQ-30
    private void TestClosestRule()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var boss = Song("boss");
        var list = new AudioStreamTransitions();
        Expect(list.FindRule(from: calm, to: fight) == null, "an empty list finds nothing");
        var toFight = Rule("", "fight", 1.0f);
        var fromCalm = Rule("calm", "", 1.0f);
        var both = Rule("calm", "fight", 1.0f);
        var withoutTransition = new AudioStreamTransitionRule { FromPath = calm.ResourcePath, ToPath = fight.ResourcePath };
        list.Rules = [withoutTransition, Rule("", "", 1.0f), toFight, fromCalm, both, Rule("calm", "fight", 2.0f)];
        Expect(list.FindRule(from: calm, to: fight) == both, "REQ-29: the rule for both songs is the closest, the upper one of two");
        Expect(list.FindRule(from: calm, to: boss) == fromCalm, "REQ-30: an empty right side fits any song");
        Expect(list.FindRule(from: boss, to: fight) == toFight, "REQ-30: an empty left side fits any song");
        list.RemoveRule(index: 5);
        list.RemoveRule(index: 4);
        Expect(list.FindRule(from: calm, to: fight) == fromCalm, "REQ-29: the old song counts more than the new one");
        Expect(list.FindRule(from: boss, to: calm) == null, "REQ-30: a rule with two empty sides or without a transition is skipped");
        Expect(list.FindRule(from: null, to: fight) == toFight, "no stream fits only an empty side");
        Expect(list.FindRule(from: Silence(1.0), to: fight) == toFight, "a stream without a file fits only an empty side");
    }

    private void TestEditList()
    {
        var list = new AudioStreamTransitions();
        Expect(list.Rules.Count == 0 && list.DefaultTransition == null, "a new list is empty");
        var first = Rule("calm", "fight", 1.0f);
        var second = Rule("fight", "calm", 1.0f);
        list.AddRule(rule: first);
        list.AddRule(rule: second);
        Expect(list.Rules.SequenceEqual([first, second]), "add_rule adds at the end");
        list.Rules.Add(first);
        ExpectEqual(list.Rules.Count, 2, "rules is a copy");
        list.RemoveRule(index: 0);
        Expect(list.Rules.SequenceEqual([second]), "remove_rule removes one rule");
    }

    // REQ-21
    private void TestWholeApi()
    {
        var transition = new AudioStreamTransition
        {
            Mode = AudioStreamTransition.ModeEnum.Cut,
            Curve = AudioMixerServer.FadeCurve.Linear,
            FadeOutDuration = 0.25f,
            FadeInDuration = 0.5f,
        };
        ExpectEqual((transition.Mode, transition.Curve, transition.FadeOutDuration, transition.FadeInDuration), (AudioStreamTransition.ModeEnum.Cut, AudioMixerServer.FadeCurve.Linear, 0.25f, 0.5f), "REQ-21: every property of AudioStreamTransition");
        var rule = new AudioStreamTransitionRule { FromPath = SongPath("calm"), ToPath = SongPath("fight"), Transition = transition };
        ExpectEqual((rule.FromPath, rule.ToPath, rule.Transition), (SongPath("calm"), SongPath("fight"), transition), "REQ-21: every property of AudioStreamTransitionRule");
        var list = new AudioStreamTransitions { DefaultTransition = transition, Rules = [rule] };
        list.AddRule(rule: Rule("fight", "calm", 1.0f));
        list.RemoveRule(index: 1);
        Expect(list.DefaultTransition == transition && list.Rules.SequenceEqual([rule]) && list.FindRule(from: Song("calm"), to: Song("fight")) == rule, "REQ-21: every property and method of AudioStreamTransitions");
        var fight = Song("fight");
        var player = new AudioStreamPlayer { Transitions = list };
        AddChild(node: player);
        player.TransitionTo(stream: fight, transition: transition);
        Expect(player.Transitions == list && player.Stream == fight, "REQ-21: transitions and transition_to() of AudioStreamPlayer");
        player.QueueFree();
        var player2D = new AudioStreamPlayer2D { Transitions = list };
        AddChild(node: player2D);
        player2D.TransitionTo(stream: fight, transition: transition);
        Expect(player2D.Transitions == list && player2D.Stream == fight, "REQ-21: transitions and transition_to() of AudioStreamPlayer2D");
        player2D.QueueFree();
        var player3D = new AudioStreamPlayer3D { Transitions = list };
        AddChild(node: player3D);
        player3D.TransitionTo(stream: fight, transition: transition);
        Expect(player3D.Transitions == list && player3D.Stream == fight, "REQ-21: transitions and transition_to() of AudioStreamPlayer3D");
        player3D.QueueFree();
    }

    // REQ-6
    private async Task TestOneLine()
    {
        var fight = Song("fight");
        var player = AddPlayer(Song("calm"));
        var watch = new Watch(player);
        var frame = Engine.GetProcessFrames();
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.Crossfade, 0.3f, 0.3f));
        Expect(player.IsFading() && Engine.GetProcessFrames() == frame, "REQ-6: one line starts the change, the script goes on in the same frame");
        await WaitUntil(() => watch.Faded > 0);
        Expect(player.Stream == fight && player.GetFadeGain() == 1.0f, "REQ-6: the change ends without another line");
        player.QueueFree();
    }

    // REQ-31
    private void TestSongsByPath()
    {
        var songPath = Save(Silence(0.1), "song", "res");
        var list = new AudioStreamTransitions();
        var rule = Rule("", "", 1.0f);
        rule.FromPath = songPath;
        list.AddRule(rule: rule);
        var saved = ResourceLoader.Load<AudioStreamTransitions>(path: Save(list, "songs"), cacheMode: ResourceLoader.CacheMode.Ignore);
        ExpectEqual(saved.Rules[0].FromPath, songPath, "the file of the list keeps the path of the song");
        Expect(!ResourceLoader.HasCached(path: songPath), "REQ-31: opening the list loads no music");

        var id = ResourceUid.CreateId();
        ResourceUid.AddId(id: id, path: "res://music/before.wav");
        rule.FromPath = ResourceUid.IdToText(id: id);
        Expect(list.FindRule(from: Song("before"), to: null) == rule, "a rule fits by uid://");
        ResourceUid.SetId(id: id, path: "res://music/moved/after.wav");
        Expect(list.FindRule(from: Song("moved/after"), to: null) == rule, "REQ-31: a song in another folder is still found");
        ResourceUid.RemoveId(id: id);
    }

    // REQ-2, REQ-6, REQ-16
    private async Task TestCut()
    {
        var player = AddPlayer(Song("calm"));
        var watch = new Watch(player);
        var fight = Song("fight");
        player.TransitionTo(stream: fight, transition: new AudioStreamTransition { Mode = AudioStreamTransition.ModeEnum.Cut });
        Expect(player.Stream == fight && player.IsPlaying(), "REQ-2: a cut starts the new stream at once");
        ExpectEqual(player.GetFadeGain(), 1.0f, "REQ-2: at full volume");
        Expect(watch.Streams.SequenceEqual([fight]), "REQ-16: stream_changed comes when the new stream starts");
        await WaitUntil(() => watch.Faded > 0);
        ExpectEqual(watch.Faded, 1, "REQ-16: fade_finished comes once");
        Expect(!player.IsFading(), "REQ-2: nothing of the old stream is left");
        player.QueueFree();
    }

    // REQ-3, REQ-6, REQ-16
    private async Task TestCrossfade()
    {
        var player = AddPlayer(Song("calm"));
        var watch = new Watch(player);
        var fight = Song("fight");
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.Crossfade, 0.5f, 0.5f));
        Expect(player.Stream == fight && player.IsPlaying(), "REQ-3: a crossfade starts the new stream at once");
        ExpectEqual(player.GetFadeGain(), 0.0f, "REQ-3: silent");
        Expect(player.IsFading(), "is_fading is true during the change");
        var last = 0.0f;
        var rising = true;
        while (watch.Faded == 0 && player.IsFading())
        {
            await NextFrame();
            rising = rising && player.GetFadeGain() >= last;
            last = player.GetFadeGain();
        }
        Expect(rising, "REQ-3: the new stream gets loud");
        ExpectEqual(player.GetFadeGain(), 1.0f, "REQ-3: until full volume");
        Expect(watch.Streams.SequenceEqual([fight]), "REQ-16: stream_changed comes once");
        await WaitUntil(() => !player.IsFading());
        ExpectEqual(watch.Faded, 1, "REQ-16: fade_finished comes once, at full volume");
        player.QueueFree();
    }

    // REQ-7
    private async Task TestWithoutATransition()
    {
        var player = AddPlayer(Song("calm"));
        var watch = new Watch(player);
        var fight = Song("fight");
        var start = _time;
        player.TransitionTo(stream: fight);
        Expect(player.Stream == fight, "REQ-7: without a transition the new stream starts at once");
        ExpectEqual(player.GetFadeGain(), 0.0f, "REQ-7: as a crossfade");
        await WaitUntil(() => watch.Faded > 0);
        var seconds = _time - start;
        Expect(seconds is > 0.8 and < 1.4, $"REQ-7: of one second (measured {seconds:F2})");
        player.QueueFree();
    }

    // REQ-4, REQ-5, REQ-16, REQ-25
    private async Task TestFadeOutIn()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var player = AddPlayer(calm);
        var watch = new Watch(player);
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 0.5f, 0.5f));
        Expect(player.Stream == calm, "REQ-4: the old stream plays on until it is silent");
        Expect(watch.Streams.Count == 0, "REQ-16: no stream_changed yet");
        var last = 1.0f;
        var falling = true;
        var alwaysPlaying = true;
        while (watch.Streams.Count == 0 && player.IsFading())
        {
            await NextFrame();
            alwaysPlaying = alwaysPlaying && player.IsPlaying();
            if (player.Stream == calm)
            {
                falling = falling && player.GetFadeGain() <= last;
                last = player.GetFadeGain();
            }
        }
        Expect(falling && last < 0.8f, "REQ-4: the old stream gets quiet first");
        Expect(watch.Streams.SequenceEqual([fight]), "REQ-16: stream_changed comes when the new stream starts");
        Expect(watch.Gains.SequenceEqual([0.0f]), "REQ-4: the new stream starts silent");
        while (watch.Faded == 0 && player.IsFading())
        {
            await NextFrame();
            alwaysPlaying = alwaysPlaying && player.IsPlaying();
        }
        Expect(alwaysPlaying, "REQ-25: the player plays during the whole change");
        ExpectEqual((watch.PlayingChanges, watch.Finished), (0, 0), "REQ-25: no playing_changed and no finished");
        ExpectEqual(watch.Faded, 1, "REQ-16: fade_finished comes once, not for the silence");
        player.TransitionTo(stream: calm, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 0.2f, 0.0f));
        await WaitUntil(() => player.Stream == calm);
        Expect(watch.Gains.SequenceEqual([0.0f, 1.0f]), "REQ-5: with a fade in of 0 the first hit has full volume");
        player.QueueFree();
    }

    // REQ-9
    private async Task TestSameStream()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var player = AddPlayer(calm);
        var watch = new Watch(player);
        var playback = player.GetStreamPlayback();
        player.TransitionTo(stream: calm);
        Expect(!player.IsFading() && player.GetStreamPlayback() == playback, "REQ-9: the same stream goes on");
        player.TransitionTo(stream: fight);
        playback = player.GetStreamPlayback();
        await Wait(0.2);
        var gain = player.GetFadeGain();
        player.TransitionTo(stream: fight);
        Expect(player.GetStreamPlayback() == playback, "REQ-9: asked for twice, the new stream does not start twice");
        ExpectEqual(player.GetFadeGain(), gain, "REQ-9: and keeps its volume");
        Expect(watch.Streams.SequenceEqual([fight]), "REQ-9: stream_changed comes once");
        player.QueueFree();
    }

    // REQ-10
    private async Task TestThirdStream()
    {
        var player = AddPlayer(Song("calm"));
        var watch = new Watch(player);
        var fight = Song("fight");
        var boss = Song("boss");
        var linear = Transition(AudioStreamTransition.ModeEnum.Crossfade, 0.6f, 0.6f);
        player.TransitionTo(stream: fight, transition: linear);
        await Wait(0.3);
        player.TransitionTo(stream: boss, transition: linear);
        Expect(player.Stream == boss, "REQ-10: a third stream starts in the middle of a change");
        await WaitUntil(() => !player.IsFading());
        Expect(player.Stream == boss && player.IsPlaying(), "REQ-10: in the end only the last stream plays");
        Expect(watch.Streams.SequenceEqual([fight, boss]), "REQ-10: every stream started once");
        ExpectEqual(watch.Faded, 1, "REQ-10: only the last change reached full volume");
        player.QueueFree();
    }

    // REQ-10, REQ-11
    private async Task TestTurnedAround()
    {
        var calm = Song("calm");
        var player = AddPlayer(calm);
        var playback = player.GetStreamPlayback();
        var linear = Transition(AudioStreamTransition.ModeEnum.Crossfade, 1.0f, 1.0f);
        player.TransitionTo(stream: Song("fight"), transition: linear);
        await Wait(0.3);
        var heard = 1.0f - player.GetFadeGain(); // Both fades are linear and equally long.
        player.TransitionTo(stream: calm, transition: linear);
        Expect(player.Stream == calm && player.GetStreamPlayback() == playback, "REQ-11: turned around, the old stream goes on where it is");
        Expect(Mathf.Abs(player.GetFadeGain() - heard) < 0.05f, $"REQ-10: from the volume that I hear ({player.GetFadeGain():F2}, {heard:F2})");
        await WaitUntil(() => !player.IsFading());
        ExpectEqual(player.GetFadeGain(), 1.0f, "REQ-11: back to full volume");
        player.QueueFree();
    }

    // REQ-12, REQ-37
    private async Task TestPause()
    {
        var fight = Song("fight");
        var crossfading = AddPlayer(Song("calm"));
        var waiting = AddPlayer(Song("calm"));
        var always = AddPlayer(Song("calm"));
        always.ProcessMode = ProcessModeEnum.Always;
        var crossfade = Transition(AudioStreamTransition.ModeEnum.Crossfade, 1.0f, 1.0f);
        crossfading.TransitionTo(stream: fight, transition: crossfade);
        always.TransitionTo(stream: fight, transition: crossfade);
        waiting.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 0.9f, 0.2f));
        await Wait(0.3);
        foreach (var pausedBy in new[] { "game", "player" })
        {
            if (pausedBy == "game")
            {
                GetTree().Paused = true;
            }
            else
            {
                crossfading.StreamPaused = true;
                waiting.StreamPaused = true;
            }
            await Wait(0.15); // The mixer ends its block.
            var gains = (crossfading.GetFadeGain(), waiting.GetFadeGain());
            var position = crossfading.GetPlaybackPosition();
            var alwaysPosition = always.GetPlaybackPosition();
            await Wait(0.9); // Longer than each change still needs.
            ExpectEqual((crossfading.GetFadeGain(), waiting.GetFadeGain()), gains, $"REQ-12: a paused {pausedBy} holds the volumes");
            ExpectEqual(crossfading.GetPlaybackPosition(), position, $"REQ-37: a paused {pausedBy} holds the position");
            Expect(waiting.Stream != fight, $"REQ-37: a paused {pausedBy} holds the waiting stream");
            Expect(always.GetPlaybackPosition() > alwaysPosition, "REQ-37: a player that always runs plays on");
            GetTree().Paused = false;
            crossfading.StreamPaused = false;
            waiting.StreamPaused = false;
            await Wait(0.1);
            Expect(crossfading.GetFadeGain() > gains.Item1 && crossfading.GetFadeGain() < 1.0f, "REQ-12: the change goes on where it stopped");
        }
        ExpectEqual(always.GetFadeGain(), 1.0f, "REQ-37: the change of a player that always runs ended in the pause");
        await WaitUntil(() => waiting.Stream == fight && !waiting.IsFading() && !crossfading.IsFading());
        Expect(waiting.Stream == fight && waiting.IsPlaying(), "REQ-37: the waiting stream starts after the pause");
        ExpectEqual(crossfading.GetFadeGain(), 1.0f, "REQ-12: the change ends at full volume");
        crossfading.QueueFree();
        waiting.QueueFree();
        always.QueueFree();
    }

    // REQ-13
    private async Task TestOtherCalls()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var boss = Song("boss");
        var players = new List<AudioStreamPlayer>();
        for (var i = 0; i < 4; i++)
        {
            players.Add(AddPlayer(calm));
            players[i].TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 0.3f, 0.3f));
        }
        await NextFrame();
        players[0].Stop();
        players[1].Play();
        players[2].Stream = boss;
        RemoveChild(node: players[3]);
        Expect(!players[0].IsPlaying() && !players[0].IsFading(), "REQ-13: stop() ends the change");
        Expect(players[1].IsPlaying() && !players[1].IsFading(), "REQ-13: play() ends the change");
        ExpectEqual(players[1].GetFadeGain(), 1.0f, "REQ-13: play() starts at full volume");
        Expect(!players[2].IsPlaying() && !players[2].IsFading(), "REQ-13: another stream ends the change");
        await Wait(0.6);
        Expect(players[0].Stream == calm && players[1].Stream == calm && players[2].Stream == boss, "REQ-13: the waiting stream does not start any more");
        Expect(players[3].Stream == calm, "REQ-13: nor does it in a removed player");
        foreach (var player in players)
        {
            player.Free();
        }
        var crossfading = AddPlayer(calm);
        crossfading.TransitionTo(stream: fight);
        RemoveChild(node: crossfading);
        Expect(!crossfading.IsPlaying(), "REQ-13: a removed player is silent");
        crossfading.Free();
    }

    // REQ-14
    private async Task TestOldStreamEndsEarly()
    {
        var player = AddPlayer(Silence(0.4));
        var watch = new Watch(player);
        var fight = Song("fight");
        var start = _time;
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 6.0f, 0.2f));
        await WaitUntil(() => player.Stream == fight);
        Expect(player.Stream == fight && _time - start < 3.0, "REQ-14: if the old stream ends early, the new one starts at once");
        ExpectEqual((watch.Finished, watch.PlayingChanges), (0, 0), "REQ-14: my script does not hear that the old one ended");
        player.QueueFree();
    }

    // REQ-15
    private async Task TestNothingPlays()
    {
        var player = new AudioStreamPlayer();
        AddChild(node: player);
        var watch = new Watch(player);
        var fight = Song("fight");
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 6.0f, 0.3f));
        Expect(player.Stream == fight && player.IsPlaying(), "REQ-15: if nothing plays, the new stream does not wait");
        ExpectEqual(player.GetFadeGain(), 0.0f, "REQ-15: it fades in");
        await WaitUntil(() => watch.Faded > 0);
        ExpectEqual(player.GetFadeGain(), 1.0f, "REQ-15: to full volume");
        player.QueueFree();
    }

    // REQ-17
    private async Task TestPlayer2D()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var player = new AudioStreamPlayer2D { Stream = calm };
        var faded = 0;
        player.FadeFinished += () => faded++;
        AddChild(node: player);
        player.Play();
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.Crossfade, 0.3f, 0.3f));
        Expect(player.Stream == fight && player.IsFading(), "REQ-17: AudioStreamPlayer2D crossfades");
        await WaitUntil(() => !player.IsFading());
        ExpectEqual((player.GetFadeGain(), faded), (1.0f, 1), "REQ-17: AudioStreamPlayer2D reaches full volume");
        player.TransitionTo(stream: calm, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 0.3f, 0.3f));
        Expect(player.Stream == fight, "REQ-17: AudioStreamPlayer2D fades out first");
        await WaitUntil(() => faded > 1);
        Expect(player.Stream == calm && player.IsPlaying(), "REQ-17: AudioStreamPlayer2D plays the stream that waited");
        player.QueueFree();
    }

    // REQ-17
    private async Task TestPlayer3D()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var player = new AudioStreamPlayer3D { Stream = calm };
        var faded = 0;
        player.FadeFinished += () => faded++;
        AddChild(node: player);
        player.Play();
        player.TransitionTo(stream: fight, transition: Transition(AudioStreamTransition.ModeEnum.Crossfade, 0.3f, 0.3f));
        Expect(player.Stream == fight && player.IsFading(), "REQ-17: AudioStreamPlayer3D crossfades");
        await WaitUntil(() => !player.IsFading());
        ExpectEqual((player.GetFadeGain(), faded), (1.0f, 1), "REQ-17: AudioStreamPlayer3D reaches full volume");
        player.TransitionTo(stream: calm, transition: Transition(AudioStreamTransition.ModeEnum.FadeOutIn, 0.3f, 0.3f));
        Expect(player.Stream == fight, "REQ-17: AudioStreamPlayer3D fades out first");
        await WaitUntil(() => faded > 1);
        Expect(player.Stream == calm && player.IsPlaying(), "REQ-17: AudioStreamPlayer3D plays the stream that waited");
        player.QueueFree();
    }

    private static void AnnounceErrors(int count, string reason)
    {
        for (var number = 1; number <= count; number++)
        {
            GD.Print($"  expected error: {reason} ({number} of {count})");
        }
    }

    // REQ-20
    private async Task TestWrongValues()
    {
        var transition = new AudioStreamTransition();
        var list = new AudioStreamTransitions();
        var player = AddPlayer(Song("calm"));
        var playback = player.GetStreamPlayback();
        ExpectEqual(_log.Take(), "", "no error until here");
        AnnounceErrors(8, "wrong values");
        transition.FadeOutDuration = -1.0f;
        var fadeOutError = _log.Take();
        transition.FadeInDuration = -1.0f;
        var fadeInError = _log.Take();
        transition.FadeInDuration = float.NaN;
        var nanError = _log.Take();
        transition.Mode = (AudioStreamTransition.ModeEnum)99;
        var modeError = _log.Take();
        transition.Curve = (AudioMixerServer.FadeCurve)99;
        var curveError = _log.Take();
        list.AddRule(rule: null);
        var ruleError = _log.Take();
        list.RemoveRule(index: 0);
        var indexError = _log.Take();
        player.TransitionTo(stream: null);
        var streamError = _log.Take();
        ExpectEqual(fadeOutError, "The fade out cannot take a negative time: -1 s. Nothing changed.", "REQ-20: a negative fade out is an error");
        ExpectEqual(fadeInError, "The fade in cannot take a negative time: -1 s. Nothing changed.", "REQ-20: a negative fade in is an error");
        Expect(nanError != "", "REQ-20: a time that is no number is an error");
        Expect(modeError != "", "REQ-20: an unknown mode is an error");
        Expect(curveError != "", "REQ-20: an unknown curve is an error");
        ExpectEqual((transition.FadeOutDuration, transition.FadeInDuration, (int)transition.Mode, (int)transition.Curve), (1.0f, 1.0f, 1, 3), "REQ-20: the old values stay");
        Expect(ruleError != "" && indexError != "", "REQ-20: no rule and an index outside of the list are errors");
        ExpectEqual(streamError, "Cannot change to a null stream; use fade_out() to fade to silence.", "REQ-20: no stream is an error");
        await Wait(0.1);
        Expect(player.IsPlaying() && !player.IsFading() && player.GetStreamPlayback() == playback, "REQ-20: the music goes on");
        player.QueueFree();
    }

    // REQ-27, REQ-28: each step takes away the transition that counted before.
    private async Task TestOrderOfTheLists()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var player = AddPlayer(calm);
        var own = new AudioStreamTransitions { DefaultTransition = Transition(AudioStreamTransition.ModeEnum.Crossfade, 8.0f, 8.0f) };
        own.AddRule(rule: Rule("", "fight", 2.0f)); // Less close than the rule of the project.
        player.Transitions = own;
        var saved = new AudioStreamTransitions { DefaultTransition = Transition(AudioStreamTransition.ModeEnum.Crossfade, 16.0f, 16.0f) };
        saved.AddRule(rule: Rule("calm", "fight", 4.0f));
        var project = UseProjectList(saved, "order");

        ExpectEqual(await SecondsOfChange(player, calm, fight, Transition(AudioStreamTransition.ModeEnum.Crossfade, 1.0f, 1.0f)), 1, "REQ-28: first the transition in the call");
        ExpectEqual(await SecondsOfChange(player, calm, fight), 2, "REQ-27, REQ-28: then the rule of the player");
        own.RemoveRule(index: 0);
        ExpectEqual(await SecondsOfChange(player, calm, fight), 4, "REQ-28: then the rule of the project");
        project.RemoveRule(index: 0);
        ExpectEqual(await SecondsOfChange(player, calm, fight), 8, "REQ-28: then the general transition of the player");
        player.Transitions = null;
        ExpectEqual(await SecondsOfChange(player, calm, fight), 16, "REQ-28: then the general transition of the project");
        ProjectSettings.SetSetting(name: ListSetting, value: "");
        player.QueueFree();
    }

    // REQ-26, REQ-32
    private async Task TestProjectList()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var list = new AudioStreamTransitions();
        list.AddRule(rule: Rule("calm", "fight", 4.0f));
        UseProjectList(list, "project");

        var player = AddPlayer(calm);
        Expect(!player.IsFading() && player.GetFadeGain() == 1.0f, "REQ-32: play() of AudioStreamPlayer uses no list");
        ExpectEqual(await SecondsOfChange(player, calm, fight), 4, "REQ-26: AudioStreamPlayer uses the list of the project");
        player.QueueFree();

        var player2D = new AudioStreamPlayer2D { Stream = calm };
        AddChild(node: player2D);
        player2D.Play();
        Expect(!player2D.IsFading() && player2D.GetFadeGain() == 1.0f, "REQ-32: play() of AudioStreamPlayer2D uses no list");
        var start = _time;
        player2D.TransitionTo(stream: fight);
        await WaitUntil(() => _time - start >= LookAfter);
        ExpectEqual(FadeSeconds(start, player2D.GetFadeGain()), 4, "REQ-26: AudioStreamPlayer2D uses the list of the project");
        player2D.QueueFree();

        var player3D = new AudioStreamPlayer3D { Stream = calm };
        AddChild(node: player3D);
        player3D.Play();
        Expect(!player3D.IsFading() && player3D.GetFadeGain() == 1.0f, "REQ-32: play() of AudioStreamPlayer3D uses no list");
        start = _time;
        player3D.TransitionTo(stream: fight);
        await WaitUntil(() => _time - start >= LookAfter);
        ExpectEqual(FadeSeconds(start, player3D.GetFadeGain()), 4, "REQ-26: AudioStreamPlayer3D uses the list of the project");
        player3D.QueueFree();
        ProjectSettings.SetSetting(name: ListSetting, value: "");
    }

    // REQ-40
    private async Task TestBrokenProjectList()
    {
        var calm = Song("calm");
        var fight = Song("fight");
        var player = AddPlayer(calm);
        var other = AddPlayer(calm);
        ProjectSettings.SetSetting(name: ListSetting, value: "res://music/missing.tres");
        ExpectEqual(_log.Take(), "", "no error until here");
        AnnounceErrors(1, "a missing list");
        player.TransitionTo(stream: fight);
        other.TransitionTo(stream: fight);
        ExpectEqual(_log.Take(), "Cannot load the audio stream transitions \"res://music/missing.tres\" (project setting \"audio/transitions/default_list\").", "REQ-40: a missing list gives one error");
        Expect(player.Stream == fight && player.IsFading() && other.Stream == fight, "REQ-40: the change works as without a list");
        player.Transitions = new AudioStreamTransitions { DefaultTransition = Transition(AudioStreamTransition.ModeEnum.Crossfade, 4.0f, 4.0f) };
        ExpectEqual(await SecondsOfChange(player, calm, fight), 4, "REQ-40: the list of the player still counts");
        ProjectSettings.SetSetting(name: ListSetting, value: "");
        player.QueueFree();
        other.QueueFree();
    }

    // REQ-32, REQ-33, REQ-36: two tracks of 2 seconds, so a crossfade of 1 second starts the next one after 1 second.
    private async Task TestPlaylists()
    {
        var watches = new Dictionary<string, Watch>();
        foreach (var kind in new[] { "no list", "crossfade", "fade out and in", "shuffled" })
        {
            var playlist = new AudioStreamPlaylist { Shuffle = kind == "shuffled" };
            playlist.AddStream(stream: Song("forest", 2.0));
            playlist.AddStream(stream: Song("river", 2.0));
            var player = new AudioStreamPlayer { Stream = playlist };
            if (kind != "no list")
            {
                var mode = kind == "fade out and in" ? AudioStreamTransition.ModeEnum.FadeOutIn : AudioStreamTransition.ModeEnum.Crossfade;
                player.Transitions = new AudioStreamTransitions { DefaultTransition = Transition(mode, 1.0f, 1.0f) };
            }
            AddChild(node: player);
            watches[kind] = new Watch(player);
            player.Play();
        }
        await WaitUntil(() => watches.Values.All(watch => watch.Tracks.Count >= 3), 15.0);
        var none = watches["no list"];
        var early = watches["crossfade"];
        var late = watches["fade out and in"];
        var shuffled = watches["shuffled"];
        Expect(none.Tracks.Take(3).SequenceEqual([0L, 1L, 0L]), "REQ-32: without a list the tracks follow each other");
        Expect(none.TrackGap(0) > 1.6, $"REQ-32: at the end of the old one, as before ({none.TrackGap(0):F2} s)");
        Expect(early.Tracks.Take(3).SequenceEqual([0L, 1L, 0L]), "REQ-33: with a list the order stays");
        Expect(early.TrackGap(0) is > 0.6 and < 1.4, $"REQ-33: a crossfade starts the next track early ({early.TrackGap(0):F2} s)");
        Expect(early.TrackGap(1) is > 0.6 and < 1.4, $"REQ-33: also when the playlist starts over ({early.TrackGap(1):F2} s)");
        Expect(early.TrackPositions.Count > 1 && early.TrackPositions[1] < 0.5, "REQ-36: track_changed comes when the new track starts to sound");
        Expect(late.TrackGap(0) > 1.6, $"REQ-33: a fade out and in starts no track early ({late.TrackGap(0):F2} s)");
        Expect(shuffled.TrackGap(0) is > 0.6 and < 1.4, $"REQ-33: shuffled too ({shuffled.TrackGap(0):F2} s)");
        foreach (var watch in watches.Values)
        {
            watch.Player.QueueFree();
        }
    }

    // REQ-41: a small game exports only its main scene, which does not name the list.
    private void TestExport()
    {
        if (!OS.HasFeature(tagName: "editor") || !OS.HasFeature(tagName: "pc"))
        {
            GD.Print("  SKIP  REQ-41 needs the editor to export");
            return;
        }
        DirAccess.MakeDirRecursiveAbsolute(path: Game + "/music");
        ExpectEqual(ResourceSaver.Save(resource: Transition(AudioStreamTransition.ModeEnum.Cut, 1.0f, 1.0f), path: Game + "/music/cut.tres"), Error.Ok, "the transition of the game is saved");
        Write(Game + "/music/transitions.tres", "[gd_resource type=\"AudioStreamTransitions\" format=3]\n\n[ext_resource type=\"AudioStreamTransition\" path=\"res://music/cut.tres\" id=\"1\"]\n\n[resource]\ndefault_transition = ExtResource(\"1\")\n");
        Write(Game + "/project.godot", "config_version=5\n\n[application]\n\nconfig/name=\"stream-transitions-game\"\nrun/main_scene=\"res://main.tscn\"\n\n[audio]\n\ntransitions/default_list=\"res://music/transitions.tres\"\n");
        Write(Game + "/export_presets.cfg", "[preset.0]\n\nname=\"Game\"\nplatform=\"Windows Desktop\"\nrunnable=true\nexport_filter=\"scenes\"\nexport_files=PackedStringArray(\"res://main.tscn\")\ninclude_filter=\"\"\nexclude_filter=\"\"\nexport_path=\"\"\n\n[preset.0.options]\n");
        Write(Game + "/main.gd", "extends Node\n\nfunc _ready() -> void:\n\tvar list = load(ProjectSettings.get_setting(\"audio/transitions/default_list\"))\n\tprint(\"MODE %d\" % list.default_transition.mode)\n");
        Write(Game + "/main.tscn", "[gd_scene load_steps=2 format=3]\n\n[ext_resource type=\"Script\" path=\"res://main.gd\" id=\"1\"]\n\n[node name=\"Main\" type=\"Node\"]\nscript = ExtResource(\"1\")\n");
        var folder = ProjectSettings.GlobalizePath(path: Game);
        var output = new Godot.Collections.Array();
        OS.Execute(path: OS.GetExecutablePath(), arguments: ["--headless", "--path", folder, "--export-pack", "Game", folder + "/game.pck"], output: output, readStderr: true);
        Expect(FileAccess.FileExists(path: Game + "/game.pck"), "the game is exported");
        output.Clear();
        OS.Execute(path: OS.GetExecutablePath(), arguments: ["--headless", "--main-pack", folder + "/game.pck", "--quit-after", "10"], output: output, readStderr: true);
        Expect(output.ToString().Contains("MODE 0"), "REQ-41: the exported game has the list and its transition");
        RemoveFolder(Game);
    }

    /// <summary>Changes from one stream to another and returns how many seconds the linear fade in takes: 1, 2, 4, 8 or 16.</summary>
    private async Task<int> SecondsOfChange(AudioStreamPlayer player, AudioStream from, AudioStream to, AudioStreamTransition transition = null)
    {
        player.Stream = from;
        player.Play();
        var start = _time;
        player.TransitionTo(stream: to, transition: transition);
        await WaitUntil(() => _time - start >= LookAfter);
        return FadeSeconds(start, player.GetFadeGain());
    }

    private int FadeSeconds(double start, float gain)
    {
        var seconds = (_time - start) / Math.Max(gain, 0.001);
        return (int)Math.Round(Math.Pow(2.0, Math.Round(Math.Log2(seconds))));
    }

    private AudioStreamTransitions UseProjectList(AudioStreamTransitions list, string listName)
    {
        var path = Save(list, listName);
        ProjectSettings.SetSetting(name: ListSetting, value: path);
        return GD.Load<AudioStreamTransitions>(path: path);
    }

    private string Save(Resource resource, string fileName, string extension = "tres")
    {
        var path = $"user://stream_transitions_cs_{fileName}.{extension}";
        ExpectEqual(ResourceSaver.Save(resource: resource, path: path), Error.Ok, $"{path} is saved");
        _saved.Add(path);
        return path;
    }

    private static void Write(string path, string text)
    {
        using var file = FileAccess.Open(path: path, flags: FileAccess.ModeFlags.Write);
        file.StoreString(@string: text);
    }

    private static void RemoveFolder(string path)
    {
        using var folder = DirAccess.Open(path: path);
        folder.IncludeHidden = true;
        foreach (var child in folder.GetDirectories())
        {
            RemoveFolder(path.PathJoin(child));
        }
        foreach (var file in folder.GetFiles())
        {
            folder.Remove(path: file);
        }
        DirAccess.RemoveAbsolute(path: path);
    }

    private static AudioStreamTransition Transition(AudioStreamTransition.ModeEnum mode, float fadeOut, float fadeIn)
    {
        return new AudioStreamTransition
        {
            Mode = mode,
            Curve = AudioMixerServer.FadeCurve.Linear,
            FadeOutDuration = fadeOut,
            FadeInDuration = fadeIn,
        };
    }

    /// <summary>A rule with a crossfade. An empty name is an empty side.</summary>
    private static AudioStreamTransitionRule Rule(string from, string to, float seconds)
    {
        return new AudioStreamTransitionRule
        {
            FromPath = from == "" ? "" : SongPath(from),
            ToPath = to == "" ? "" : SongPath(to),
            Transition = Transition(AudioStreamTransition.ModeEnum.Crossfade, seconds, seconds),
        };
    }

    private static string SongPath(string songName) => $"res://music/{songName}.wav";

    /// <summary>A song with a path, for the rules. The file does not exist.</summary>
    private static AudioStreamWav Song(string songName, double seconds = 30.0)
    {
        var song = Silence(seconds);
        song.TakeOverPath(path: SongPath(songName));
        return song;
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

    private AudioStreamPlayer AddPlayer(AudioStream stream)
    {
        var player = new AudioStreamPlayer { ProcessMode = ProcessModeEnum.Pausable, Stream = stream };
        AddChild(node: player);
        player.Play();
        return player;
    }

    private async Task Wait(double seconds)
    {
        await ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);
    }

    private async Task NextFrame()
    {
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitUntil(Func<bool> condition, double seconds = 5.0)
    {
        var end = _time + seconds;
        while (_time < end && !condition())
        {
            await NextFrame();
        }
    }
}
