using System;
using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.Charts;

/// <summary>
/// Minimal example of Charts: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// A menu opens three scenes as %Page. Each step of the guide is a method and a button, except those of the scripts in the scenes.
/// </summary>
public partial class Example : Control
{
    private static readonly string[] Items = { "Iron", "Wood", "Wheat", "Fish", "Cloth" };

    private readonly ChartSeries _damage = new();
    private double _damageThisSecond;

    public override async void _Ready()
    {
        _damage.MaxPointCount = 60;
        AddGamepadButton(action: "ui_accept", index: JoyButton.A);
        AddGamepadButton(action: "ui_cancel", index: JoyButton.B);
        if (DisplayServer.GetName() != "headless")
            return;
        // Without a window: open every scene, press every button, quit.
        foreach (Action menu in new Action[] { OpenMatchOver, OpenHeroes, OpenWaveEditor })
        {
            menu();
            foreach (Node button in GetNode(path: "%Steps").GetChildren())
            {
                GD.Print(((Button)button).Text);
                button.EmitSignal(signal: BaseButton.SignalName.Pressed);
                await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
            }
        }
        GetTree().Quit();
    }

    // Step 21: the guide adds both buttons in the Input Map. Here a script does it, so the other examples keep their input map.
    private static void AddGamepadButton(StringName action, JoyButton index)
    {
        var button = new InputEventJoypadButton();
        button.ButtonIndex = index;
        button.Device = -1;  // every gamepad
        InputMap.ActionAddEvent(action: action, @event: button);
    }

    // The fight of step 14: a little damage in every frame.
    public override void _Process(double delta)
    {
        _damageThisSecond += GD.RandRange(from: 0.0, to: 5.0);
    }

    private void OpenMatchOver()
    {
        Open(scene: "res://charts/scenes/match_over_cs.tscn", steps: new Action[]
        {
            Step01ShowOneLine,
            Step02ComparePlayers,
            Step03ShowBars,
            Step04StackBars,
            Step05FillTheArea,
            Step07ShowAPie,
            Step08MakeARing,
            Step10SetRangeAndTitles,
            Step12StepsAndGaps,
            Step13SayWherePointsAre,
            Step15WriteDates,
            Step16ShowACurve,
            Step17WriteNumbersOnBars,
            Step18ShowASmallChart,
        });
        // A scene cannot save a function.
        GetNode<BarChart>(path: "%Page/%TradeChart").XAxis.LabelCallback = Callable.From<double, string>((x) => Items[(int)x]);
        GetNode<PieChart>(path: "%Page/%IncomeChart").GuiInput += OnIncomeChartGuiInput;
        GetNode<Button>(path: "%Page/%Close").Pressed += Close;
    }

    private void OpenHeroes()
    {
        Open(scene: "res://charts/scenes/heroes_cs.tscn", steps: new Action[]
        {
            Step06ShowSinglePoints,
            Step09CompareHeroes,
            Step11StartInAnotherCorner,
            Step15WriteTimes,
            Step17MarkTheBoss,
            Step14ShowLiveData,
        });
        GetNode<LineChart>(path: "%Page/%DamageChart").XAxis.LabelCallback = Callable.From<double, string>((seconds) =>
            Godot.TimeSpan.FromSeconds(seconds: seconds).ToString(format: "mm:ss"));
    }

    private void OpenWaveEditor()
    {
        Open(scene: "res://charts/scenes/wave_editor_cs.tscn", steps: new Action[]
        {
            Step19CountEnemies,
            Step20Undo,
            Step20Redo,
            Step22Save,
            Step22Load,
        });
    }

    private void Open(string scene, Action[] steps)
    {
        Close();
        var page = GD.Load<PackedScene>(path: scene).Instantiate();
        page.Name = "Page";
        GetNode(path: "%Center").AddChild(node: page);
        page.Owner = this;
        page.UniqueNameInOwner = true;
        foreach (Action step in steps)
        {
            var button = new Button();
            button.Text = step.Method.Name.Capitalize();
            button.Pressed += step;
            GetNode(path: "%Steps").AddChild(node: button);
        }
    }

    private void Close()
    {
        GetNode<Timer>(path: "%SecondTimer").Stop();
        foreach (Node button in GetNode(path: "%Steps").GetChildren())
            button.Free();
        foreach (Node page in GetNode(path: "%Center").GetChildren())
        {
            GetNode(path: "%Center").RemoveChild(node: page);
            page.QueueFree();
        }
    }

    // The steps begin with an empty chart, as in the guide.
    private static void Empty(AxisChart chart)
    {
        chart.Series = new Godot.Collections.Array<ChartSeries>();
        chart.XAxis = new ChartAxis();
        chart.YAxis = new ChartAxis();
        if (chart is LineChart line)
            line.Filled = false;
    }

    private void Step01ShowOneLine()
    {
        Empty(chart: GetNode<LineChart>(path: "%Page/%MoneyChart"));
        GetNode<MatchOver>(path: "%Page").ShowMoney(title: "Anna", money: new double[] { 100, 120, 90, 160 });
    }

