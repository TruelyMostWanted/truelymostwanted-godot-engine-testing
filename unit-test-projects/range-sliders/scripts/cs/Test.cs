using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.RangeSliders;

/// <summary>Checks of Interval, HRangeSlider and VRangeSlider, one line per requirement of #1319 with the proof "project".
/// Same tests as scripts/gd/Test.gd. Each "ERROR" in the console belongs to a line "expected error": the last check counts them.</summary>
public partial class Test : FeatureTest
{
    private const string ScenePath = "user://range_slider.tscn";

    private readonly ErrorCounter _errors = new ErrorCounter();
    private int _expectedErrors;
    private int _filtered; // How often the shop of REQ-11 filtered.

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

    /// <summary>The own control of REQ-30.</summary>
    public partial class Bar : Interval
    {
        public int Draws;
        public double DrawnFrom;
        public double DrawnTo;
        public readonly List<(double, double)> Changes = new List<(double, double)>();

        public override void _Draw()
        {
            Draws++;
            DrawnFrom = RatioFromValue(value: LowerValue);
            DrawnTo = RatioFromValue(value: UpperValue);
        }

        public override void _ValuesChanged(double lower, double upper)
        {
            Changes.Add((lower, upper));
        }
    }

    protected override async Task RunTests()
    {
        OS.AddLogger(_errors);
        TestSave();
        TestSignals();
        TestSetValues();
        TestWrongInput();
        await TestShop();
        TestApi();
        await TestOwnControl();
        ExpectEqual(_errors.Count, _expectedErrors, "no other error in the console");
        OS.RemoveLogger(_errors);
    }

    private void ExpectError(System.Action action, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _errors.Count;
        action();
        ExpectEqual(_errors.Count, before + 1, $"{message}: one error in the console");
        _expectedErrors++;
    }

    private void ExpectValues(Interval interval, double lower, double upper, string message)
        => ExpectEqual((interval.LowerValue, interval.UpperValue), (lower, upper), message);

    private void TestSave()
    {
        var slider = new HRangeSlider();
        slider.MaxValue = 100000;
        slider.SetValues(lower: 1000, upper: 25000);
        var scene = new PackedScene();
        scene.Pack(path: slider);
        slider.Free();
        ExpectEqual(ResourceSaver.Save(resource: scene, path: ScenePath), Error.Ok, "REQ-3: save the scene");
        var loaded = ResourceLoader.Load<PackedScene>(path: ScenePath, cacheMode: ResourceLoader.CacheMode.Ignore).Instantiate<HRangeSlider>();
        AddChild(node: loaded);
        ExpectValues(loaded, 1000, 25000, "REQ-3: the same values after loading");
        ExpectEqual(loaded.MaxValue, 100000.0, "REQ-3: the same range after loading");
        loaded.Free();
        DirAccess.RemoveAbsolute(path: ScenePath);
    }

    private void TestSignals()
    {
        var slider = new HRangeSlider();
        AddChild(node: slider);
        var lower = new List<double>();
        var upper = new List<double>();
        var both = new List<(double, double)>();
        slider.LowerValueChanged += value => lower.Add(value);
        slider.UpperValueChanged += value => upper.Add(value);
        slider.ValuesChanged += (from, to) => both.Add((from, to));
        slider.LowerValue = 10;
        Expect(lower.Count == 1 && lower[0] == 10 && upper.Count == 0 && both.Count == 1 && both[0] == (10, 100), "REQ-9: the lower value changed");
        slider.UpperValue = 90;
        Expect(lower.Count == 1 && upper.Count == 1 && upper[0] == 90 && both.Count == 2 && both[1] == (10, 90), "REQ-9: the upper value changed");
        slider.LowerValue = 10;
        slider.UpperValue = 90;
        slider.SetValues(lower: 10, upper: 90);
        ExpectEqual((lower.Count, upper.Count, both.Count), (1, 1, 2), "REQ-9: nothing without a change");
        slider.Free();
    }

    private void TestSetValues()
    {
        var slider = new HRangeSlider();
        AddChild(node: slider);
        int lower = 0;
        int upper = 0;
        int both = 0;
        slider.LowerValueChanged += _ => lower++;
        slider.UpperValueChanged += _ => upper++;
        slider.ValuesChanged += (_, _) => both++;
        slider.SetValues(lower: 20, upper: 80);
        ExpectEqual((lower, upper, both), (1, 1, 1), "REQ-12: SetValues sends one message");
        slider.SetValuesNoSignal(lower: 30, upper: 70);
        ExpectEqual((lower, upper, both), (1, 1, 1), "REQ-12: SetValuesNoSignal sends none");
        ExpectValues(slider, 30, 70, "REQ-12: SetValuesNoSignal sets both");
        slider.Free();
    }

