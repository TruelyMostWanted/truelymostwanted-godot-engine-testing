// BarNumbers.cs
using Godot;

namespace TruelyInteractive.Charts;

public partial class BarNumbers : Control
{
    public override void _Draw()
    {
        var chart = GetParent<BarChart>();
        foreach (ChartSeries series in chart.Series)
        {
            for (int i = 0; i < series.GetPointCount(); i++)
            {
                if (!double.IsFinite(d: series.Values[i]))
                    continue;  // a gap has no bar
                Vector2 place = chart.GetBarRect(series: series, index: i).GetCenter();
                DrawString(font: ThemeDB.FallbackFont, pos: place, text: series.Values[i].ToString());
            }
        }
    }
}
