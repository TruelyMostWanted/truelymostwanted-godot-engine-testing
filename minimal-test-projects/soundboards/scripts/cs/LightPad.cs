using Godot;

namespace TruelyInteractive.Soundboards;

// 9. Make your own pad. Without [GlobalClass] of the guide: this project has both languages, and LightPad.gd owns the global name.
public partial class LightPad : Pad
{
    [Export] public PointLight2D Light { get; set; }

    public override void _Pressed()
    {
        Light.Energy = GetPressVelocity();
    }
}
