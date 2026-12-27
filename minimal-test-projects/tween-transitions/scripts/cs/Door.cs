using Godot;

namespace TruelyInteractive.TweenTransitions;

public partial class Door : Area2D
{
    private readonly PackedScene _wipe = GD.Load<PackedScene>(path: "res://tween-transitions/ui/wipe.tscn");

    public TransitionScreenTweener LeaveHouse()
    {
        Tween tween = GetTree().CreateTween();
        tween.TweenProperty(@object: GetNode(path: "Wing"), property: "skew", finalVal: Mathf.DegToRad(152.0f), duration: 0.4);
        PackedScene screen = AccessibilitySettingsServer.IsReducingMotion() ? null : _wipe;
        TransitionScreenTweener step = tween.TweenTransitionScreen(path: "res://tween-transitions/scenes/garden_cs.tscn", transitionScene: screen);
        tween.TweenCallback(callback: Callable.From(action: () =>
            PlaceName.Instance.ShowName(place: step.GetError() == Error.Ok ? "Garden" : "The door is stuck.")));
        return step;
    }
}
