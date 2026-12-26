using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.Charts;

/// <summary>Checks of the charts, one line per requirement of #1295 with the proof "project", then every public name.
/// Same tests as scripts/gd/Test.gd. Each "ERROR" in the console belongs to a line "expected error": the last check counts them.</summary>
public partial class Test : FeatureTest
{
    private readonly ErrorCounter _errors = new ErrorCounter();
    private int _expectedErrors;

    public partial class ErrorCounter : Logger
    {
        private int _count;

        public int Count => _count;

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            if (errorType != (int)ErrorType.Warning)
            {
                System.Threading.Interlocked.Increment(ref _count);
            }
        }
    }

    protected override async Task RunTests()
    {
        OS.AddLogger(_errors);
        TestEveryKind();
        await TestCurve();
        TestRange();
        await TestLabels();
        TestLive();
        TestExact();
        await TestGaps();
        TestPlaces();
        TestSample();
        await TestEdit();
        TestBars();
        TestSlices();
        TestRadarPlaces();
        TestScenes();
        TestSeries();
        TestChart();
        TestAxis();
        TestKindsApi();
        await TestLegend();
        TestPlatform();
        await NextFrame();
        ExpectEqual(_errors.Count, _expectedErrors, "no other error in the console");
        OS.RemoveLogger(_errors);
    }

    private async Task NextFrame()
    {
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
    }

    private void ExpectError(System.Action action, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _errors.Count;
        action();
        ExpectEqual(_errors.Count, before + 1, $"{message}: one error in the console");
        _expectedErrors++;
    }

    private bool ExpectList<T>(IEnumerable<T> actual, T[] expected, string message)
        => Expect(actual.SequenceEqual(expected), $"{message} (expected {string.Join(", ", expected)}, got {string.Join(", ", actual)})");

    private static bool Near(double actual, double expected, double tolerance = 0.01)
        => System.Math.Abs(actual - expected) <= tolerance;

    private static ChartSeries MakeSeries(string title, params double[] values)
    {
        var series = new ChartSeries();
        series.Title = title;
        series.Values = values;
        return series;
    }

    private void Add(Chart chart)
    {
        AddChild(node: chart);
        chart.Size = new Vector2(600, 300);
    }

    // Without grid and labels, the edges of the chart stay where they are for every range.
    private void AddPlain(AxisChart chart)
    {
        foreach (ChartAxis axis in new[] { chart.XAxis, chart.YAxis })
        {
            axis.GridVisible = false;
            axis.LabelsVisible = false;
        }
        Add(chart);
    }

    private static Chart[] Kinds()
        => new Chart[] { new LineChart(), new LineChartEdit(), new BarChart(), new ScatterChart(), new PieChart(), new RadarChart() };

    // Where the chart shows the last point, bar or slice of a series.
    private static Vector2 Place(Chart chart, ChartSeries series)
    {
        int last = series.Values.Length - 1;
        return chart switch
        {
            BarChart bars => bars.GetBarRect(series: series, index: last).GetCenter(),
            PieChart pie => pie.GetSliceCenter(series: series),
            RadarChart radar => radar.ChartToLocal(axis: last, value: series.Values[last]),
            _ => ((AxisChart)chart).ChartToLocal(x: last, value: series.Values[last]),
        };
    }

    private void TestEveryKind()
    {
        foreach (Chart chart in Kinds())
        {
            Add(chart);
            ChartSeries series = MakeSeries("Anna", 100, 120, 90, 160);
            chart.AddSeries(series: series);
            Expect(chart.GetSeriesAtPosition(position: Place(chart, series)) == series, $"REQ-1, REQ-42: {chart.GetClass()} shows points set in code at once");
            Expect(chart.GetSeriesAtPosition(position: new Vector2(-1000, -1000)) == null, $"REQ-42: no series beside {chart.GetClass()}");
            chart.Free();
        }
    }

    private async Task TestCurve()
    {
        var chart = new LineChart();
        AddPlain(chart);
        var curve = new Curve();
        curve.MaxDomain = 10;
        curve.MaxValue = 100;
        curve.AddPoint(new Vector2(0, 0), 0, 0, Curve.TangentMode.Linear, Curve.TangentMode.Linear);
        curve.AddPoint(new Vector2(10, 100), 0, 0, Curve.TangentMode.Linear, Curve.TangentMode.Linear);
        ChartSeries series = MakeSeries("Volume", 7, 7);
        series.Curve = curve;
        chart.AddSeries(series: series);
        Expect(Near(series.Sample(x: 5), 50), "REQ-2: the value comes from the curve");
        float edge = chart.ChartToLocal(x: 10, value: 0).X;
        int draws = 0;
        chart.Draw += () => draws++;
        await NextFrame();
        await NextFrame();
        int before = draws;
        curve.SetPointValue(1, 50);
        await NextFrame();
        await NextFrame();
        Expect(draws > before, "REQ-2: the chart draws again after the curve changed");
        Expect(Near(series.Sample(x: 5), 25), "REQ-2: it follows a changed point");
        curve.MaxDomain = 20;
        Expect(chart.ChartToLocal(x: 10, value: 0).X < edge - 100, "REQ-2: an automatic axis follows the domain of the curve");
        series.Curve = null;
        ExpectEqual(series.Sample(x: 0.5), 7.0, "REQ-2: without the curve, the points show again");
        chart.Free();
    }

    private void TestRange()
    {
        var chart = new LineChart();
        AddPlain(chart);
        chart.YAxis.AutoMin = false;
        chart.YAxis.AutoMax = false;
        chart.YAxis.MaxValue = 100;
        ChartSeries series = MakeSeries("Money", 20, 30, 40);
        chart.AddSeries(series: series);
        Vector2 bottom = chart.ChartToLocal(x: 0, value: 0);
        Vector2 top = chart.ChartToLocal(x: 0, value: 100);
        var right = new Vector2(chart.ChartToLocal(x: 2, value: 0).X, bottom.Y);
        chart.YAxis.AutoMin = true;
        chart.YAxis.AutoMax = true;
        double low = chart.LocalToValue(position: bottom);
        double high = chart.LocalToValue(position: top);
        Expect(low > 0 && low <= 20.01 && high >= 39.99 && high < 100, $"REQ-5: both ends follow the data ({low} to {high})");
        chart.YAxis.AutoMin = false;
        Expect(Near(chart.LocalToValue(position: bottom), 0), "REQ-5: a fixed lower end");
        high = chart.LocalToValue(position: top);
        Expect(high >= 39.99 && high < 100, "REQ-5: with an upper end that follows the data");
        chart.YAxis.AutoMin = true;
        chart.YAxis.AutoMax = false;
        chart.YAxis.MaxValue = 200;
        Expect(Near(chart.LocalToValue(position: top), 200), "REQ-5: a fixed upper end");
        Expect(chart.LocalToValue(position: bottom) <= 20.01, "REQ-5: with a lower end that follows the data");
        chart.YAxis.AutoMax = true;
        series.AddValue(value: 500);
        Expect(chart.LocalToValue(position: top) >= 499.99, "REQ-5: an automatic end grows with new data");
        chart.Filled = true;
        Expect(chart.LocalToValue(position: bottom) <= 0.01, "a filled area always has 0 in its range");
        series.Values = [20, 30, 40];
        series.XValues = [];
        chart.XAxis.AutoMin = false;
        chart.XAxis.AutoMax = false;
        chart.XAxis.MinValue = -5;
        chart.XAxis.MaxValue = 10;
        Expect(Near(chart.LocalToX(position: bottom), -5) && Near(chart.LocalToX(position: right), 10), "REQ-5: both ends of the x axis fixed");
        chart.Free();
    }

    private async Task TestLabels()
    {
        var chart = new LineChart();
        Add(chart);
        chart.AddSeries(series: MakeSeries("Anna", 100, 120, 90, 160));
        chart.YAxis.Suffix = " G";
        ExpectEqual(chart.GetTooltip(chart.ChartToLocal(x: 3, value: 160)), "Anna: 160 G (3)", "REQ-6: a unit after the value");
        chart.YAxis.Prefix = "$";
        ExpectEqual(chart.GetTooltip(chart.ChartToLocal(x: 3, value: 160)), "Anna: $160 G (3)", "REQ-6: a unit before the value");
        var days = new List<double>();
        chart.XAxis.TickStep = 1;
        chart.XAxis.LabelCallback = Callable.From<double, string>((day) =>
        {
            days.Add(day);
            return $"Day {day}";
        });
        chart.YAxis.LabelCallback = Callable.From<double, string>((money) => $"{money} gold");
        await NextFrame();
        await NextFrame();
        Expect(days.Contains(1) && days.Contains(2), "REQ-6: the script writes the labels");
        ExpectEqual(chart.GetTooltip(chart.ChartToLocal(x: 3, value: 160)), "Anna: 160 gold (Day 3)", "REQ-6: its text in the tooltip, without the unit");
        chart.TooltipText = "Money";
        ExpectEqual(chart.GetTooltip(chart.ChartToLocal(x: 3, value: 160)), "Money", "an own tooltip_text is shown instead");
        chart.Free();
    }

    private void TestLive()
    {
        var chart = new LineChart();
        AddPlain(chart);
        ChartSeries series = MakeSeries("Damage", 0, 1);
        chart.AddSeries(series: series);
        Vector2 left = chart.ChartToLocal(x: 0, value: 0);
        series.ClearPoints();
        series.MaxPointCount = 3;
        for (int i = 0; i < 5; i++)
        {
            series.AddValue(value: i + 1);
        }
        ExpectList(series.Values, new double[] { 3, 4, 5 }, "REQ-8: one value per call, the oldest leave");
        ExpectList(series.XValues, new double[] { 2, 3, 4 }, "REQ-8: the others keep their x");
        Expect(Near(chart.LocalToX(position: left), 2), "REQ-8: the chart moves on");
        series.AddPoint(x: 10, value: 9);
        ExpectList(series.XValues, new double[] { 3, 4, 10 }, "REQ-8: add_point keeps the limit too");
        series.Values = [1, 2, 3, 4, 5];
        ExpectEqual(series.GetPointCount(), 5, "a list set by the script is not cut");
        chart.Free();
    }

    private void TestExact()
    {
        double big = 9007199254740992.0; // 2^53
        double now = System.Math.Floor(Time.GetUnixTimeFromSystem());
        var series = new ChartSeries();
        series.AddPoint(x: now, value: big - 1);
        series.AddPoint(x: now + 60, value: big);
        ExpectList(series.XValues, new[] { now, now + 60 }, "REQ-9: a time of today goes in and comes out equal");
        ExpectList(series.Values, new[] { big - 1, big }, "REQ-9: 2^53 goes in and comes out equal");
        Expect(series.Sample(x: now) == big - 1 && series.Sample(x: now + 60) == big, "REQ-9: through sample()");
        var chart = new LineChart();
        chart.YAxis.AutoMin = false;
        chart.YAxis.AutoMax = false;
        chart.YAxis.MaxValue = big;
        Add(chart);
        chart.AddSeries(series: series);
        Vector2 first = chart.ChartToLocal(x: now, value: 0);
        Vector2 last = chart.ChartToLocal(x: now + 60, value: 0);
        Expect(Near(chart.LocalToX(position: first), now) && Near(chart.LocalToX(position: last), now + 60), "REQ-9: through local_to_x()");
        Expect(Near(chart.LocalToX(position: (first + last) / 2), now + 30), "REQ-9: half a minute between them");
        chart.Free();
    }

    private async Task TestGaps()
    {
        ChartSeries series = MakeSeries("Sensor", 1, double.NaN, 3, double.PositiveInfinity, double.NegativeInfinity, 6);
        Expect(double.IsNaN(series.Sample(x: 1)) && double.IsNaN(series.Sample(x: 0.5)) && double.IsNaN(series.Sample(x: 3.5)), "REQ-10: NAN and INF are gaps");
        ExpectEqual((series.Sample(x: 0), series.Sample(x: 2), series.Sample(x: 5)), (1.0, 3.0, 6.0), "REQ-10: the points around them stay");
        Chart[] charts = Kinds();
        int draws = 0;
        foreach (Chart chart in charts)
        {
            chart.Draw += () => draws++;
            Add(chart);
            chart.AddSeries(series: series);
        }
        await NextFrame();
        await NextFrame();
        Expect(draws >= charts.Length, "REQ-10: every kind draws with gaps");
        ExpectEqual(_errors.Count, _expectedErrors, "REQ-10: a gap is no error");
        foreach (Chart chart in charts)
        {
            chart.Free();
        }
        var pie = new PieChart();
        Add(pie);
        ChartSeries iron = MakeSeries("Iron", 320, double.NaN);
        pie.AddSeries(series: iron);
        pie.AddSeries(series: MakeSeries("Wood", 180, double.PositiveInfinity));
        ExpectEqual(pie.GetTooltip(pie.GetSliceCenter(series: iron)), "Iron: 320 (64%)", "REQ-10: a gap does not count in a pie");
        pie.Free();
    }

    private void TestPlaces()
    {
        var chart = new LineChart();
        Add(chart);
        chart.AddSeries(series: MakeSeries("Anna", 100, 120, 90, 160));
        foreach (Corner corner in new[] { Corner.BottomLeft, Corner.BottomRight, Corner.TopLeft, Corner.TopRight })
        {
            chart.CoordinateAnchor = corner;
            Vector2 first = chart.ChartToLocal(x: 0, value: 100);
            Vector2 last = chart.ChartToLocal(x: 3, value: 160);
            bool fromLeft = corner == Corner.BottomLeft || corner == Corner.TopLeft;
            bool fromBottom = corner == Corner.BottomLeft || corner == Corner.BottomRight;
            Expect((last.X > first.X) == fromLeft && (last.Y < first.Y) == fromBottom, $"REQ-15: x and values run away from corner {corner}");
            Expect(Near(chart.LocalToX(position: last), 3) && Near(chart.LocalToValue(position: last), 160), $"REQ-15: from the place back to the value in corner {corner}");
        }
        var places = new List<Vector2>();
        var numbers = new List<double>();
        ExpectError(() => places.Add(chart.ChartToLocal(x: double.NaN, value: 1)), "chart_to_local with NAN");
        ExpectError(() => places.Add(chart.ChartToLocal(x: 1, value: double.PositiveInfinity)), "chart_to_local with INF");
        ExpectError(() => numbers.Add(chart.LocalToX(position: new Vector2(float.NaN, 0))), "local_to_x with NAN");
        ExpectError(() => numbers.Add(chart.LocalToValue(position: new Vector2(0, float.PositiveInfinity))), "local_to_value with INF");
        ExpectList(places, new[] { Vector2.Zero, Vector2.Zero }, "no place for wrong input");
        ExpectList(numbers, new double[] { 0, 0 }, "no value for wrong input");
        chart.Free();
    }

    private void TestSample()
    {
        ChartSeries series = MakeSeries("Anna", 100, 120, 90, 160);
        Expect(Near(series.Sample(x: 0.5), 110), "REQ-16: between two points");
        ExpectEqual((series.Sample(x: -5), series.Sample(x: 10)), (100.0, 160.0), "REQ-16: before the first and after the last point");
        series.AddValue(value: 150);
        series.AddPoint(x: 7, value: 210);
        Expect(Near(series.Sample(x: 5.5), 180), "REQ-16: between uneven points");
        series.LineShape = ChartSeries.LineShapeEnum.Steps;
        ExpectEqual((series.Sample(x: 0.9), series.Sample(x: 1)), (100.0, 120.0), "REQ-16: steps hold the value until the next point");
        series.LineShape = ChartSeries.LineShapeEnum.Curved;
        ExpectEqual((series.Sample(x: 0), series.Sample(x: 1)), (100.0, 120.0), "REQ-16: a curved line goes through its points");
        double between = series.Sample(x: 1.25);
        Expect(between >= 90 && between <= 120, "REQ-16: a curved line stays between its two points");
        Expect(double.IsNaN(series.Sample(x: double.NaN)) && double.IsNaN(new ChartSeries().Sample(x: 0)), "REQ-16: NAN without a place or without points");
    }

    private void SendButton(Vector2 position, bool pressed)
    {
        var input = new InputEventMouseButton();
        input.ButtonIndex = MouseButton.Left;
        input.Position = position;
        input.GlobalPosition = position;
        input.Pressed = pressed;
        GetViewport().PushInput(@event: input, inLocalCoords: true);
    }

    private void SendMotion(Vector2 position)
    {
        var input = new InputEventMouseMotion();
        input.ButtonMask = MouseButtonMask.Left;
        input.Position = position;
        input.GlobalPosition = position;
        GetViewport().PushInput(@event: input, inLocalCoords: true);
    }

    private void SendKey(Key key)
    {
        foreach (bool pressed in new[] { true, false })
        {
            var input = new InputEventKey();
            input.Keycode = key;
            input.Pressed = pressed;
            GetViewport().PushInput(@event: input, inLocalCoords: true);
        }
    }

    private async Task TestEdit()
    {
        var chart = new LineChartEdit();
        chart.YAxis.AutoMin = false;
        chart.YAxis.AutoMax = false;
        chart.YAxis.MaxValue = 20;
        chart.XSnap = 1;
        chart.ValueSnap = 1;
        Add(chart);
        var start = new double[] { 5, 8, 12, 9 };
        ChartSeries series = MakeSeries("Enemies", start);
        chart.AddSeries(series: series);
        await NextFrame();
        var heard = new List<string>();
        var selected = new List<long>();
        var oldValues = new List<double[]>();
        var oldX = new List<double[]>();
        chart.EditStarted += () =>
        {
            heard.Add("start");
            oldValues.Add(series.Values);
            oldX.Add(series.XValues);
        };
        chart.PointsEdited += () => heard.Add("edit");
        chart.EditEnded += (changed) => heard.Add(changed ? "end true" : "end false");
        chart.PointSelected += (index) => selected.Add(index);

        series.SetPoint(index: 0, x: 0, value: 6);
        series.AddPoint(x: 4, value: 7);
        series.RemovePoint(index: 4);
        series.Values = start;
        series.XValues = [];
        chart.SelectPoint(index: 1);
        ExpectEqual((long)chart.GetSelectedPoint(), 1L, "select_point");
        chart.SelectPoint(index: (int)LineChartEdit.NoPoint);
        await NextFrame();
        ExpectEqual((heard.Count, selected.Count), (0, 0), "REQ-21: a change by a script is silent");

        SendButton(chart.ChartToLocal(x: 1, value: 8), true);
        SendMotion(chart.ChartToLocal(x: 1, value: 11));
        SendMotion(chart.ChartToLocal(x: 1, value: 14));
        SendButton(chart.ChartToLocal(x: 1, value: 14), false);
        ExpectList(series.Values, new double[] { 5, 14, 12, 9 }, "REQ-21: the player moves a point");
        ExpectEqual((heard.Count(word => word == "start"), heard.Count(word => word == "end true")), (1, 1), "REQ-21: one start and one end");
        Expect(heard.Count >= 3 && heard[0] == "start" && heard[1] == "edit" && heard[^1] == "end true", "REQ-21: start, changes, end");
        Expect(oldValues.Count == 1 && oldValues[0].SequenceEqual(start), "REQ-21: at the start, the series has its old points");
        ExpectList(selected, new long[] { 1 }, "point_selected for the point of the player");

        var undo = new UndoRedo();
        undo.CreateAction(name: "Change waves");
        undo.AddDoProperty(@object: series, property: "values", value: series.Values);
        undo.AddDoProperty(@object: series, property: "x_values", value: series.XValues);
        undo.AddUndoProperty(@object: series, property: "values", value: oldValues[0]);
        undo.AddUndoProperty(@object: series, property: "x_values", value: oldX[0]);
        undo.CommitAction();
        heard.Clear();
        undo.Undo();
        ExpectList(series.Values, start, "REQ-19: the script takes the move back later");
        ExpectEqual(heard.Count, 0, "REQ-19, REQ-21: the undo is silent");
        undo.Free();

        chart.GrabFocus();
        SendButton(chart.ChartToLocal(x: 2, value: 12), true);
        SendMotion(chart.ChartToLocal(x: 2, value: 3));
        ExpectEqual(series.Sample(x: 2), 3.0, "REQ-19: the point moves");
        SendKey(Key.Escape);
        SendButton(chart.ChartToLocal(x: 2, value: 3), false);
        ExpectEqual(series.Sample(x: 2), 12.0, "REQ-19: Escape puts the point back before letting go");
        ExpectEqual((heard.Count(word => word == "start"), heard.Count(word => word == "end false")), (1, 1), "REQ-19, REQ-21: the end says that nothing changed");

        chart.XSnap = 0;
        chart.ValueSnap = 0;
        chart.SelectPoint(index: 1);
        heard.Clear();
        chart.AddPointAfterSelected();
        ExpectEqual((series.Sample(x: 1.5), series.GetPointCount(), (long)chart.GetSelectedPoint()), (10.0, 5, 2L), "add_point_after_selected adds halfway and selects");
        Expect(heard.Count > 0 && heard[0] == "start" && heard[^1] == "end true", "REQ-21: a button of the game counts as the player");
        heard.Clear();
        chart.RemoveSelectedPoint();
        Expect(series.GetPointCount() == 4 && chart.GetSelectedPoint() == LineChartEdit.NoPoint && selected[^1] == LineChartEdit.NoPoint, "remove_selected_point");
        Expect(heard.Count > 0 && heard[0] == "start" && heard[^1] == "end true", "REQ-21: and tells the game too");

        var locked = new Dictionary<string, bool> { ["editable"] = false, ["values_only"] = true };
        foreach ((string property, bool value) in locked)
        {
            chart.Set(property, value);
            chart.SelectPoint(index: 1);
            heard.Clear();
            chart.AddPointAfterSelected();
            chart.RemoveSelectedPoint();
            ExpectEqual((series.GetPointCount(), heard.Count), (4, 0), $"{property}: no adding and no deleting");
            chart.Set(property, !value);
        }
        chart.Editable = false;
        heard.Clear();
        SendButton(chart.ChartToLocal(x: 1, value: 8), true);
        SendMotion(chart.ChartToLocal(x: 1, value: 14));
        SendButton(chart.ChartToLocal(x: 1, value: 14), false);
        ExpectEqual((series.Sample(x: 1), heard.Count), (8.0, 0), "not editable: the player only looks");
        chart.Free();
    }

    private void TestBars()
    {
        var line = new LineChart();
        var bars = new BarChart();
        Add(line);
        Add(bars);
        ChartSeries anna = MakeSeries("Anna", 120, -40, 65);
        ChartSeries ben = MakeSeries("Ben", 80, 30, 95);
        line.AddSeries(series: anna);
        line.AddSeries(series: ben);
        bars.Series = line.Series;
        ExpectList(bars.Series, new[] { anna, ben }, "REQ-27: bars take the series of the line");
        ExpectList(anna.Values, new double[] { 120, -40, 65 }, "REQ-27: without changing the data");
        anna.SetPoint(index: 0, x: 0, value: 130);
        Expect(line.GetSeriesAtPosition(position: line.ChartToLocal(x: 0, value: 130)) == anna, "REQ-27: the line follows the data");

        Rect2 first = bars.GetBarRect(series: anna, index: 0);
        Rect2 second = bars.GetBarRect(series: ben, index: 0);
        Rect2 loss = bars.GetBarRect(series: anna, index: 1);
        float zero = bars.ChartToLocal(x: 0, value: 0).Y;
        Expect(Near(first.End.Y, zero, 1) && Near(first.Position.Y, bars.ChartToLocal(x: 0, value: 130).Y, 1), "REQ-32: a bar from 0 to its value");
        Expect(Near(loss.Position.Y, zero, 1) && Near(loss.End.Y, bars.ChartToLocal(x: 1, value: -40).Y, 1), "REQ-32: a bar below 0");
        Expect(first.Size.X > 0 && first.End.X <= second.Position.X + 0.5f, "REQ-32: two bars side by side, in the order of series");
        Expect(Near((first.Position.X + second.End.X) / 2, bars.ChartToLocal(x: 0, value: 0).X, 1), "REQ-32: around their x");
        Expect(bars.GetSeriesAtPosition(position: second.GetCenter()) == ben, "REQ-42: the bar under a place");

        bars.Stacked = true;
        first = bars.GetBarRect(series: anna, index: 0);
        second = bars.GetBarRect(series: ben, index: 0);
        Expect(Near(second.Position.X, first.Position.X, 1) && second.End.Y <= first.Position.Y + 0.5f, "REQ-32: stacked, the second bar on the first");
        Expect(Near(second.Position.Y, bars.ChartToLocal(x: 0, value: 210).Y, 3), "REQ-32: up to the sum");

        anna.Values = [130, double.NaN, 65];
        ExpectEqual(bars.GetBarRect(series: anna, index: 1), new Rect2(), "REQ-32: a gap has no bar");
        var rects = new List<Rect2>();
        ExpectError(() => rects.Add(bars.GetBarRect(series: null, index: 0)), "get_bar_rect without a series");
        ExpectError(() => rects.Add(bars.GetBarRect(series: new ChartSeries(), index: 0)), "get_bar_rect of a foreign series");
        ExpectError(() => rects.Add(bars.GetBarRect(series: anna, index: 3)), "get_bar_rect behind the last value");
        ExpectList(rects, new[] { new Rect2(), new Rect2(), new Rect2() }, "no bar for wrong input");
        line.Free();
        bars.Free();
    }

    private void TestSlices()
    {
        var chart = new PieChart();
        Add(chart);
        ChartSeries first = MakeSeries("First", 1);
        ChartSeries second = MakeSeries("Second", 1);
        ChartSeries empty = MakeSeries("Empty");
        chart.AddSeries(series: first);
        chart.AddSeries(series: second);
        chart.AddSeries(series: empty);
        Vector2 center = chart.Size / 2;
        Expect(chart.GetSliceCenter(series: first).X > center.X && chart.GetSliceCenter(series: second).X < center.X, "REQ-42: the middle of a slice, clockwise from the top");
        chart.Counterclockwise = true;
        Expect(chart.GetSliceCenter(series: first).X < center.X, "counterclockwise turns the order");
        chart.Counterclockwise = false;
        chart.StartAngleDegrees = 90;
        Expect(chart.GetSliceCenter(series: first).Y > center.Y && chart.GetSliceCenter(series: second).Y < center.Y, "start_angle_degrees turns the start");
        chart.InnerRadiusRatio = 0.6;
        Expect(chart.GetSeriesAtPosition(position: chart.GetSliceCenter(series: first)) == first, "REQ-42: the slice under a place in a ring");
        Expect(chart.GetSeriesAtPosition(position: center) == null, "REQ-42: none in the hole");
        Expect(chart.GetSliceCenter(series: empty).DistanceTo(center) < 0.5f, "a series without a slice gives the middle of the circle");
        var places = new List<Vector2>();
        ExpectError(() => places.Add(chart.GetSliceCenter(series: null)), "get_slice_center without a series");
        ExpectError(() => places.Add(chart.GetSliceCenter(series: new ChartSeries())), "get_slice_center of a foreign series");
        ExpectList(places, new[] { Vector2.Zero, Vector2.Zero }, "no slice for wrong input");
        chart.Free();
    }

    private void TestRadarPlaces()
    {
        var chart = new RadarChart();
        Add(chart);
        chart.AxisTitles = ["Strength", "Speed", "Armor", "Magic"];
        chart.ValueAxis.AutoMax = false;
        chart.ValueAxis.MaxValue = 100;
        chart.AddSeries(series: MakeSeries("Mage", 20, 55, 30, 95));
        Vector2 center = chart.ChartToLocal(axis: 0, value: 0);
        Vector2 up = chart.ChartToLocal(axis: 0, value: 100);
        Vector2 right = chart.ChartToLocal(axis: 1, value: 100);
        Vector2 down = chart.ChartToLocal(axis: 2, value: 100);
        Vector2 left = chart.ChartToLocal(axis: 3, value: 100);
        Expect(up.Y < center.Y && Near(up.X, center.X, 0.5), "REQ-42: the first axis of a radar chart points up");
        Expect(right.X > center.X && Near(right.Y, center.Y, 0.5), "REQ-42: the others follow clockwise");
        Expect(down.Y > center.Y && left.X < center.X, "REQ-42: down and left");
        Expect(chart.ChartToLocal(axis: 2, value: 0).DistanceTo(center) < 0.5f, "REQ-42: 0 is in the center of every axis");
        var places = new List<Vector2>();
        ExpectError(() => places.Add(chart.ChartToLocal(axis: 4, value: 1)), "an axis that does not exist");
        ExpectError(() => places.Add(chart.ChartToLocal(axis: -1, value: 1)), "an axis below 0");
        ExpectError(() => places.Add(chart.ChartToLocal(axis: 0, value: double.NaN)), "a radar value NAN");
        ExpectList(places, new[] { Vector2.Zero, Vector2.Zero, Vector2.Zero }, "no place for wrong input");
        chart.Free();
    }

    private void TestScenes()
    {
        var radar = GD.Load<PackedScene>(path: "res://scenes/radar.tscn").Instantiate<RadarChart>();
        AddChild(node: radar);
        ExpectList(radar.AxisTitles, new[] { "Strength", "Speed", "Armor", "Magic" }, "REQ-40: the names of the axes typed in the inspector");
        ExpectEqual(radar.Series.Count, 2, "REQ-1: the series of the scene");
        ExpectEqual(radar.GetTooltip(radar.ChartToLocal(axis: 3, value: 95)), "Mage: 95 (Magic)", "REQ-40: the chart names the axis");
        radar.Free();
        var menu = GD.Load<PackedScene>(path: "res://scenes/pie.tscn").Instantiate<Node>();
        AddChild(node: menu);
        var pie = menu.GetNode<PieChart>(path: "Income");
        ExpectList(pie.Series.Select(slice => slice.Title), new[] { "Iron", "Wood", "Wheat", "Fish" }, "REQ-40: the names of the slices typed in the inspector");
        ExpectEqual(pie.GetTooltip(pie.GetSliceCenter(series: pie.Series[0])), "Iron: 320 G (39%)", "REQ-1: the pie of the scene");
        ExpectEqual((pie.InnerRadiusRatio, pie.SliceLabel), (0.6, PieChart.SliceLabelEnum.Title), "REQ-1: its settings");
        Expect(menu.GetNode<ChartLegend>(path: "Legend").Chart == pie, "the legend has the chart of the inspector");
        menu.Free();
    }

    private void TestSeries()
    {
        var series = new ChartSeries();
        Expect(series.Title == "" && series.Values.Length == 0 && series.XValues.Length == 0 && series.Curve == null, "a new series is empty");
        ExpectEqual((series.AutomaticColor, series.Color, series.LineShape, series.Marker, series.MaxPointCount), (true, new Color(1, 1, 1, 1), ChartSeries.LineShapeEnum.Linear, ChartSeries.MarkerEnum.Automatic, 0), "its look from the start");
        ExpectList(new[] { ChartSeries.LineShapeEnum.Linear, ChartSeries.LineShapeEnum.Curved, ChartSeries.LineShapeEnum.Steps, ChartSeries.LineShapeEnum.Max }.Select(shape => (int)shape), new[] { 0, 1, 2, 3 }, "enum LineShape");
        ExpectList(new[] { ChartSeries.MarkerEnum.Automatic, ChartSeries.MarkerEnum.None, ChartSeries.MarkerEnum.Circle, ChartSeries.MarkerEnum.Square, ChartSeries.MarkerEnum.Triangle, ChartSeries.MarkerEnum.Diamond, ChartSeries.MarkerEnum.Max }.Select(marker => (int)marker), new[] { 0, 1, 2, 3, 4, 5, 6 }, "enum Marker");
        series.Color = Colors.Gold;
        ExpectEqual((series.AutomaticColor, series.Color), (false, Colors.Gold), "an own color turns automatic_color off");
        series.AutomaticColor = true;
        ExpectEqual(series.Color, new Color(1, 1, 1, 1), "automatic_color makes the color white again");
        series.Marker = ChartSeries.MarkerEnum.Square;
        series.Title = "Anna";
        series.AddPoint(x: 2, value: 30);
        series.AddPoint(x: 0, value: 10);
        series.AddPoint(x: 1, value: 20);
        ExpectList(series.XValues, new double[] { 0, 1, 2 }, "add_point sorts by x");
        ExpectList(series.Values, new double[] { 10, 20, 30 }, "add_point keeps each value at its x");
        series.SetPoint(index: 0, x: 5, value: 50);
        ExpectList(series.XValues, new double[] { 5, 1, 2 }, "set_point changes a place of the list");
        ExpectList(series.Values, new double[] { 50, 20, 30 }, "set_point changes the value there");
        series.RemovePoint(index: 0);
        ExpectList(series.XValues, new double[] { 1, 2 }, "remove_point keeps the other x");
        ExpectList(series.Values, new double[] { 20, 30 }, "remove_point keeps the other values");
        ExpectError(() => series.AddPoint(x: double.NaN, value: 1), "add_point with NAN as x");
        ExpectError(() => series.SetPoint(index: 9, x: 1, value: 1), "set_point behind the last point");
        ExpectError(() => series.SetPoint(index: 0, x: double.PositiveInfinity, value: 1), "set_point with INF as x");
        ExpectError(() => series.RemovePoint(index: 9), "remove_point behind the last point");
        ExpectError(() => series.MaxPointCount = -1, "a negative max_point_count");
        ExpectError(() => series.Set("line_shape", 9), "a line shape that does not exist");
        ExpectError(() => series.Set("marker", 9), "a marker that does not exist");
        ExpectEqual((series.GetPointCount(), series.MaxPointCount, series.LineShape, series.Marker), (2, 0, ChartSeries.LineShapeEnum.Linear, ChartSeries.MarkerEnum.Square), "wrong input changes nothing");
        series.ClearPoints();
        ExpectEqual((series.GetPointCount(), series.Title, series.Marker), (0, "Anna", ChartSeries.MarkerEnum.Square), "clear_points keeps the title and the look");
    }

    private void TestChart()
    {
        var chart = new LineChart();
        Add(chart);
        var all = new ChartSeries[9];
        for (int i = 0; i < 9; i++)
        {
            all[i] = MakeSeries(i.ToString(), i);
            chart.AddSeries(series: all[i]);
        }
        var colors = new Color[9];
        var themeColors = new Color[9];
        for (int i = 0; i < 9; i++)
        {
            colors[i] = chart.GetSeriesColor(series: all[i]);
            themeColors[i] = chart.GetThemeColor(name: $"series_{i % 8 + 1}_color");
        }
        ExpectList(colors, themeColors, "eight theme colors, the ninth series starts again");
        chart.Series.Add(new ChartSeries());
        ExpectEqual(chart.Series.Count, 9, "series gives a copy");
        chart.RemoveSeries(series: all[0]);
        ExpectEqual((chart.Series.Count, chart.GetSeriesColor(series: all[1])), (8, themeColors[0]), "remove_series: the colors move up");
        ExpectEqual(all[0].GetPointCount(), 1, "the removed series keeps its data");
        chart.AddThemeColorOverride(name: "series_1_color", color: Colors.Gold);
        ExpectEqual(chart.GetSeriesColor(series: all[1]), Colors.Gold, "the theme gives the color");
        all[1].Color = Colors.Red;
        ExpectEqual(chart.GetSeriesColor(series: all[1]), Colors.Red, "an own color wins");
        var shown = new List<Color>();
        var found = new List<ChartSeries>();
        ExpectError(() => chart.AddSeries(series: null), "add_series without a series");
        ExpectError(() => chart.AddSeries(series: all[1]), "add_series of a series the chart has");
        ExpectError(() => chart.RemoveSeries(series: null), "remove_series without a series");
        ExpectError(() => chart.RemoveSeries(series: all[0]), "remove_series of a series the chart does not have");
        ExpectError(() => shown.Add(chart.GetSeriesColor(series: null)), "get_series_color without a series");
        ExpectError(() => shown.Add(chart.GetSeriesColor(series: all[0])), "get_series_color of a foreign series");
        ExpectError(() => found.Add(chart.GetSeriesAtPosition(position: new Vector2(float.NaN, 0))), "get_series_at_position with NAN");
        ExpectList(shown, new[] { Colors.White, Colors.White }, "white for wrong input");
        Expect(found.Count == 1 && found[0] == null && chart.Series.Count == 8, "wrong input changes nothing");
        chart.Series = new Godot.Collections.Array<ChartSeries> { null, all[2], all[2] };
        ExpectEqual(chart.Series.Count, 3, "an empty entry and the same series twice are allowed");
        Expect(chart.HasThemeStylebox("panel") && chart.HasThemeFont("font") && chart.HasThemeColor("font_color"), "theme items of Chart");
        Expect(chart.HasThemeColor("grid_color") && chart.HasThemeColor("axis_color") && chart.HasThemeColor("title_color"), "theme colors of AxisChart");
        ExpectEqual((chart.GetThemeConstant("marker_size"), chart.GetThemeConstant("grid_separation"), chart.GetThemeConstant("fill_opacity"), chart.GetThemeConstant("line_width")), (8, 44, 25, 2), "theme constants of LineChart");
        chart.Free();
    }

    private void TestAxis()
    {
        var chart = new LineChart();
        ChartAxis axis = chart.YAxis;
        ExpectEqual((axis.Title, axis.Prefix, axis.Suffix, axis.TickStep), ("", "", "", 0.0), "the texts of a new axis");
        ExpectEqual((axis.AutoMin, axis.AutoMax, axis.MinValue, axis.MaxValue, axis.GridVisible, axis.LabelsVisible), (true, true, 0.0, 1.0, true, true), "the range of a new axis");
        Expect(axis.LabelCallback.Target == null && axis.LabelCallback.Delegate == null, "no label_callback from the start");
        Expect(chart.XAxis != null && chart.XAxis != axis, "a chart makes its two axes itself");
        chart.XAxis = axis;
        Expect(chart.XAxis == axis, "two axes may be one");
        chart.XAxis = null;
        Expect(chart.XAxis != null && chart.XAxis != axis, "null gives a new x axis");
        chart.YAxis = null;
        Expect(chart.YAxis != null && chart.YAxis != axis, "null gives a new y axis");
        ExpectEqual(chart.CoordinateAnchor, Corner.BottomLeft, "the axes start bottom left");
        ExpectError(() => chart.Set("coordinate_anchor", 9), "a corner that does not exist");
        ExpectError(() => axis.MinValue = double.NaN, "min_value NAN");
        ExpectError(() => axis.MaxValue = double.PositiveInfinity, "max_value INF");
        ExpectError(() => axis.TickStep = -1, "a negative tick_step");
        ExpectEqual((chart.CoordinateAnchor, axis.MinValue, axis.MaxValue, axis.TickStep), (Corner.BottomLeft, 0.0, 1.0, 0.0), "wrong input changes nothing");
        chart.Free();
    }

    private void TestKindsApi()
    {
        var line = new LineChart();
        var bars = new BarChart();
        var points = new ScatterChart();
        var edit = new LineChartEdit();
        var pie = new PieChart();
        var radar = new RadarChart();
        var charts = new Chart[] { line, bars, points, edit, pie, radar };
        foreach (Chart chart in charts)
        {
            Add(chart);
        }
        ExpectEqual((line.Filled, bars.Stacked), (false, false), "filled and stacked from the start");
        ExpectEqual((edit.Editable, edit.EditedSeries, edit.ValueSnap, edit.ValuesOnly, edit.XSnap, (long)edit.GetSelectedPoint()), (true, 0, 0.0, false, 0.0, -1L), "LineChartEdit from the start");
        ExpectEqual((long)LineChartEdit.NoPoint, -1L, "NO_POINT");
        ExpectEqual((bars.GetThemeConstant("bar_separation"), bars.GetThemeConstant("group_separation"), bars.GetThemeConstant("bar_max_width"), bars.HasThemeColor("marker_color")), (2, 12, 64, true), "theme items of BarChart");
        ExpectEqual(points.GetThemeConstant("marker_opacity"), 70, "theme item of ScatterChart");
        ExpectEqual((edit.GetThemeConstant("grab_size"), edit.HasThemeColor("selected_color"), edit.HasThemeStylebox("focus")), (32, true, true), "theme items of LineChartEdit");
        edit.EditedSeries = 1;
        ExpectError(() => edit.EditedSeries = -1, "a negative edited_series");
        ExpectError(() => edit.ValueSnap = -1, "a negative value_snap");
        ExpectError(() => edit.XSnap = double.NaN, "x_snap NAN");
        ExpectError(() => edit.SelectPoint(index: 99), "select_point behind the last point");
        ExpectEqual((edit.EditedSeries, edit.ValueSnap, edit.XSnap, (long)edit.GetSelectedPoint()), (1, 0.0, 0.0, -1L), "wrong input changes nothing");

        ExpectEqual((pie.Counterclockwise, pie.InnerRadiusRatio, pie.Prefix, pie.Suffix, pie.SliceLabel, pie.StartAngleDegrees), (false, 0.0, "", "", PieChart.SliceLabelEnum.Percent, 0.0), "PieChart from the start");
        ExpectList(new[] { PieChart.SliceLabelEnum.None, PieChart.SliceLabelEnum.Percent, PieChart.SliceLabelEnum.Value, PieChart.SliceLabelEnum.Title, PieChart.SliceLabelEnum.Max }.Select(label => (int)label), new[] { 0, 1, 2, 3, 4 }, "enum SliceLabel");
        ExpectEqual((pie.GetThemeConstant("slice_separation"), pie.HasThemeColor("marker_color"), pie.HasThemeColor("empty_color")), (2, true, true), "theme items of PieChart");
        pie.Prefix = "$";
        pie.Suffix = " G";
        pie.SliceLabel = PieChart.SliceLabelEnum.Value;
        ChartSeries iron = MakeSeries("Iron", 320);
        pie.AddSeries(series: iron);
        ExpectEqual(pie.GetTooltip(pie.GetSliceCenter(series: iron)), "Iron: $320 G (100%)", "prefix and suffix of a pie");
        pie.InnerRadiusRatio = 2;
        ExpectEqual(pie.InnerRadiusRatio, 0.95, "a hole is at most 0.95");
        pie.InnerRadiusRatio = -1;
        ExpectEqual(pie.InnerRadiusRatio, 0.0, "a hole is at least 0");
        pie.StartAngleDegrees = 450;
        ExpectEqual(pie.StartAngleDegrees, 90.0, "450 degrees are 90");
        pie.StartAngleDegrees = -90;
        ExpectEqual(pie.StartAngleDegrees, 270.0, "-90 degrees are 270");
        ExpectError(() => pie.InnerRadiusRatio = double.NaN, "inner_radius_ratio NAN");
        ExpectError(() => pie.StartAngleDegrees = double.PositiveInfinity, "start_angle_degrees INF");
        ExpectError(() => pie.Set("slice_label", 9), "a slice label that does not exist");
        ExpectEqual((pie.InnerRadiusRatio, pie.StartAngleDegrees, pie.SliceLabel), (0.0, 270.0, PieChart.SliceLabelEnum.Value), "wrong input changes nothing");

        Expect(radar.AxisTitles.Length == 0 && radar.Filled && radar.ValueAxis != null, "RadarChart from the start");
        ExpectEqual((radar.GetThemeConstant("grid_separation"), radar.GetThemeConstant("fill_opacity"), radar.GetThemeConstant("line_width")), (16, 25, 2), "theme constants of RadarChart");
        Expect(radar.HasThemeColor("grid_color") && radar.HasThemeColor("axis_color") && radar.HasThemeColor("title_color"), "theme colors of RadarChart");
        radar.Filled = false;
        var rangeAxis = new ChartAxis();
        radar.ValueAxis = rangeAxis;
        Expect(!radar.Filled && radar.ValueAxis == rangeAxis, "filled and value_axis");
        radar.ValueAxis = null;
        Expect(radar.ValueAxis != null && radar.ValueAxis != rangeAxis, "null gives a new value_axis");
        foreach (Chart chart in charts)
        {
            chart.Free();
        }
    }

    private async Task TestLegend()
    {
        var chart = new LineChart();
        var legend = new ChartLegend();
        Expect(legend.Chart == null && !legend.Vertical, "ChartLegend from the start");
        ExpectEqual((legend.GetThemeConstant("h_separation"), legend.GetThemeConstant("v_separation")), (20, 4), "theme constants of ChartLegend");
        Add(chart);
        AddChild(node: legend);
        ChartSeries anna = MakeSeries("Anna", 1);
        ChartSeries ben = MakeSeries("Ben", 2);
        chart.AddSeries(series: anna);
        chart.AddSeries(series: ben);
        legend.Chart = chart;
        Expect(legend.Chart == chart, "chart");
        await NextFrame();
        Vector2 row = legend.GetCombinedMinimumSize();
        legend.Vertical = true;
        await NextFrame();
        Vector2 column = legend.GetCombinedMinimumSize();
        Expect(row.X > column.X && column.Y > row.Y, "vertical puts the entries below each other");
        ben.Title = "";
        await NextFrame();
        Expect(legend.GetCombinedMinimumSize().Y < column.Y, "a series without a title has no entry");
        chart.Free();
        Expect(legend.Chart == null, "a deleted chart leaves an empty legend");
        legend.Free();
    }

    // REQ-25: the same checks in GDScript. REQ-26: the same checks on every export.
    private void TestPlatform()
    {
        string platform = OS.GetName();
        foreach (string type in new[] { "LineChart", "LineChartEdit", "BarChart", "ScatterChart", "PieChart", "RadarChart", "ChartLegend", "ChartSeries", "ChartAxis" })
        {
            Expect(ClassDB.CanInstantiate(type), $"REQ-26: {type} on {platform}");
        }
        foreach (string type in new[] { "Chart", "AxisChart" })
        {
            Expect(ClassDB.ClassExists(type) && !ClassDB.CanInstantiate(type), $"{type} is abstract");
        }
    }
}
