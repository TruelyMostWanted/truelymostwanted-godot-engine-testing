// BossMark.cs
using Godot;

namespace TruelyInteractive.Charts;

public partial class BossMark : Control
{
    public override void _Draw()
    {
        var chart = GetParent<AxisChart>();
        Vector2 place = chart.ChartToLocal(x: 42, value: chart.Series[0].Sample(x: 42));
        DrawCircle(position: place, radius: 6, color: Colors.Red);  // the boss died after 42 seconds
    }
}
