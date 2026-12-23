using Godot;

namespace TruelyInteractive.TweenTransitions;

/// <summary>Walks with the arrow keys or the gamepad. The direction comes from input events only, so the transition
/// screen can lock it.</summary>
public partial class Player : CharacterBody2D
{
    private const float Speed = 260.0f;
    private const float UpstairsX = 1400.0f;

    private Vector2 _direction = Vector2.Zero;

    [Export] public Camera2D Camera { get; set; }
    [Export] public float Top { get; set; } = 230.0f;

    private float RoomLeft => Position.X > 1300.0f ? UpstairsX : 0.0f;

    public void Stop() => _direction = Vector2.Zero;

    public override void _Ready() => SetNotifyLocalTransform(enable: Camera != null);

    public override void _Notification(int what)
    {
        // The camera shows the room of the player. It moves at once, so ResetSmoothing() of the stairs counts.
        if (what == NotificationLocalTransformChanged)
        {
            Camera.Position = new Vector2(RoomLeft + 576.0f, Camera.Position.Y);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        foreach (string action in new[] { "ui_left", "ui_right", "ui_up", "ui_down" })
        {
            if (@event.IsAction(action: action))
            {
                _direction = Input.GetVector(negativeX: "ui_left", positiveX: "ui_right", negativeY: "ui_up", positiveY: "ui_down");
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        Velocity = _direction * Speed;
        MoveAndSlide();
        float left = RoomLeft;
        Position = Position.Clamp(min: new Vector2(left + 30, Top), max: new Vector2(left + 1122, 630));
    }
}
