using Godot;

namespace TruelyInteractive.EnvironmentTransitionAreas;

/// <summary>The traveller, seen from behind. The keys lead him, or the tour does with Lead().</summary>
public partial class Walker : CharacterBody3D
{
    private const float WalkSpeed = 3.4f;
    private const float RunSpeed = 7.0f;

    private bool _isLed;
    private Vector3 _ledVelocity;
    private float _ledView;
    private float _yaw;
    private float _pitch = -0.13f;
    private float _step;

    private Node3D _body;
    private Node3D _rig;
    private SpringArm3D _arm;
    private Node3D _legLeft;
    private Node3D _legRight;
    private Node3D _armLeft;
    private OmniLight3D _lantern;
    private GpuParticles3D _rain;

    public override void _Ready()
    {
        _body = GetNode<Node3D>(path: "Body");
        _rig = GetNode<Node3D>(path: "Rig");
        _arm = GetNode<SpringArm3D>(path: "Rig/Arm");
        _legLeft = GetNode<Node3D>(path: "Body/LegLeft");
        _legRight = GetNode<Node3D>(path: "Body/LegRight");
        _armLeft = GetNode<Node3D>(path: "Body/ArmLeft");
        _lantern = GetNode<OmniLight3D>(path: "Body/Lantern/Light");
        _rain = GetNode<GpuParticles3D>(path: "Rain");
        _arm.AddExcludedObject(rID: GetRid());
        PutAt(place: GlobalPosition);
    }

    /// <summary>Walks with this velocity and looks there, in radians. Zero gives him back to the keys.</summary>
    public void Lead(Vector3 ledVelocity, float view)
    {
        _isLed = ledVelocity != Vector3.Zero;
        _ledVelocity = ledVelocity;
        _ledView = view;
    }

    public void PutAt(Vector3 place)
    {
        GlobalPosition = place;
        Velocity = Vector3.Zero;
        _yaw = 0.0f;
        _pitch = -0.13f;
        _body.Rotation = Vector3.Zero;
        _rig.GlobalPosition = place + Vector3.Up * 1.9f;
        _rig.Rotation = Vector3.Zero;
    }

    public void SetWeather(float lamps, float rain)
    {
        _lantern.LightEnergy = lamps * 1.5f;
        _rain.Emitting = rain > 0.05f;
        _rain.AmountRatio = Mathf.Max(a: rain, b: 0.05f);
    }

    public override void _PhysicsProcess(double delta)
    {
        float seconds = (float)delta;
        Vector3 wish = _isLed ? _ledVelocity : GetWishOfKeys();
        if (_isLed)
        {
            _yaw = Mathf.LerpAngle(from: _yaw, to: _ledView, weight: 1.0f - Mathf.Exp(s: -1.6f * seconds));
            _pitch = Mathf.Lerp(from: _pitch, to: -0.13f, weight: 1.0f - Mathf.Exp(s: -2.0f * seconds));
        }
        Velocity = new Vector3(
            x: Mathf.MoveToward(from: Velocity.X, to: wish.X, delta: 18.0f * seconds),
            y: IsOnFloor() ? -1.0f : Velocity.Y - 9.8f * seconds,
            z: Mathf.MoveToward(from: Velocity.Z, to: wish.Z, delta: 18.0f * seconds));
        MoveAndSlide();

        float speed = new Vector2(x: Velocity.X, y: Velocity.Z).Length();
        if (speed > 0.3f)
        {
            float turn = Mathf.LerpAngle(
                from: _body.Rotation.Y,
                to: Mathf.Atan2(y: -Velocity.X, x: -Velocity.Z),
                weight: 1.0f - Mathf.Exp(s: -7.0f * seconds));
            _body.Rotation = Vector3.Up * turn;
        }
        SwingLegs(speed: speed, seconds: seconds);
        _rig.GlobalPosition = _rig.GlobalPosition.Lerp(
            to: GlobalPosition + Vector3.Up * 1.9f,
            weight: 1.0f - Mathf.Exp(s: -10.0f * seconds));
        _rig.Rotation = Vector3.Up * _yaw;
        _arm.Rotation = Vector3.Right * _pitch;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton && @event.IsPressed())
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
        else if (@event.IsActionPressed(action: "ui_cancel"))
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured && !_isLed)
        {
            _yaw -= motion.Relative.X * 0.003f;
            _pitch = Mathf.Clamp(value: _pitch - motion.Relative.Y * 0.003f, min: -1.0f, max: 0.35f);
        }
    }

    private Vector3 GetWishOfKeys()
    {
        float side = (Input.IsPhysicalKeyPressed(keycode: Key.D) ? 1.0f : 0.0f) - (Input.IsPhysicalKeyPressed(keycode: Key.A) ? 1.0f : 0.0f);
        float back = (Input.IsPhysicalKeyPressed(keycode: Key.S) ? 1.0f : 0.0f) - (Input.IsPhysicalKeyPressed(keycode: Key.W) ? 1.0f : 0.0f);
        float speed = Input.IsPhysicalKeyPressed(keycode: Key.Shift) ? RunSpeed : WalkSpeed;
        return new Vector3(x: side, y: 0.0f, z: back).Normalized().Rotated(axis: Vector3.Up, angle: _yaw) * speed;
    }

    private void SwingLegs(float speed, float seconds)
    {
        _step += speed * seconds * 2.6f;
        float swing = Mathf.Sin(s: _step) * Mathf.Min(a: speed * 0.22f, b: 0.75f);
        _legLeft.Rotation = Vector3.Right * swing;
        _legRight.Rotation = Vector3.Left * swing;
        _armLeft.Rotation = Vector3.Left * swing * 0.8f;
        _body.Position = Vector3.Up * Mathf.Abs(s: Mathf.Cos(s: _step)) * Mathf.Min(a: speed * 0.012f, b: 0.05f);
    }
}