    private void TestWrongInput()
    {
        var slider = new HRangeSlider();
        AddChild(node: slider);
        slider.SetValues(lower: 30, upper: 70);
        slider.LowerValue = 90;
        ExpectValues(slider, 70, 70, "REQ-13: the lower value stops at the upper one");
        slider.SetValues(lower: 30, upper: 70);
        slider.UpperValue = 10;
        ExpectValues(slider, 30, 30, "REQ-13: the upper value stops at the lower one");
        slider.SetValues(lower: 30, upper: 70);
        ExpectError(() => slider.SetValues(lower: 80, upper: 20), "REQ-13: SetValues in the wrong order");
        ExpectError(() => slider.SetValuesNoSignal(lower: 80, upper: 20), "REQ-13: SetValuesNoSignal in the wrong order");
        ExpectError(() => slider.SetValues(lower: double.NaN, upper: 50), "REQ-13: SetValues with NAN");
        ExpectValues(slider, 30, 70, "REQ-13: wrong input changes nothing");
        slider.Free();
    }

    private static void SendKey(Key key)
    {
        foreach (bool pressed in new[] { true, false })
        {
            var input = new InputEventKey();
            input.Keycode = key;
            input.Pressed = pressed;
            Input.ParseInputEvent(@event: input);
            Input.FlushBufferedEvents();
        }
    }

