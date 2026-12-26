using Godot;

namespace TruelyInteractive.StreamTransitions;

/// <summary>Minimal example of Stream Transitions: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node2D
{
    private const string Res = "res://stream-transitions/resources/";
    private const string ListSetting = "audio/transitions/default_list";

    [Export] public AudioStreamPlayer Music { get; set; }
    [Export] public AudioStream Calm { get; set; }
    [Export] public AudioStream Fight { get; set; }
    [Export] public AudioStream Victory { get; set; }
    [Export] public AudioStream News { get; set; }
    [Export] public AudioStreamTransition ToFight { get; set; }
    [Export] public AudioStreamTransition ToCalm { get; set; }

    public override async void _Ready()
    {
        // 1. Make the files.
        GD.Print($"To fight: {ToFight.FadeOutDuration:0.0} s out, {ToFight.FadeInDuration:0.0} s in");
        GD.Print($"To calm: {ToCalm.FadeOutDuration:0.0} s out, then {ToCalm.FadeInDuration:0.0} s in");

        // 2. Start the fight music (the player walks into the arena and out again).
        var arena = GetNode<Area2D>(path: "Arena");
        var player = GetNode<CharacterBody2D>(path: "Player");
        arena.BodyEntered += OnBodyEntered;
        arena.BodyExited += OnBodyExited;
        Music.Stream = Calm;
        Music.Play();
        player.Position = arena.Position;
        await ToSignal(arena, Area2D.SignalName.BodyEntered);
        GD.Print("In the arena: ", Music.Stream.ResourcePath.GetFile());
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);
        player.Position = Vector2.Zero;
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);
        GD.Print("Outside again: ", Music.Stream.ResourcePath.GetFile());

        // 3. Let the first drum hit through.
        var drumHit = (AudioStreamTransition)ToFight.Duplicate();
        drumHit.Mode = AudioStreamTransition.ModeEnum.FadeOutIn;
        drumHit.FadeInDuration = 0.0f;
        Music.TransitionTo(stream: Fight, transition: drumHit);
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);
        GD.Print("Drum hit: ", Music.Stream.ResourcePath.GetFile());

        // 4. Change without a file.
        Music.TransitionTo(stream: Calm);
        GD.Print("Crossfade without a file: ", Music.IsFading());
        OnBossDefeated();
        GD.Print("Boss defeated: ", Music.Stream.ResourcePath.GetFile());

        // 5. One list for the whole game (all guides share one project, so the script sets it instead of the Project Settings).
        var oldList = ProjectSettings.GetSetting(name: ListSetting).AsString();
        ProjectSettings.SetSetting(name: ListSetting, value: Res + "transitions.tres");
        Music.TransitionTo(stream: Calm); // Finds the rule from any stream to calm.
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);
        Music.TransitionTo(stream: Fight); // Finds the rule from calm to fight.
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);
        GD.Print("With the list: ", Music.Stream.ResourcePath.GetFile());
        var radio = GetNode<AudioStreamPlayer2D>(path: "Radio");
        radio.Transitions = GD.Load<AudioStreamTransitions>(path: Res + "radio_transitions.tres");

        // 6. Let the songs of a playlist flow into each other.
        var playlist = new AudioStreamPlaylist();
        playlist.AddStream(stream: GD.Load<AudioStream>(path: Res + "forest.ogg"));
        playlist.AddStream(stream: GD.Load<AudioStream>(path: Res + "river.ogg"));
        Music.TrackChanged += OnTrackChanged;
        Music.Stream = playlist;
        // The default transition of the list. Start 2 s before its crossfade, so that the example is short.
        var gentle = GD.Load<AudioStreamTransition>(path: Res + "gentle.tres");
        var startAt = playlist.GetStreamLength(index: 0) - gentle.FadeOutDuration - 2.0;
        Music.Play(fromPosition: (float)startAt);
        await ToSignal(Music, AudioStreamPlayer.SignalName.TrackChanged);
        var started = Time.GetTicksMsec();
        await ToSignal(Music, AudioStreamPlayer.SignalName.TrackChanged);
        var nextAt = startAt + (Time.GetTicksMsec() - started) / 1000.0;
        GD.Print($"The next song started at {nextAt:0.0} s of {playlist.GetStreamLength(index: 0):0.0} s");
        await ToSignal(GetTree().CreateTimer(timeSec: gentle.FadeInDuration), SceneTreeTimer.SignalName.Timeout); // Hear the whole crossfade.

        // 7. Know when it is done.
        Music.StreamChanged += OnStreamChanged;
        Music.FadeFinished += OnFadeFinished;
        Music.TransitionTo(stream: Calm);
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);

        // 9. Change a sound at a place.
        radio.Stream = Victory;
        radio.Play();
        radio.TransitionTo(stream: News, transition: ToCalm);
        await ToSignal(radio, AudioStreamPlayer2D.SignalName.StreamChanged);
        GD.Print("Radio: ", radio.Stream.ResourcePath.GetFile());

        // 10. Pause and stop.
        GetTree().Paused = true;
        // The music stops with the next mix of the audio server. A timer alone can end before it, if a frame was slow.
        var pausedAt = Time.GetTicksUsec();
        while (AudioServer.GetTimeSinceLastMix() > (Time.GetTicksUsec() - pausedAt) / 1000000.0)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        await ToSignal(GetTree().CreateTimer(timeSec: 0.1), SceneTreeTimer.SignalName.Timeout);
        var positionInPause = Music.GetPlaybackPosition();
        await ToSignal(GetTree().CreateTimer(timeSec: 0.3), SceneTreeTimer.SignalName.Timeout);
        GD.Print("Stands still in a pause: ", Music.GetPlaybackPosition() == positionInPause);
        GetTree().Paused = false;
        radio.Stop();
        Music.FadeOut(duration: 0.5f);
        await ToSignal(Music, AudioStreamPlayer.SignalName.FadeFinished);
        GD.Print("Playing: ", Music.Playing, ", radio: ", radio.Playing);

        ProjectSettings.SetSetting(name: ListSetting, value: oldList);
        GD.Print("List of the project as before: ", ProjectSettings.GetSetting(name: ListSetting).AsString() == oldList);
        GetTree().Quit();
    }

    private void OnBodyEntered(Node2D body)
    {
        Music.TransitionTo(stream: Fight, transition: ToFight);
    }

    private void OnBodyExited(Node2D body)
    {
        Music.TransitionTo(stream: Calm, transition: ToCalm);
    }

    private void OnBossDefeated()
    {
        var cut = new AudioStreamTransition { Mode = AudioStreamTransition.ModeEnum.Cut };
        Music.TransitionTo(stream: Victory, transition: cut);
    }

    private void OnTrackChanged(long index, AudioStream stream)
    {
        var nowPlaying = GetNode<Label>(path: "NowPlaying");
        nowPlaying.Text = stream.ResourcePath.GetFile();
        GD.Print("Now playing: ", nowPlaying.Text);
    }

    private void OnStreamChanged(AudioStream stream)
    {
        var nowPlaying = GetNode<Label>(path: "NowPlaying");
        nowPlaying.Text = stream.ResourcePath.GetFile();
        GD.Print("Now playing: ", nowPlaying.Text);
    }

    private void OnFadeFinished()
    {
        GetNode<ColorRect>(path: "Gate").Hide();
        GD.Print("Gate open");
    }
}
