using System.Linq;
using Godot;

namespace TruelyInteractive.EnvironmentTransitionAreas;

/// <summary>
/// Changes the environment of the valley: by a key with WorldEnvironment.TransitionTo(), and by walking
/// into the forest, where an EnvironmentTransitionArea3D does it. Without a key it shows a tour.
/// </summary>
/// <remarks>
/// The engine changes sky, fog, light from the sky, exposure and colors. Sun, lamps, rain and wind are no
/// part of an Environment: this script moves them along with the same time and the same curve.
/// </remarks>
public partial class Game : Node3D
{
    private const float IdleSeconds = 8.0f;
    private const float TourSpeed = 2.2f;
    private const float TourLength = 131.0f;
    private static readonly Vector3 Start = new(x: 1.8f, y: 1.5f, z: 58.0f);

    private readonly Environment _clearDay = GD.Load<Environment>(path: "res://environment-transition-areas/resources/data/clear_day.tres");
    private readonly Environment _evening = GD.Load<Environment>(path: "res://environment-transition-areas/resources/data/evening.tres");
    private readonly Environment _stormNight = GD.Load<Environment>(path: "res://environment-transition-areas/resources/data/storm_night.tres");
    private readonly Environment _foggyForest = GD.Load<Environment>(path: "res://environment-transition-areas/resources/data/foggy_forest.tres");

    /// <summary>What the keys 1, 2 and 3 choose.</summary>
    private readonly EnvironmentTransition[] _transitions =
    [
        GD.Load<EnvironmentTransition>(path: "res://environment-transition-areas/resources/data/in_5s.tres"),
        GD.Load<EnvironmentTransition>(path: "res://environment-transition-areas/resources/data/in_10s.tres"),
        GD.Load<EnvironmentTransition>(path: "res://environment-transition-areas/resources/data/in_15s.tres"),
    ];

    /// <summary>What the key Space goes through.</summary>
    private Environment[] _looks;

    private int _choice;
    private Environment _look;
    private EnvironmentTransition _transition;
    private Companions _from;
    private Companions _now;
    private float _elapsed;
    private bool _isChanging;
    private string _cause = "";

    private float _idle;
    private bool _isTouring;
    private bool _isStartingTour;
    private float _tourTime;
    private int _tourStep;

    private WorldEnvironment _world;
    private EnvironmentTransitionArea3D _forest;
    private DirectionalLight3D _sun;
    private DirectionalLight3D _moon;
    private Node3D _land;
    private Walker _walker;
    private Hud _hud;
    private Curve3D _road;

    public override void _Ready()
    {
        _looks = [_clearDay, _evening, _stormNight, _foggyForest];
        _world = GetNode<WorldEnvironment>(path: "WorldEnvironment");
        _forest = GetNode<EnvironmentTransitionArea3D>(path: "ForestArea");
        _sun = GetNode<DirectionalLight3D>(path: "Sun");
        _moon = GetNode<DirectionalLight3D>(path: "Moon");
        _land = GetNode<Node3D>(path: "Land");
        _walker = GetNode<Walker>(path: "Walker");
        _hud = GetNode<Hud>(path: "Hud");
        _road = GetNode<Path3D>(path: "Land/Road").Curve;

        _world.TransitionFinished += OnTransitionFinished;
        GetWindow().ContentScaleSize = new Vector2I(x: 1280, y: 720);
        GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        Choose(index: 0);
        ShowAtOnce(look: _clearDay);
        if (OS.GetCmdlineUserArgs().Contains(value: "--tour"))
        {
            StartTour();
        }
    }

