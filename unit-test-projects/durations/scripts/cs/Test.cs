using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.Durations;

/// <summary>
/// Checks of TimeSpan, TimeSpanPicker, TimeSpanPickerButton and TimeSpanDialog, one line per requirement of #969, with .NET, [Export] and signals.
/// Same tests as scripts/gd/Test.gd. Each "ERROR" in the console belongs to a line "expected error": the last check counts them.
/// </summary>
public partial class Test : FeatureTest
{
    [Signal]
    public delegate void TimeSetEventHandler(Godot.TimeSpan value);

    [Export] public Godot.TimeSpan WaitTime { get; set; }  // Set in scenes/test_cs.tscn.
    [Export] public Godot.TimeSpan Late { get; set; }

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
        TestCreate();
        TestCalculate();
        TestParts();
        TestChange();
        TestText();
        TestFormat();
        TestLimits();
        TestNet();
        TestVariant();
        TestSave();
        await TestPicker();
        await TestButton();
        await TestDialog();
        ExpectEqual(_errors.Count, _expectedErrors, "no other error in the console");
        OS.RemoveLogger(_errors);
    }

    private void ExpectError<T>(System.Func<T> action, T expected, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _errors.Count;
        ExpectEqual(action(), expected, message);
        ExpectEqual(_errors.Count, before + 1, $"{message}: one error in the console");
        _expectedErrors++;
    }

    private static Godot.TimeSpan Span(long days, long hours, long minutes, long seconds, double milliseconds)
        => new Godot.TimeSpan(days, hours, minutes, seconds, milliseconds);

    private void TestCreate()
    {
        ExpectEqual(new Godot.TimeSpan().TotalMicroseconds, 0, "REQ-1: empty");
        ExpectEqual(Span(0, 1, 30, 0, 0), Span(0, 0, 90, 0, 0), "REQ-1: constructor, the sum of all units");
        ExpectEqual(Span(0, 4, 0, 0, 0).TotalMicroseconds, 14400000000, "REQ-1: 4 hours");
        var original = Godot.TimeSpan.FromMinutes(90);
        ExpectEqual(new Godot.TimeSpan(from: original), Span(0, 1, 30, 0, 0), "REQ-1: constructor, a copy");
        ExpectEqual(Godot.TimeSpan.FromDays(1.5), Span(0, 36, 0, 0, 0), "REQ-1: FromDays");
        ExpectEqual(Godot.TimeSpan.FromHours(4), Span(0, 4, 0, 0, 0), "REQ-1: FromHours");
        ExpectEqual(Godot.TimeSpan.FromHours(-2).TotalMicroseconds, -7200000000, "REQ-1: FromHours, 2 hours ago");
        ExpectEqual(Godot.TimeSpan.FromMinutes(90), Span(0, 1, 30, 0, 0), "REQ-1: FromMinutes");
        ExpectEqual(Godot.TimeSpan.FromSeconds(0.5), Span(0, 0, 0, 0, 500), "REQ-1: FromSeconds");
        ExpectEqual(Godot.TimeSpan.FromMilliseconds(2.4).TotalMicroseconds, 2400, "REQ-1: FromMilliseconds");
        ExpectEqual(Godot.TimeSpan.FromMicroseconds(2400), Span(0, 0, 0, 0, 2.4), "REQ-1: FromMicroseconds");
        ExpectError(() => Godot.TimeSpan.FromMinutes(double.NaN), new Godot.TimeSpan(), "REQ-1: NaN gives zero");
        ExpectError(() => Span(0, 1, 30, 0, double.NaN), new Godot.TimeSpan(), "REQ-1: constructor, NaN gives zero");
    }

    private void TestCalculate()
    {
        var hour = Godot.TimeSpan.FromHours(1);
        ExpectEqual(hour + Godot.TimeSpan.FromMinutes(30), Godot.TimeSpan.FromMinutes(90), "REQ-2: 1 hour and 30 minutes");
        ExpectEqual(hour - Godot.TimeSpan.FromHours(3), Godot.TimeSpan.FromHours(-2), "REQ-3: 1 hour minus 3 hours");
        ExpectEqual(-Godot.TimeSpan.FromHours(2), Godot.TimeSpan.FromHours(-2), "REQ-3: the other sign");
        Expect(hour == Godot.TimeSpan.FromMinutes(60) && hour <= Godot.TimeSpan.FromMinutes(60), "REQ-4: equal");
        Expect(hour != new Godot.TimeSpan() && hour > new Godot.TimeSpan() && hour >= new Godot.TimeSpan(), "REQ-4: longer");
        Expect(Godot.TimeSpan.FromHours(-2) < new Godot.TimeSpan(), "REQ-4: shorter");
    }

    private void TestParts()
    {
        var span = Span(2, 3, 30, 7, 2.4);
        ExpectEqual((span.Days, span.Hours, span.Minutes, span.Seconds, span.Milliseconds, span.Microseconds), (2L, 3L, 30L, 7L, 2L, 400L), "REQ-5: every part");
        ExpectEqual(Godot.TimeSpan.FromMinutes(90).Minutes, 30, "REQ-5: the minutes of 90 minutes");
        span = Godot.TimeSpan.FromMinutes(-150);
        ExpectEqual((span.Hours, span.Minutes), (-2L, -30L), "REQ-5: parts of a negative duration");
        span = Godot.TimeSpan.FromMinutes(90);
        ExpectEqual((span.TotalHours, span.TotalMinutes, span.TotalSeconds), (1.5, 90.0, 5400.0), "REQ-6: 90 minutes in one unit");
        ExpectEqual(Godot.TimeSpan.FromHours(36).TotalDays, 1.5, "REQ-6: TotalDays");
        ExpectEqual(Godot.TimeSpan.FromMilliseconds(2.4).TotalMilliseconds, 2.4, "REQ-6: TotalMilliseconds");
    }

    private void TestChange()
    {
        var span = Span(0, 1, 10, 0, 0);
        span.Minutes = 90;
        ExpectEqual(span, Span(0, 2, 30, 0, 0), "REQ-32: 90 minutes carry over");
        span = Span(2, 3, 30, 0, 0);
        span.Hours = 30;
        ExpectEqual(span, Span(3, 6, 30, 0, 0), "REQ-32: 30 hours carry over");
        span.Days = 4;
        ExpectEqual(span, Span(4, 6, 30, 0, 0), "REQ-32: Days");
        span = Span(0, 0, 1, 10, 0);
        span.Seconds = 90;
        ExpectEqual(span, Span(0, 0, 2, 30, 0), "REQ-32: 90 seconds carry over");
        span = Godot.TimeSpan.FromMilliseconds(2.4);
        span.Microseconds = 1500;
        ExpectEqual(span.TotalMicroseconds, 3500, "REQ-32: 1500 microseconds carry over");
        span = Godot.TimeSpan.FromMilliseconds(2.4);
        span.Milliseconds = 1500;
        ExpectEqual(span.TotalMicroseconds, 1500400, "REQ-32: 1500 milliseconds carry over");
        span = Span(0, 1, 10, 0, 0);
        span.Minutes -= 20;
        ExpectEqual(span, Godot.TimeSpan.FromMinutes(50), "REQ-32: a negative part counts backwards");
        ExpectError(AddNegativeMinutes, Godot.TimeSpan.FromMinutes(90), "AddMinutes(-10) changes nothing");

        span = Godot.TimeSpan.FromDays(1);
        span.AddDays(2);
        span.AddHours(1);
        span.AddMinutes(10);
        span.AddSeconds(30);
        span.AddMilliseconds(500);
        span.AddMicroseconds(400);
        ExpectEqual(span, Span(3, 1, 10, 30, 500.4), "REQ-2: every Add method");
        span.SubtractDays(2);
        span.SubtractHours(1);
        span.SubtractMinutes(10);
        span.SubtractSeconds(30);
        span.SubtractMilliseconds(500);
        span.SubtractMicroseconds(400);
        ExpectEqual(span, Godot.TimeSpan.FromDays(1), "REQ-3: every Subtract method");
    }

    private static Godot.TimeSpan AddNegativeMinutes()
    {
        var span = Godot.TimeSpan.FromMinutes(90);
        span.AddMinutes(-10);
        return span;
    }

    private void TestText()
    {
        var texts = new Dictionary<string, Godot.TimeSpan>
        {
            ["01:30:00"] = Godot.TimeSpan.FromMinutes(90),  // REQ-7
            ["04:00:00"] = Godot.TimeSpan.FromHours(4),
            ["2.03:30:00"] = Span(2, 3, 30, 0, 0),  // REQ-11
            ["00:00:00.002400"] = Godot.TimeSpan.FromMilliseconds(2.4),  // REQ-14
            ["-02:00:00"] = Godot.TimeSpan.FromHours(-2),  // REQ-16
        };
        foreach ((string text, Godot.TimeSpan span) in texts)
        {
            ExpectEqual(span.ToString(), text, "REQ-7, REQ-11, REQ-14, REQ-16: ToString");
            ExpectEqual(Godot.TimeSpan.Parse(text), span, "REQ-18: Parse");
        }
        ExpectEqual(Godot.TimeSpan.Parse(" 00:00:00.5 "), Godot.TimeSpan.FromMilliseconds(500), "REQ-18: spaces and a short fraction");
        foreach (string text in new string[] { "4 hours", "04:00", "24:00:00", "" })
        {
            ExpectError(() => Godot.TimeSpan.Parse(text), new Godot.TimeSpan(), $"REQ-18: \"{text}\" gives zero");
        }
    }

    private void TestFormat()
    {
        ExpectEqual(Godot.TimeSpan.FromHours(4).ToString("hh:mm"), "04:00", "REQ-12: hours and minutes");
        ExpectEqual(Span(0, 0, 1, 23, 456).ToString("mm:ss.fff"), "01:23.456", "REQ-12: a lap time");
        ExpectEqual(Span(0, 0, 1, 23, 456).ToString(@"mm\:ss\.fff"), "01:23.456", "REQ-13: the format of .NET");
        var span = Span(2, 3, 5, 7, 42);
        var formats = new Dictionary<string, string>
        {
            ["d"] = "2", ["ddd"] = "002", ["%h"] = "3", ["hh"] = "03", ["m"] = "5", ["mm"] = "05", ["s"] = "7", ["ss"] = "07",
            ["fff"] = "042", ["FFF"] = "042", ["FF"] = "04",
            ["h' h 'mm' min'"] = "3 h 05 min", ["c"] = "2.03:05:07.042000", [""] = "2.03:05:07.042000",
        };
        foreach ((string format, string expected) in formats)
        {
            ExpectEqual(span.ToString(format), expected, $"REQ-12: \"{format}\"");
        }
        ExpectEqual(Godot.TimeSpan.FromMilliseconds(1999).ToString("ss"), "01", "REQ-12: nothing is rounded");
        ExpectEqual(Godot.TimeSpan.FromHours(-2).ToString("hh:mm"), "-02:00", "REQ-16: a minus in an own format");
        foreach (string format in new string[] { "hh:xx", "hhh", "hh' h" })
        {
            ExpectError(() => Godot.TimeSpan.FromHours(4).ToString(format), "04:00:00", $"REQ-17: \"{format}\" gives the fixed text");
        }
    }

    private void TestLimits()
    {
        var longest = Godot.TimeSpan.FromMicroseconds(long.MaxValue);
        var shortest = Godot.TimeSpan.FromMicroseconds(long.MinValue);
        var step = Godot.TimeSpan.FromMicroseconds(1);
        ExpectError(() => longest + step, longest, "REQ-15: too large stays at the largest value");
        ExpectError(() => shortest - step, shortest, "REQ-15: too small stays at the smallest value");
        ExpectError(() => -shortest, longest, "REQ-15: the smallest value with the other sign");
        ExpectError(() => Godot.TimeSpan.FromDays(1e12), longest, "REQ-15: FromDays");
        ExpectError(() => Span(1000000000000, 0, 0, 0, 0), longest, "REQ-15: constructor, the sum of all units");
    }

    private void TestNet()
    {
        Godot.TimeSpan span = System.TimeSpan.FromMinutes(90.0);
        ExpectEqual(span, Godot.TimeSpan.FromMinutes(90), "REQ-10: from .NET");
        System.TimeSpan net = Godot.TimeSpan.FromHours(-2);
        ExpectEqual(net, System.TimeSpan.FromHours(-2.0), "REQ-10: to .NET");
        span = new System.TimeSpan(ticks: 15);
        ExpectEqual(span.TotalMicroseconds, 1, "REQ-10: a rest below 1 microsecond is lost");
        ExpectError<System.TimeSpan>(() => Godot.TimeSpan.FromMicroseconds(long.MaxValue), System.TimeSpan.MaxValue, "REQ-10: too long for .NET");
        ExpectError<System.TimeSpan>(() => Godot.TimeSpan.FromMicroseconds(long.MinValue), System.TimeSpan.MinValue, "REQ-10: too short for .NET");
    }

    private void TestVariant()
    {
        var span = Godot.TimeSpan.FromHours(4);
        Variant variant = span;
        ExpectEqual(variant.VariantType, Variant.Type.TimeSpan, "Variant.Type.TimeSpan");
        ExpectEqual(variant.AsTimeSpan(), span, "AsTimeSpan");
        var names = new Godot.Collections.Dictionary<Godot.TimeSpan, string> { [span] = "chest" };
        ExpectEqual(names[Godot.TimeSpan.FromMinutes(240)], "chest", "the same length is the same key");
        var spans = new Godot.Collections.Array<Godot.TimeSpan> { span };
        Expect(spans.Contains(Godot.TimeSpan.FromMinutes(240)), "an Array finds it");
        var received = new List<Godot.TimeSpan>();
        TimeSet += value => received.Add(value);
        EmitSignal(SignalName.TimeSet, span);
        Expect(received.SequenceEqual([span]), "REQ-10: a signal");
    }

    private void TestSave()
    {
        ExpectEqual(WaitTime, Godot.TimeSpan.FromHours(4), "REQ-9, REQ-10: the exported duration of this scene");
        ExpectEqual(Late, Godot.TimeSpan.FromHours(-2), "REQ-9, REQ-10: the exported negative duration of this scene");
        var picker = new TimeSpanPicker();
        picker.Value = Span(2, 3, 30, 0, 2.4);
        var scene = new PackedScene();
        scene.Pack(picker);
        picker.Free();
        foreach (string path in new string[] { "user://durations.tscn", "user://durations.scn" })
        {
            ExpectEqual(ResourceSaver.Save(scene, path), Error.Ok, $"REQ-9: save {path}");
            var loaded = ResourceLoader.Load<PackedScene>(path, "", ResourceLoader.CacheMode.Ignore).Instantiate<TimeSpanPicker>();
            ExpectEqual(loaded.Value, Span(2, 3, 30, 0, 2.4), "REQ-9: the same duration after loading");
            loaded.Free();
            DirAccess.RemoveAbsolute(path);
        }
    }

    /// <summary>The numbers of the visible fields.</summary>
    private static string Numbers(TimeSpanPicker picker)
        => string.Join(" ", picker.FindChildren("Value", "SpinBox", true, false).Cast<SpinBox>().Where(field => field.IsVisibleInTree()).Select(field => (int)field.Value));

    /// <summary>One click of the player on the upper arrow of the minutes, as a screen reader does it.</summary>
    private static void ClickMinutesUp(TimeSpanPicker picker)
    {
        picker.FindChildren("Up", "Button", true, false)[2].EmitSignal(BaseButton.SignalName.Pressed);
    }

    private void ExpectSharedProperties(Node node)
    {
        string name = node.GetClass();
        foreach (string unit in new string[] { "days", "hours", "minutes", "seconds", "milliseconds" })
        {
            ExpectEqual(node.Get($"{unit}_visible").AsBool(), true, $"{name}: {unit}_visible is on");
        }
        ExpectEqual(node.Get("value").AsTimeSpan(), new Godot.TimeSpan(), $"{name}: value");
        ExpectEqual(node.Get("min_value").AsTimeSpan(), new Godot.TimeSpan(), $"{name}: min_value");
        ExpectEqual(node.Get("max_value").AsTimeSpan(), Span(999, 23, 59, 59, 999), $"{name}: max_value");
        node.Set("max_value", Godot.TimeSpan.FromHours(2));
        node.Set("value", Godot.TimeSpan.FromHours(3));
        ExpectEqual(node.Get("value").AsTimeSpan(), Godot.TimeSpan.FromHours(2), $"{name}: a value above the longest");
        node.Set("min_value", Godot.TimeSpan.FromHours(5));
        ExpectEqual(node.Get("max_value").AsTimeSpan(), Godot.TimeSpan.FromHours(5), $"{name}: min_value raises max_value");
        node.Set("max_value", Godot.TimeSpan.FromHours(1));
        ExpectEqual(node.Get("max_value").AsTimeSpan(), Godot.TimeSpan.FromHours(5), $"{name}: max_value stays at min_value");
        node.Set("min_value", new Godot.TimeSpan());
        node.Set("value", Godot.TimeSpan.FromMinutes(25));
    }

    private async Task TestPicker()
    {
        var picker = new TimeSpanPicker();
        AddChild(picker);
        var changes = new List<Godot.TimeSpan>();
        picker.ValueChanged += value => changes.Add(value);
        ExpectSharedProperties(picker);
        picker.Editable = false;
        picker.Editable = true;
        ExpectEqual(changes.Count, 0, "REQ-24: nothing for changes by the script");
        ClickMinutesUp(picker);
        Expect(changes.SequenceEqual([Godot.TimeSpan.FromMinutes(26)]), "REQ-24: a change by the player");

        picker.Value = Godot.TimeSpan.FromMinutes(90);
        ExpectEqual(Numbers(picker), "0 1 30 0 0", "REQ-21: all fields");
        picker.DaysVisible = false;
        picker.HoursVisible = false;
        ExpectEqual(Numbers(picker), "90 0 0", "REQ-21: 90 minutes stay 90");
        picker.HoursVisible = true;
        picker.MinutesVisible = false;
        picker.MillisecondsVisible = false;
        ExpectEqual(Numbers(picker), "1 1800", "REQ-21: hidden minutes count in the seconds");
        picker.MinutesVisible = true;
        picker.SecondsVisible = false;
        picker.Value = Span(0, 0, 25, 30, 0);
        ClickMinutesUp(picker);
        ExpectEqual(picker.Value, Godot.TimeSpan.FromMinutes(26), "REQ-21: a rest that no field shows becomes zero");

        picker.FocusFirstField();
        Expect(picker.IsAncestorOf(GetViewport().GuiGetFocusOwner()), "FocusFirstField");
        ExpectEqual(picker.GetThemeConstant("buttons_height"), 32, "theme constant buttons_height");
        picker.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task TestButton()
    {
        var button = new TimeSpanPickerButton();
        AddChild(button);
        var changes = new List<Godot.TimeSpan>();
        var closed = new List<Godot.TimeSpan>();
        button.ValueChanged += value => changes.Add(value);
        button.PopupClosed += () => closed.Add(button.Value);
        ExpectSharedProperties(button);
        ExpectEqual(button.Text, "00:25:00", "TimeSpanPickerButton: Text");
        ExpectEqual(changes.Count, 0, "REQ-24: the button reports nothing for changes by the script");
        button.GetPopup().Popup();
        ClickMinutesUp(button.GetPicker());
        button.GetPopup().Hide();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(changes.SequenceEqual([Godot.TimeSpan.FromMinutes(26)]), "REQ-24: the button reports a change by the player");
        Expect(closed.SequenceEqual([Godot.TimeSpan.FromMinutes(26)]), "TimeSpanPickerButton: PopupClosed comes once");
        button.QueueFree();
    }

    private async Task TestDialog()
    {
        var dialog = new TimeSpanDialog();
        AddChild(dialog);
        var selected = new List<Godot.TimeSpan>();
        dialog.ValueSelected += value => selected.Add(value);
        ExpectEqual(dialog.Title, "Set a Duration", "TimeSpanDialog: Title");
        ExpectSharedProperties(dialog);
        dialog.PopupCentered();
        ClickMinutesUp(dialog.GetPicker());
        ExpectEqual(dialog.GetPicker().Value, Godot.TimeSpan.FromMinutes(26), "REQ-27: the fields show the new duration");
        ExpectEqual(dialog.Value, Godot.TimeSpan.FromMinutes(25), "REQ-27: Value keeps the old one until OK");
        dialog.GetCancelButton().EmitSignal(BaseButton.SignalName.Pressed);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ExpectEqual(selected.Count, 0, "REQ-27: Cancel reports nothing");
        ExpectEqual(dialog.Value, Godot.TimeSpan.FromMinutes(25), "REQ-27: Cancel changes nothing");
        ExpectEqual(dialog.GetPicker().Value, Godot.TimeSpan.FromMinutes(25), "REQ-27: Cancel brings the fields back");
        dialog.PopupCentered();
        ClickMinutesUp(dialog.GetPicker());
        dialog.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(selected.SequenceEqual([Godot.TimeSpan.FromMinutes(26)]), "REQ-27: OK reports the duration once");
        ExpectEqual(dialog.Value, Godot.TimeSpan.FromMinutes(26), "REQ-27: Value after OK");
        Expect(!dialog.Visible, "REQ-27: OK closes the dialog");
        dialog.QueueFree();
    }
}
