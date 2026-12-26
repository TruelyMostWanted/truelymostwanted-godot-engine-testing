using System.Collections.Generic;
using System.Linq;
using Godot;

namespace TruelyInteractive.StreamTransitionAreas;

/// <summary>
/// The walk of the guide: a forest, a city beside it and a tavern in the city. The areas change the music with no script,
/// this script only moves the walker and shows what plays. Without a window it checks the walk once and quits.
/// Keys: A and D walk, B crosses the city border five times in a row, P pauses. Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Node3D
{
    private const float Speed = 6.0f;
    private const float Border = -4.0f;

    /// <summary>Where the walker goes by himself, in meters along the road.</summary>
    [Export] public float[] Stops = [2, 11, 2, -20];

    /// <summary>What the check without a window has to hear.</summary>
    [Export] public string[] Songs = ["forest", "calm", "river", "calm", "forest"];

    private readonly List<string> _heard = [];
    private readonly bool _isChecking = DisplayServer.GetName() == "headless";
    private List<float> _route = [];
    private bool _isSteered;
    private CharacterBody3D _walker;
    private AudioStreamPlayer _music;
    private AudioStreamPlayer _rain;
    private AudioStreamPlayer _crowd;
    private Label _info;

    public override void _Ready()
    {
        _walker = GetNode<CharacterBody3D>(path: "Level/Walker");
        _music = GetNode<AudioStreamPlayer>(path: "Level/Music");
        _rain = GetNode<AudioStreamPlayer>(path: "Level/Rain");
        _crowd = GetNode<AudioStreamPlayer>(path: "Level/Crowd");
        _info = GetNode<Label>(path: "Info");
        _route = [.. Stops];
        _music.StreamChanged += OnMusicChanged;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (GetTree().Paused)
        {
            return;
        }
        float direction = Input.GetAxis(negativeAction: "ui_left", positiveAction: "ui_right");
        direction += Input.IsPhysicalKeyPressed(Key.D) ? 1.0f : 0.0f;
        direction -= Input.IsPhysicalKeyPressed(Key.A) ? 1.0f : 0.0f;
        if (direction != 0.0f)
        {
            _isSteered = true;
            _route.Clear();
        }
        else if (_route.Count > 0)
        {
            float way = _route[0] - _walker.Position.X;
            direction = Mathf.Sign(way);
            if (Mathf.Abs(way) < 0.2f)
            {
                _route.RemoveAt(0);
                if (_route.Count == 0)
                {
                    OnWalkEnded();
                }
            }
        }
        _walker.Velocity = new Vector3(Mathf.Clamp(direction, -1.0f, 1.0f) * Speed, 0, 0);
        _walker.MoveAndSlide();
    }

    public override void _Process(double delta)
    {
        string place = GetTree().Paused ? "Paused" : $"{_walker.Position.X:0} m";
        _info.Text = $"{place}\nMusic: {Describe(_music)}\nRain: {Describe(_rain)}\nCrowd: {_crowd.VolumeDb:0} dB\n\nA, D: walk   B: cross the border five times   P: pause";
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }
        if (key.PhysicalKeycode == Key.P)
        {
            GetTree().Paused = !GetTree().Paused;
        }
        else if (key.PhysicalKeycode == Key.B)
        {
            _isSteered = true;
            _route.Clear();
            for (int i = 0; i < 5; i++)
            {
                _route.Add(Border + 1.5f);
                _route.Add(Border - 1.5f);
            }
        }
    }

    private static string Describe(AudioStreamPlayer player)
    {
        return player.Playing ? $"{player.Stream.ResourcePath.GetFile()}, {player.GetFadeGain() * 100.0f:0} %" : "silent";
    }

    private async void OnMusicChanged(AudioStream stream)
    {
        string song = stream.ResourcePath.GetFile().GetBaseName();
        _heard.Add(song);
        GD.Print($"{_walker.Position.X:0} m: {song}");
        if (_isChecking && song == "calm" && _heard.Count(heard => heard == song) == 1)
        {
            await ToSignal(GetTree().CreateTimer(timeSec: 1.1), SceneTreeTimer.SignalName.Timeout);
            GD.Print($"City music 1 s after the gate: {_music.GetFadeGain() * 100.0f:0} %");
            if (_music.GetFadeGain() < 1.0f)
            {
                Fail("The city music is not at full volume.");
            }
        }
    }

    private async void OnWalkEnded()
    {
        if (_isChecking)
        {
            if (!_heard.SequenceEqual(Songs))
            {
                Fail($"Heard {string.Join(", ", _heard)}, not {string.Join(", ", Songs)}.");
                return;
            }
            GetTree().Quit();
        }
        else if (!_isSteered)
        {
            await ToSignal(GetTree().CreateTimer(timeSec: 8.0), SceneTreeTimer.SignalName.Timeout); // Hear the rain come back.
            if (!_isSteered)
            {
                _route = [.. Stops];
            }
        }
    }

    private void Fail(string message)
    {
        GD.PushError(message);
        SetPhysicsProcess(false);
        GetTree().Quit(exitCode: 1);
    }
}
