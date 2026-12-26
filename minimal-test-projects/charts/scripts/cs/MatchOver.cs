// MatchOver.cs
using Godot;

namespace TruelyInteractive.Charts;

public partial class MatchOver : PanelContainer
{
    private LineChart _chart;

    public override void _Ready()
    {
        _chart = GetNode<LineChart>(path: "%MoneyChart");
    }

    public void ShowMoney(string title, double[] money)
    {
        var line = new ChartSeries();
        line.Title = title;
        line.Values = money;
        _chart.AddSeries(series: line);
    }
}
