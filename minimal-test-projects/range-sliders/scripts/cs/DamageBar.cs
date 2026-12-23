using Godot;

namespace TruelyInteractive.RangeSliders;

// 10. Build your own control. Without [GlobalClass] of the guide: this project has both languages, and DamageBar.gd owns the global name.
public partial class DamageBar : Interval
{
    public override void _Draw()
    {
        float start = (float)RatioFromValue(value: LowerValue) * Size.X;
        float end = (float)RatioFromValue(value: UpperValue) * Size.X;
        DrawRect(rect: new Rect2(position: Vector2.Zero, size: Size), color: Colors.DimGray);
        DrawRect(rect: new Rect2(x: start, y: 0, width: end - start, height: Size.Y), color: Colors.Orange);
    }
}