    private void Step02ComparePlayers()
    {
        var chart = GetNode<LineChart>(path: "%Page/%MoneyChart");
        var matchOver = GetNode<MatchOver>(path: "%Page");
        Empty(chart: chart);
        matchOver.ShowMoney(title: "Anna", money: new double[] { 100, 120, 90, 160 });
        matchOver.ShowMoney(title: "Ben", money: new double[] { 100, 90, 130, 140 });
        GetNode<ChartLegend>(path: "%Page/%Legend").Chart = chart;
        chart.Series[0].Color = Colors.Gold;
    }

    private void ShowTrade(string title, double[] earned)
    {
        var bars = new ChartSeries();
        bars.Title = title;
        bars.Values = earned;
        var chart = GetNode<BarChart>(path: "%Page/%TradeChart");
        chart.AddSeries(series: bars);
        chart.XAxis.LabelCallback = Callable.From<double, string>((x) => Items[(int)x]);
    }

    private void Step03ShowBars()
    {
        Empty(chart: GetNode<BarChart>(path: "%Page/%TradeChart"));
        ShowTrade(title: "Anna", earned: new double[] { 120, -40, 65 });
        GetNode<Control>(path: "%Page/%BarNumbers").QueueRedraw();
    }

    private void Step04StackBars()
    {
        Empty(chart: GetNode<BarChart>(path: "%Page/%TradeChart"));
        ShowTrade(title: "Anna", earned: new double[] { 120, -40, 65 });
        ShowTrade(title: "Ben", earned: new double[] { 80, 30, 95 });
        GetNode<BarChart>(path: "%Page/%TradeChart").Stacked = true;
        GetNode<Control>(path: "%Page/%BarNumbers").QueueRedraw();
    }

    private void Step05FillTheArea()
    {
        var chart = GetNode<LineChart>(path: "%Page/%MoneyChart");
        chart.Filled = true;
    }

    private void ShowWeapons(string title, Vector2I[] weapons)
    {
        var points = new ChartSeries();
        points.Title = title;
        foreach (Vector2I weapon in weapons)
            points.AddPoint(x: weapon.X, value: weapon.Y);
        GetNode<ScatterChart>(path: "%Page/%WeaponChart").AddSeries(series: points);
    }

    private void Step06ShowSinglePoints()
    {
        Empty(chart: GetNode<ScatterChart>(path: "%Page/%WeaponChart"));
        ShowWeapons(title: "Swords", weapons: new Vector2I[] { new(x: 120, y: 14), new(x: 300, y: 22), new(x: 310, y: 35) });
        ShowWeapons(title: "Bows", weapons: new Vector2I[] { new(x: 150, y: 24), new(x: 420, y: 31) });
    }

    private void ShowIncome(Dictionary<string, double> income)
    {
        var chart = GetNode<PieChart>(path: "%Page/%IncomeChart");
        foreach ((string item, double gold) in income)
        {
            var slice = new ChartSeries();
            slice.Title = item;
            slice.Values = new double[] { gold };
            chart.AddSeries(series: slice);
        }
        chart.Suffix = " G";
    }

    private void Step07ShowAPie()
    {
        var chart = GetNode<PieChart>(path: "%Page/%IncomeChart");
        chart.Series = new Godot.Collections.Array<ChartSeries>();
        chart.InnerRadiusRatio = 0;
        GetNode<Label>(path: "%Page/%Sum").Visible = false;
        ShowIncome(income: new() { ["Iron"] = 320, ["Wood"] = 180, ["Wheat"] = 240, ["Fish"] = 90 });
    }

