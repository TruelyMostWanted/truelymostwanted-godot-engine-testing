using Godot;

namespace TruelyInteractive.TweenTransitions;

public partial class Stairs : Area2D
{
    [Export] public Node2D Player { get; set; }
    [Export] public Marker2D Upstairs { get; set; }
    [Export] public Camera2D Camera { get; set; }

    public void Climb()
    {
        Tween tween = CreateTween();
        tween.TweenTransitionScreen().SetCoveredCallback(callback: Callable.From(action: MovePlayer));
    }

    private void MovePlayer()
    {
        Player.GlobalPosition = Upstairs.GlobalPosition;
        Player.ResetPhysicsInterpolation();
        Camera.ResetSmoothing();
    }
}