    private void SendButton(MouseButton button, Vector2 position, bool pressed)
    {
        var input = new InputEventMouseButton();
        input.ButtonIndex = button;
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

    // REQ-11: the shop of step 2 of the guide, without a pointer. The slider is 400 pixels long, x = 360 is at about 90.
    private async Task TestShop()
    {
        var slider = new HRangeSlider();
        slider.SetValues(lower: 10, upper: 30);
        AddChild(node: slider);
        slider.Size = new Vector2(x: 400, y: 40);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        int started = 0;
        int ended = 0;
        int changes = 0;
        slider.ValuesChanged += (_, _) =>
        {
            changes++;
            if (!slider.IsDragging())
            {
                _filtered++;
            }
        };
        slider.DragStarted += () => started++;
        slider.DragEnded += valueChanged =>
        {
            ended++;
            if (valueChanged)
            {
                _filtered++;
            }
        };
        float y = slider.Size.Y / 2;

        slider.GrabFocus();
        SendKey(Key.Right);
        ExpectValues(slider, 11, 30, "REQ-11: a key moves the lower handle");
        ExpectEqual(_filtered, 1, "REQ-11: the shop filters once for a key");

        SendButton(MouseButton.Left, new Vector2(x: 360, y: y), true);
        Expect(slider.IsDragging(), "REQ-11: the press starts a drag");
        SendMotion(new Vector2(x: 300, y: y));
        SendMotion(new Vector2(x: 240, y: y));
        Expect(changes >= 3, "REQ-11: ValuesChanged comes during the drag");
        ExpectEqual(_filtered, 1, "REQ-11: the shop waits during the drag");
        SendButton(MouseButton.Left, new Vector2(x: 240, y: y), false);
        ExpectEqual((started, ended), (1, 1), "REQ-11: one DragStarted and one DragEnded");
        ExpectEqual(_filtered, 2, "REQ-11: the shop filters once when the handle is let go");
        Expect(slider.UpperValue > 50 && slider.UpperValue < 70, "REQ-11: the upper handle moved to the pointer");

        double lowerBefore = slider.LowerValue;
        SendButton(MouseButton.WheelUp, new Vector2(x: 30, y: y), true);
        SendButton(MouseButton.WheelUp, new Vector2(x: 30, y: y), false);
        ExpectEqual(slider.LowerValue, lowerBefore + 1, "REQ-11: the wheel moves the nearest handle");
        ExpectEqual(_filtered, 3, "REQ-11: the shop filters once for the wheel");

        slider.CustomArrowStep = 5;
        SendKey(Key.Right);
        ExpectEqual(slider.LowerValue, lowerBefore + 6, "REQ-11: CustomArrowStep sets how far a key moves");
        ExpectEqual(_filtered, 4, "REQ-11: the shop filters once for the next key");
        ExpectEqual((started, ended), (1, 1), "REQ-11: keys and the wheel have no drag");
        slider.Free();
    }

    // REQ-27: every public name, the same in GDScript. REQ-28: the same checks on every export.
    private void TestApi()
    {
        var slider = new HRangeSlider();
        AddChild(node: slider);
        ExpectEqual((slider.MinValue, slider.MaxValue, slider.Step, slider.MinDistance), (0.0, 100.0, 1.0, 0.0), "REQ-27: the range from the start");
        ExpectValues(slider, 0, 100, "REQ-27: the values from the start");
        ExpectEqual((slider.ExpEdit, slider.Editable, slider.Scrollable, slider.TicksOnBorders), (false, true, true, false), "REQ-27: the switches from the start");
        ExpectEqual((slider.CustomArrowStep, slider.TickCount, slider.TicksPosition), (0.0, 0, Slider.TickPosition.BottomRight), "REQ-27: the ticks and the key step from the start");
        ExpectEqual(slider.RatioFromValue(value: 25), 0.25, "REQ-27: RatioFromValue");
        ExpectEqual(slider.RatioToValue(ratio: 0.25), 25.0, "REQ-27: RatioToValue");
        Expect(!slider.IsDragging(), "REQ-27: IsDragging");
        slider.Editable = false;
        slider.Scrollable = false;
        slider.TicksOnBorders = true;
        slider.TickCount = 6;
        slider.TicksPosition = Slider.TickPosition.Center;
        slider.CustomArrowStep = 5;
        ExpectEqual((slider.Editable, slider.Scrollable, slider.TicksOnBorders), (false, false, true), "REQ-27: the switches");
        ExpectEqual((slider.CustomArrowStep, slider.TickCount, slider.TicksPosition), (5.0, 6, Slider.TickPosition.Center), "REQ-27: the ticks and the key step");
        slider.CustomArrowStep = -1;
        ExpectEqual(slider.CustomArrowStep, 0.0, "REQ-27: a negative key step counts as 0");
        ExpectError(() => slider.TicksPosition = (Slider.TickPosition)9, "REQ-27: a side of the ticks that does not exist");
        ExpectEqual(slider.TicksPosition, Slider.TickPosition.Center, "REQ-27: it changes nothing");
        slider.Step = 5;
        slider.MinDistance = 10;
        slider.SetValues(lower: 52, upper: 53);
        ExpectValues(slider, 50, 60, "REQ-27: Step and MinDistance");
        slider.MinDistance = 0;
        slider.Step = 1;
        slider.MaxValue = 100000;
        slider.ExpEdit = true;
        ExpectEqual(slider.RatioToValue(ratio: 0.5), 316.0, "REQ-27: ExpEdit");
        slider.MinValue = 1000;
        ExpectEqual(slider.LowerValue, 1000.0, "REQ-27: MinValue");
        slider.Free();

        var standing = new VRangeSlider();
        AddChild(node: standing);
        standing.SetValues(lower: 10, upper: 30);
        ExpectValues(standing, 10, 30, "REQ-27: VRangeSlider");
        standing.Free();

        string platform = OS.GetName();
        Expect(ClassDB.CanInstantiate(@class: "HRangeSlider") && ClassDB.CanInstantiate(@class: "VRangeSlider"), $"REQ-28: both sliders on {platform}");
    }

    private async Task TestOwnControl()
    {
        var bar = new Bar();
        bar.MaxValue = 20;
        bar.SetValues(lower: 4, upper: 10);
        ExpectEqual(bar.Changes.Count, 0, "REQ-30: no _ValuesChanged before the scene tree");
        bar.Size = new Vector2(x: 200, y: 8);
        AddChild(node: bar);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        int draws = bar.Draws;
        Expect(draws > 0, "REQ-30: the own control draws");
        bar.SetValues(lower: 5, upper: 12);
        Expect(bar.Changes.Count == 1 && bar.Changes[0] == (5, 12), "REQ-30: one _ValuesChanged for SetValues");
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        ExpectEqual(bar.Draws, draws + 1, "REQ-30: it draws again after SetValues");
        ExpectEqual((bar.DrawnFrom, bar.DrawnTo), (0.25, 0.6), "REQ-30: at the places of the two values");
        bar.SetValuesNoSignal(lower: 6, upper: 13);
        Expect(bar.Changes.Count == 2 && bar.Changes[1] == (6, 13), "REQ-30: one more for SetValuesNoSignal");
        bar.Free();
    }
}
