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
                Rect2 bar = chart.GetBarRect(series: series, index: i);
                Font font = ThemeDB.FallbackFont;
                string text = series.Values[i].ToString();
                var place = new Vector2(x: bar.GetCenter().X - font.GetStringSize(text: text).X / 2, y: bar.Position.Y + font.GetAscent() + 3);
                if (chart.Series.Count > 1)
                    place.Y += 12;  // below the marker of the series
                DrawString(font: font, pos: place, text: text, modulate: chart.GetThemeColor(name: "marker_color"));
            }
        }
    }
}