    public override void _Process(double delta)
    {
        // During a change `Environment` is the look that comes. A new one means: a change has started,
        // from this script or from the area.
        if (_world.Environment != _look)
        {
            FollowChange();
        }
        if (_isChanging)
        {
            _elapsed = Mathf.Min(a: _elapsed + (float)delta, b: _transition.Duration);
            float weight = Tween.InterpolateValue(
                initialValue: 0.0f,
                deltaValue: 1.0f,
                elapsedTime: _elapsed,
                duration: _transition.Duration,
                transType: _transition.Curve,
                easeType: _transition.Ease).AsSingle();
            MoveCompanions(weight: weight);
            _hud.ShowProgress(elapsed: _elapsed, duration: _transition.Duration);
        }

        if (_isTouring)
        {
            RunTour(delta: (float)delta);
        }
        else if (!_isStartingTour)
        {
            _idle += (float)delta;
            if (_idle > IdleSeconds)
            {
                StartTour();
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        bool isKey = @event is InputEventKey or InputEventMouseButton;
        if (!isKey && Input.MouseMode != Input.MouseModeEnum.Captured)
        {
            return;
        }
        _idle = 0.0f;
        if (!isKey || !@event.IsPressed() || @event.IsEcho() || _isStartingTour)
        {
            return;
        }
        if (_isTouring)
        {
            EndTour();
            return;
        }
        if (@event is InputEventKey key)
        {
            switch (key.PhysicalKeycode)
            {
                case Key.Key1 or Key.Key2 or Key.Key3:
                    Choose(index: (int)(key.PhysicalKeycode - Key.Key1));
                    break;
                case Key.Space:
                    int next = (System.Array.IndexOf(array: _looks, value: _look) + 1) % _looks.Length;
                    ChangeTo(look: _looks[next], cause: "Key Space: WorldEnvironment.TransitionTo()");
                    break;
                case Key.T:
                    StartTour();
                    break;
            }
        }
    }

    /// <summary>The chosen seconds count for the key Space and for the forest.</summary>
    private void Choose(int index)
    {
        _choice = index;
        _forest.EnterTransition = _transitions[index];
        _forest.ExitTransition = _transitions[index];
        _hud.ShowChoice(index: index);
    }

    private void ChangeTo(Environment look, string cause)
    {
        _cause = cause;
        _world.TransitionTo(environment: look, transition: _transitions[_choice]);
    }

    private void FollowChange()
    {
        if (_cause.Length == 0)
        {
            _cause = _world.Environment == _forest.EnterEnvironment ? "Forest area: On Enter" : "Forest area: On Exit";
        }
        _hud.ShowChange(from: GetTitle(look: _look), to: GetTitle(look: _world.Environment), cause: _cause);
        _look = _world.Environment;
        _transition = _transitions[_choice];
        _from = _now;
        _elapsed = 0.0f;
        _isChanging = true;
        _cause = "";
    }

    private void OnTransitionFinished(Environment environment)
    {
        if (!_isChanging || environment != _look)
        {
            return;
        }
        _isChanging = false;
        MoveCompanions(weight: 1.0f);
        _hud.ShowProgress(elapsed: _transition.Duration, duration: _transition.Duration);
    }

    /// <summary>A cut: setting the environment by hand ends a running change.</summary>
    private void ShowAtOnce(Environment look)
    {
        _isChanging = false;
        _look = look;
        _world.Environment = look;
        _from = Companions.Of(look: look);
        MoveCompanions(weight: 1.0f);
        _hud.ShowLook(title: GetTitle(look: look));
    }

    private void MoveCompanions(float weight)
    {
        _now = Companions.Mix(from: _from, to: Companions.Of(look: _look), weight: weight);
        // X: height over the horizon, Y: angle to the left of north, where the road leads.
        Vector2 degrees = _now.SunDegrees;
        _sun.RotationDegrees = new Vector3(x: -degrees.X, y: degrees.Y + 180.0f, z: 0.0f);
        _sun.LightColor = _now.SunColor;
        _sun.LightEnergy = _now.SunEnergy * Mathf.SmoothStep(from: -2.0f, to: 5.0f, weight: degrees.X);
        _moon.LightEnergy = _now.MoonEnergy;
        _moon.Visible = _now.MoonEnergy > 0.001f;
        // The land is built by Valley.gd, the stage that both languages share.
        _land.Call(method: "set_weather", _now.Lamps, _now.Rain, _now.Wind);
        _walker.SetWeather(lamps: _now.Lamps, rain: _now.Rain);
    }

    private async void StartTour()
    {
        _isStartingTour = true;
        if (_walker.GlobalPosition.DistanceTo(to: Start) > 2.0f || _look != _clearDay || _isChanging)
        {
            await _hud.Fade(alpha: 1.0f);
            _walker.PutAt(place: Start);
            // The area hears of it two physics frames later: On Exit names the clear day too, so nothing starts.
            ShowAtOnce(look: _clearDay);
            _ = _hud.Fade(alpha: 0.0f);
        }
        _isStartingTour = false;
        _isTouring = true;
        _tourTime = 0.0f;
        _tourStep = 0;
        Choose(index: 0);
        _hud.ShowTour(isOn: true);
    }

    private void RunTour(float delta)
    {
        _tourTime += delta;
        Vector3 here = _walker.GlobalPosition with { Y = 0.0f };
        float along = _road.GetClosestOffset(toPoint: here);
        Vector3 ahead = _road.SampleBaked(offset: along + 3.0f) - here;
        Vector3 view = _road.SampleBaked(offset: along + 9.0f) - here;
        // A glance to the left: at the setting sun, and over the lake at the end.
        float glance = 20.0f * Mathf.Exp(s: -Mathf.Pow(x: (along - 21.0f) / 9.0f, y: 2.0f))
            + 26.0f * Mathf.SmoothStep(from: 108.0f, to: 124.0f, weight: along);
        _walker.Lead(
            ledVelocity: ahead.Normalized() * TourSpeed,
            view: Mathf.Atan2(y: -view.X, x: -view.Z) + Mathf.DegToRad(deg: glance));

        switch (_tourStep)
        {
            case 0 when _tourTime > 3.0f:
                ChangeTo(look: _evening, cause: "Tour: WorldEnvironment.TransitionTo(), 5 seconds");
                _tourStep = 1;
                break;
            case 1 when _tourTime > 12.0f:
                Choose(index: 1);
                ChangeTo(look: _stormNight, cause: "Tour: WorldEnvironment.TransitionTo(), 10 seconds");
                _tourStep = 2;
                break;
            case 2 when _tourTime > 23.0f:
                Choose(index: 2); // The forest does the rest, when the walker comes in.
                _tourStep = 3;
                break;
            case 3 when _look == _foggyForest && !_isChanging:
                Choose(index: 0); // For the way out.
                _tourStep = 4;
                break;
        }
        if (along > TourLength)
        {
            GD.Print(what: string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Tour ended after {_tourTime:F1} s"));
            EndTour();
        }
    }

    private void EndTour()
    {
        _isTouring = false;
        _idle = 0.0f;
        _walker.Lead(ledVelocity: Vector3.Zero, view: 0.0f);
        _hud.ShowTour(isOn: false);
    }

    private static string GetTitle(Environment look) => look.GetMeta(name: "title").AsString();

    /// <summary>What this script moves along: the metadata of a look, see the Inspector of the four files.</summary>
    private readonly record struct Companions(
        Vector2 SunDegrees, Color SunColor, float SunEnergy, float MoonEnergy, float Lamps, float Rain, float Wind)
    {
        public static Companions Of(Environment look) => new(
            SunDegrees: look.GetMeta(name: "sun_degrees").AsVector2(),
            SunColor: look.GetMeta(name: "sun_color").AsColor(),
            SunEnergy: look.GetMeta(name: "sun_energy").AsSingle(),
            MoonEnergy: look.GetMeta(name: "moon_energy").AsSingle(),
            Lamps: look.GetMeta(name: "lamps").AsSingle(),
            Rain: look.GetMeta(name: "rain").AsSingle(),
            Wind: look.GetMeta(name: "wind").AsSingle());

        public static Companions Mix(Companions from, Companions to, float weight) => new(
            SunDegrees: from.SunDegrees.Lerp(to: to.SunDegrees, weight: weight),
            SunColor: from.SunColor.Lerp(to: to.SunColor, weight: weight),
            SunEnergy: Mathf.Lerp(from: from.SunEnergy, to: to.SunEnergy, weight: weight),
            MoonEnergy: Mathf.Lerp(from: from.MoonEnergy, to: to.MoonEnergy, weight: weight),
            Lamps: Mathf.Lerp(from: from.Lamps, to: to.Lamps, weight: weight),
            Rain: Mathf.Lerp(from: from.Rain, to: to.Rain, weight: weight),
            Wind: Mathf.Lerp(from: from.Wind, to: to.Wind, weight: weight));
    }
}
