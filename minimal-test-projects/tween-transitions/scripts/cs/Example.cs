using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.TweenTransitions;

/// <summary>Minimal example of Tween Transitions: the house of the wiki guide. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node2D
{
    private const string Title = "res://tween-transitions/scenes/example_cs.tscn";

    private bool _leaving;

    public override void _Ready()
    {
        if (!GetTree().Root.HasNode(path: "PlaceName"))
        {
            GetTree().Root.CallDeferred(method: Node.MethodName.AddChild, new PlaceName());
        }

        if (HasNode(path: "BackDoor"))
        {
            GetNode<Area2D>(path: "BackDoor").BodyEntered += OnBackDoorEntered;
        }

        if (!HasNode(path: "Door"))
        {
            return;
        }

        GetNode<Door>(path: "Door").BodyEntered += OnDoorEntered;
        Stairs up = GetNode<Stairs>(path: "Stairs");
        up.BodyEntered += _ => OnStairsEntered(up);
        Stairs down = GetNode<Stairs>(path: "StairsDown");
        down.BodyEntered += _ => OnStairsEntered(down);
        CheckButton reducedMotion = GetNode<CheckButton>(path: "Ui/Switch");
        reducedMotion.ButtonPressed = AccessibilitySettingsServer.IsReducingMotion();
        reducedMotion.Toggled += enabled => AccessibilitySettingsServer.SetReduceMotion(enabled: enabled);
        if (DisplayServer.GetName() == "headless")
        {
            _ = Play();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(action: "ui_cancel") && !_leaving)
        {
            _leaving = true;
            GetNode<Player>(path: "Player").Stop();
            GetTree().Paused = true;
            QuitToTitle();
        }
    }

    public void QuitToTitle()
    {
        Tween tween = GetTree().CreateTween();
        tween.SetPauseMode(mode: Tween.TweenPauseMode.Process);
        tween.TweenTransitionScreen(path: Title).SetCoveredCallback(callback: Callable.From(action: EndPause));
    }

    private void EndPause()
    {
        GetTree().Paused = false;
    }

    private void OnDoorEntered(Node2D body)
    {
        if (!_leaving)
        {
            _leaving = true;
            GetNode<Player>(path: "Player").Stop();
            GetNode<Door>(path: "Door").LeaveHouse();
        }
    }

    private void OnStairsEntered(Stairs stairs)
    {
        GetNode<Player>(path: "Player").Stop();
        stairs.Climb();
    }

    private void OnBackDoorEntered(Node2D body)
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        GetNode<Player>(path: "Player").Stop();
        Tween tween = GetTree().CreateTween();
        tween.TweenTransitionScreen(path: Title);
        tween.TweenCallback(callback: Callable.From(action: () => PlaceName.Instance.ShowName(place: "House")));
    }

    private async Task Play()
    {
        await ToSignal(source: GetTree().CreateTimer(timeSec: 0.2), signal: SceneTreeTimer.SignalName.Timeout);
        GetNode<Stairs>(path: "Stairs").Climb();
        await ToSignal(source: GetTree().CreateTimer(timeSec: 1.5), signal: SceneTreeTimer.SignalName.Timeout);
        GetNode<Door>(path: "Door").LeaveHouse();
    }
}