    private void OnIncomeChartGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } button)
        {
            ChartSeries slice = GetNode<PieChart>(path: "%Page/%IncomeChart").GetSeriesAtPosition(position: button.Position);
            if (slice != null)
                GD.Print(slice.Title);
        }
    }

    private void Step08MakeARing()
    {
        var chart = GetNode<PieChart>(path: "%Page/%IncomeChart");
        double sum = 0;
        foreach (ChartSeries slice in chart.Series)
            sum += slice.Values[0];
        chart.InnerRadiusRatio = 0.6;
        GetNode<Label>(path: "%Page/%Sum").Text = $"{sum} G";
        GetNode<Label>(path: "%Page/%Sum").Visible = true;
    }

    private void Step09CompareHeroes()
    {
        var heroes = GetNode<RadarChart>(path: "%Page/%HeroChart");
        heroes.Series = new Godot.Collections.Array<ChartSeries>();
        heroes.AxisTitles = new[] { "Strength", "Speed", "Armor", "Magic", "Luck", "Health" };
        heroes.ValueAxis.AutoMax = false;
        heroes.ValueAxis.MaxValue = 100;
        ShowHero(title: "Mage", abilities: new double[] { 20, 55, 30, 95, 60, 45 });
        ShowHero(title: "Knight", abilities: new double[] { 90, 40, 85, 10, 50, 80 });
    }

    private void ShowHero(string title, double[] abilities)
    {
        var hero = new ChartSeries();
        hero.Title = title;
        hero.Values = abilities;
        GetNode<RadarChart>(path: "%Page/%HeroChart").AddSeries(series: hero);
    }

    private void Step10SetRangeAndTitles()
    {
        var chart = GetNode<LineChart>(path: "%Page/%MoneyChart");
        chart.XAxis.Title = "Day";
        chart.YAxis.Title = "Money";
        chart.YAxis.Suffix = " G";
        chart.YAxis.AutoMin = false;  // starts at MinValue, which is 0
    }

    private void Step11StartInAnotherCorner()
    {
        // The screen shows the four charts of the MOCKUP. The dive takes the place of the ring.
        GetNode<Control>(path: "%Page/Income").Visible = false;
        GetNode<Control>(path: "%Page/Dive").Visible = true;
        GetNode<LineChart>(path: "%Page/%DepthChart").CoordinateAnchor = Corner.TopLeft;
    }

    // An empty chart with one line, for the steps that change a line.
    private ChartSeries NewLine()
    {
        var chart = GetNode<LineChart>(path: "%Page/%MoneyChart");
        Empty(chart: chart);
        GetNode<MatchOver>(path: "%Page").ShowMoney(title: "Price", money: new double[] { 100, 120, 90, 160 });
        return chart.Series[0];
    }

    private void Step12StepsAndGaps()
    {
        ChartSeries line = NewLine();
        line.LineShape = ChartSeries.LineShapeEnum.Steps;
        line.Values = new double[] { 20, 24, 22, double.NaN, double.NaN, 30 };  // shop closed on two days
    }

    private void Step13SayWherePointsAre()
    {
        ChartSeries line = NewLine();
        line.XValues = new double[] { 1 };  // 1, 2, 3, 4
        line.AddPoint(x: 7, value: 210);
    }

    // The scene connects the timer. The limit of 60 points is set in _Ready().
    private void Step14ShowLiveData()
    {
        var chart = GetNode<LineChart>(path: "%Page/%DamageChart");
        GetNode<Control>(path: "%Page/%BossMark").Visible = false;
        Empty(chart: chart);
        _damage.ClearPoints();
        chart.AddSeries(series: _damage);
        OnSecondTimerTimeout();
        GetNode<Timer>(path: "%SecondTimer").Start();
    }

    private void OnSecondTimerTimeout()
    {
        _damage.AddValue(value: _damageThisSecond);
        _damageThisSecond = 0;
    }

    private void Step15WriteTimes()
    {
        var chart = GetNode<LineChart>(path: "%Page/%DamageChart");
        chart.XAxis.TickStep = 30;
        chart.XAxis.LabelCallback = Callable.From<double, string>((seconds) =>
            Godot.TimeSpan.FromSeconds(seconds: seconds).ToString(format: "mm:ss"));
    }

    private void Step15WriteDates()
    {
        ChartSeries line = NewLine();
        var chart = GetNode<LineChart>(path: "%Page/%MoneyChart");
        line.ClearPoints();
        line.AddPoint(x: Time.GetUnixTimeFromSystem() - 3 * 86400, value: 100);
        line.AddPoint(x: Time.GetUnixTimeFromSystem(), value: 120);
        chart.XAxis.TickStep = 86400;
        chart.XAxis.LabelCallback = Callable.From<double, string>((time) =>
            Godot.DateTime.FromUnixTime(unixTime: time).ToString(format: "dd.MM."));
    }

    private void Step16ShowACurve()
    {
        ChartSeries line = NewLine();
        line.Curve = GD.Load<Curve>(path: "res://charts/resources/volume_curve.tres");
    }

    private void Step17MarkTheBoss()
    {
        GetNode<Control>(path: "%Page/%BossMark").Visible = true;
    }

    private void Step17WriteNumbersOnBars()
    {
        GetNode<Control>(path: "%Page/%BarNumbers").Visible = true;
        GetNode<Control>(path: "%Page/%BarNumbers").QueueRedraw();
    }

    private void Step18ShowASmallChart()
    {
        var chart = GetNode<LineChart>(path: "%Page/%MoneyChart");
        foreach (ChartAxis axis in new[] { chart.XAxis, chart.YAxis })
        {
            axis.GridVisible = false;
            axis.LabelsVisible = false;
        }
    }

    private void Step19CountEnemies()
    {
        GD.Print("Enemies in wave 5: ", GetNode<WaveEditor>(path: "%Page").GetEnemyCount(wave: 5));
    }

    private void Step20Undo()
    {
        GetNode<WaveEditor>(path: "%Page").Undo();
    }

    private void Step20Redo()
    {
        GetNode<WaveEditor>(path: "%Page").Redo();
    }

    private void Step22Save()
    {
        GetNode<WaveEditor>(path: "%Page").SaveWaves();
    }

    private void Step22Load()
    {
        if (ResourceLoader.Exists(path: "user://charts_waves.tres"))
            GetNode<WaveEditor>(path: "%Page").LoadWaves();
    }
}
