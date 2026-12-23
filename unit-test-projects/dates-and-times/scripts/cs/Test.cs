using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.DatesAndTimes;

/// <summary>
/// Checks of DateTime, DateTimePicker, DateTimePickerButton and DateTimeDialog, one line per requirement of #994, with .NET, [Export] and signals.
/// Same tests as scripts/gd/Test.gd. No check depends on the time zone of the machine.
/// Each "ERROR" in the console belongs to a line "expected error": the last check counts them.
/// </summary>
public partial class Test : FeatureTest
{
    // 24 December 2026, 17:30 UTC.
    private const long EventUnix = 1798133400;
    private const long EventUsec = 1798133400000000;

    [Export] public Godot.DateTime StartsAt { get; set; }  // Set in scenes/test_cs.tscn.
    [Export] public Godot.DateTime Birthday { get; set; }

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
        OS.AddLogger(logger: _errors);
        TestCreate();
        TestParts();
        TestCompare();
        TestCalculate();
        TestChange();
        TestText();
        TestFormat();
        TestLimits();
        TestNet();
        TestSave();
        await TestPicker();
        await TestButton();
        await TestDialog();
        Measure();
        ExpectEqual(_errors.Count, _expectedErrors, "no other error in the console");
        OS.RemoveLogger(logger: _errors);
    }

    private void ExpectError<T>(System.Func<T> action, T expected, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _errors.Count;
        ExpectEqual(action(), expected, message);
        ExpectEqual(_errors.Count, before + 1, $"{message}: one error in the console");
        _expectedErrors++;
    }

    private static Godot.DateTime Event() => Godot.DateTime.FromUnixTime(unixTime: EventUnix);

    private static Godot.DateTime Local(long year, long month, long day, long hour = 0, long minute = 0, long second = 0)
        => new Godot.DateTime(year: year, month: month, day: day, hour: hour, minute: minute, second: second);

    private static Godot.TimeSpan Days(double days) => Godot.TimeSpan.FromDays(days: days);

    private void TestCreate()
    {
        Expect(System.Math.Abs(Godot.DateTime.Now().UnixTime - Time.GetUnixTimeFromSystem()) < 2.0, "REQ-1: Now");
        var local = Local(2026, 12, 24, 18, 30, 45);
        ExpectEqual((local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second), (2026L, 12L, 24L, 18L, 30L, 45L), "REQ-2: date and time");
        ExpectEqual(new Godot.DateTime(year: 2026, month: 12, day: 24), Local(2026, 12, 24), "REQ-2: a day at 00:00");
        ExpectEqual(Godot.DateTime.FromParts(year: 2026, month: 12, day: 24, hour: 18, minute: 30, second: 45), local, "REQ-2: FromParts, local time");
        ExpectEqual(new Godot.DateTime(from: local), local, "REQ-2: a copy");
        ExpectEqual(Godot.DateTime.Parse(text: "2026-12-24T17:30:00Z"), Event(), "REQ-12: from a text");
        ExpectEqual(new Godot.DateTime(text: "2026-12-24T17:30:00Z"), Event(), "REQ-12: constructor with a text");
        ExpectEqual(new Godot.DateTime(text: ""), new Godot.DateTime(), "REQ-12: constructor with an empty text, no error");
        ExpectEqual(Godot.DateTime.LocalTime, -2147483648L, "LocalTime");
        ExpectEqual(Godot.DateTime.Utc, 0L, "Utc");
    }

    private void TestParts()
    {
        var local = Local(2026, 12, 24, 18, 30, 0);
        ExpectEqual(local.Weekday, (long)Time.Weekday.Thursday, "REQ-3: a Thursday");
        ExpectEqual((local.Millisecond, local.Microsecond), (0L, 0L), "REQ-3: fractions");
        var parts = local.ToDictionary();
        ExpectEqual(((long)parts["year"], (long)parts["month"], (long)parts["day"], (long)parts["weekday"]), (2026L, 12L, 24L, (long)Time.Weekday.Thursday), "REQ-3: ToDictionary, the day");
        ExpectEqual(((long)parts["hour"], (long)parts["minute"], (long)parts["second"]), (18L, 30L, 0L), "REQ-3: ToDictionary, the time");
        var utc = Event().ToDictionary(offsetMinutes: Godot.DateTime.Utc);
        ExpectEqual(((long)utc["day"], (long)utc["hour"], (long)utc["minute"]), (24L, 17L, 30L), "REQ-4: UTC");
        ExpectEqual((long)Event().ToDictionary(offsetMinutes: 60)["hour"], 18L, "REQ-4: +60 minutes");
        ExpectEqual((long)Event().ToDictionary(offsetMinutes: -840)["hour"], 3L, "REQ-4: -840 minutes");
        ExpectError(() => Event().ToDictionary(offsetMinutes: 1).Count, 0, "REQ-4: no zone has 1 minute");
        ExpectEqual(Godot.DateTime.FromParts(year: 2026, month: 12, day: 24, hour: 18, minute: 30, second: 0, offsetMinutes: 60), Event(), "REQ-4: FromParts with an offset");

        var empty = new Godot.DateTime();
        Expect(empty.IsEmpty(), "REQ-15: a new date is empty");
        ExpectEqual((empty.Year, empty.Month, empty.Day, empty.Weekday, empty.Hour, empty.UnixMicroseconds), (0L, 0L, 0L, 0L, 0L, 0L), "REQ-15: its parts are 0");
        ExpectEqual(empty.ToString(), "", "REQ-15: its text is empty");
        ExpectEqual(empty.ToString(format: "yyyy"), "", "REQ-15: its own format is empty");
        ExpectEqual(empty.ToDictionary().Count, 0, "REQ-15: its dictionary is empty");
        Expect(!Godot.DateTime.FromUnixTime(unixTime: 0).IsEmpty(), "REQ-15: 1970 is a date");
    }

    private void TestCompare()
    {
        var early = Event();
        var late = Godot.DateTime.FromUnixTime(unixTime: EventUnix + 1);
        Expect(early < late && late > early && early <= late && late >= early, "REQ-5: earlier and later");
        Expect(early == Event() && early <= Event() && early >= Event() && early != late, "REQ-5: equal");
        Expect(early.CompareTo(other: late) < 0, "REQ-5: CompareTo");
        Expect(early.Equals(other: Event()) && early.GetHashCode() == Event().GetHashCode(), "REQ-5: Equals and the hash");
        var dates = new List<Godot.DateTime> { late, early, new Godot.DateTime() };
        dates.Sort();
        ExpectEqual((dates[0], dates[1], dates[2]), (new Godot.DateTime(), early, late), "REQ-15: an empty date is the earliest");
        Variant value = early;
        ExpectEqual(value.VariantType, Variant.Type.DateTime, "VariantType");
        ExpectEqual(value.AsDateTime(), early, "AsDateTime");
    }

    private void TestCalculate()
    {
        var twoHours = Godot.TimeSpan.FromHours(hours: 2);
        var later = Event() + twoHours;
        ExpectEqual(later - Event(), twoHours, "REQ-6: the duration between two dates");
        ExpectEqual(later - twoHours, Event(), "REQ-6: a date minus a duration");
        ExpectEqual(Event() - later, Godot.TimeSpan.FromHours(hours: -2), "REQ-6: negative if earlier");
        ExpectError(() => Event() - new Godot.DateTime(), new Godot.TimeSpan(), "REQ-6: no duration to an empty date");
        ExpectError(() => new Godot.DateTime() + twoHours, new Godot.DateTime(), "REQ-6: an empty date stays empty");

        var daily = Local(2026, 3, 28, 18, 30, 0);
        daily.AddDays(days: 1);
        ExpectEqual((daily.Day, daily.Hour, daily.Minute), (29L, 18L, 30L), "REQ-7: one day later, across the clock change in Europe");
        var monthly = Local(2026, 10, 24, 18, 30, 0);
        monthly.AddMonths(months: 1);
        ExpectEqual((monthly.Month, monthly.Hour, monthly.Minute), (11L, 18L, 30L), "REQ-7: one month later");

        var payday = Local(2026, 1, 31);
        payday.AddMonths(months: 1);
        ExpectEqual((payday.Month, payday.Day), (2L, 28L), "REQ-8: 31 January plus 1 month");
        payday = Local(2028, 1, 31);
        payday.AddMonths(months: 1);
        ExpectEqual((payday.Month, payday.Day), (2L, 29L), "REQ-8: in a leap year");
        ExpectEqual((Godot.DateTime.DaysInMonth(year: 2026, month: 2), Godot.DateTime.DaysInMonth(year: 2028, month: 2)), (28L, 29L), "REQ-8: DaysInMonth");
        ExpectError(() => Godot.DateTime.DaysInMonth(year: 2026, month: 13), 0L, "REQ-8: month 13 has no days");

        var moved = Event();
        moved.AddYears(years: 1, offsetMinutes: Godot.DateTime.Utc);
        moved.AddMonths(months: 1, offsetMinutes: Godot.DateTime.Utc);
        moved.AddDays(days: 1, offsetMinutes: Godot.DateTime.Utc);
        ExpectEqual(moved.ToString(offsetMinutes: Godot.DateTime.Utc), "2028-01-25T17:30:00Z", "REQ-7: AddYears, AddMonths, AddDays");
        moved.SubtractDays(days: 1, offsetMinutes: Godot.DateTime.Utc);
        moved.SubtractMonths(months: 1, offsetMinutes: Godot.DateTime.Utc);
        moved.SubtractYears(years: 1, offsetMinutes: Godot.DateTime.Utc);
        ExpectEqual(moved, Event(), "REQ-7: SubtractYears, SubtractMonths, SubtractDays");
        moved.AddHours(hours: 1);
        moved.AddMinutes(minutes: 10);
        moved.AddSeconds(seconds: 30);
        moved.AddMilliseconds(milliseconds: 500);
        moved.AddMicroseconds(microseconds: 400);
        ExpectEqual(moved.ToString(offsetMinutes: Godot.DateTime.Utc), "2026-12-24T18:40:30.500400Z", "REQ-6: the Add methods of exact time");
        moved.SubtractHours(hours: 1);
        moved.SubtractMinutes(minutes: 10);
        moved.SubtractSeconds(seconds: 30);
        moved.SubtractMilliseconds(milliseconds: 500);
        moved.SubtractMicroseconds(microseconds: 400);
        ExpectEqual(moved, Event(), "REQ-6: the Subtract methods of exact time");
        ExpectError(() => { var date = Event(); date.AddDays(days: -1); return date; }, Event(), "AddDays(-1) changes nothing");

        var summer = Local(2026, 7, 1, 12, 0, 0);
        ExpectEqual(summer.Hour, 12L, "REQ-9: a July date keeps its clock");
        ExpectEqual(Godot.DateTime.Parse(text: summer.ToString()), summer, "REQ-9: its text holds the offset of July");
        System.DateTime utc = summer;
        ExpectEqual(new System.DateTime(2026, 7, 1, 12, 0, 0) - utc, System.TimeZoneInfo.Local.GetUtcOffset(utc), "REQ-9: the offset of July, as .NET knows it");
        foreach (int year in new[] { 1950, 1980, 2026 })
        {
            foreach (int month in new[] { 1, 7, 12 })
            {
                ExpectEqual(Local(year, month, 1, 12).ToString(), EngineText(year, month), $"REQ-9: C# and the engine agree on the offset of {year}-{month:D2}");
            }
        }
    }

    // The engine reads the time zone from the system, C# from .NET.
    private static string EngineText(int year, int month)
    {
        var expression = new Expression();
        expression.Parse(expression: $"DateTime({year}, {month}, 1, 12, 0, 0).to_text()");
        return expression.Execute().AsString();
    }

    private void TestChange()
    {
        var date = Local(2026, 12, 24, 18, 30, 0);
        date.Hour = 20;
        ExpectEqual(date, Local(2026, 12, 24, 20, 30, 0), "REQ-32: the hour");
        date.Day = 26;
        date.Minute = 45;
        date.Second = 12;
        date.Millisecond = 500;
        date.Microsecond = 7;
        ExpectEqual((date.Day, date.Hour, date.Minute, date.Second, date.Millisecond, date.Microsecond), (26L, 20L, 45L, 12L, 500L, 7L), "REQ-32: every small part");
        date = Local(2026, 1, 31, 18, 30, 0);
        date.Month = 2;
        ExpectEqual(date, Local(2026, 2, 28, 18, 30, 0), "REQ-32: 31 January with month 2");
        date = Local(2028, 2, 29, 18, 30, 0);
        date.Year = 2027;
        ExpectEqual(date, Local(2027, 2, 28, 18, 30, 0), "REQ-32: 29 February in another year");

        var april = Local(2026, 4, 1, 18, 30, 0);
        ExpectError(() => { var changed = april; changed.Month = 13; return changed; }, april, "REQ-33: month 13");
        ExpectError(() => { var changed = april; changed.Minute = 90; return changed; }, april, "REQ-33: minute 90");
        ExpectError(() => { var changed = april; changed.Day = 31; return changed; }, april, "REQ-33: 31 April");

        date = Local(2026, 12, 24, 18, 30, 0);
        date.ChangeDate(year: 2027, month: 3, day: 31);
        ExpectEqual(date, Local(2027, 3, 31, 18, 30, 0), "REQ-34: the whole day in one step");
        date = Event();
        date.ChangeDate(year: 2027, month: 3, day: 31, offsetMinutes: Godot.DateTime.Utc);
        ExpectEqual(date.ToString(offsetMinutes: Godot.DateTime.Utc), "2027-03-31T17:30:00Z", "REQ-34: in UTC");
        date = new Godot.DateTime();
        date.ChangeDate(year: 2027, month: 3, day: 31);
        ExpectEqual(date, Local(2027, 3, 31), "REQ-34: an empty date gets 00:00");
        ExpectError(() => { var changed = Event(); changed.ChangeDate(year: 2027, month: 2, day: 30); return changed; }, Event(), "REQ-34: 30 February changes nothing");
    }

    private void TestText()
    {
        ExpectEqual(Event().ToString(offsetMinutes: 60), "2026-12-24T18:30:00+01:00", "REQ-11: the fixed text");
        ExpectEqual(Event().ToString(offsetMinutes: Godot.DateTime.Utc), "2026-12-24T17:30:00Z", "REQ-11: in UTC");
        ExpectEqual($"{Event()}", Event().ToString(), "REQ-11: print shows the same");
        ExpectEqual(Godot.DateTime.FromUnixMicroseconds(unixMicroseconds: EventUsec + 2400).ToString(offsetMinutes: Godot.DateTime.Utc), "2026-12-24T17:30:00.002400Z", "REQ-11: fractions");
        ExpectError(() => Event().ToString(offsetMinutes: 1), Event().ToString(), "REQ-11: no zone has 1 minute");
        foreach (string text in new[] { "2026-12-24T18:30:00+01:00", "2026-12-24T17:30:00Z" })
        {
            ExpectEqual(Godot.DateTime.Parse(text: text), Event(), $"REQ-12: \"{text}\"");
        }
        ExpectEqual(Godot.DateTime.Parse(text: "2026-12-24T18:30", offsetMinutes: 60), Event(), "REQ-12: no offset, given by offsetMinutes");
        ExpectEqual(Godot.DateTime.Parse(text: "2026-12-24 18:30:00.5"), Local(2026, 12, 24, 18, 30, 0) + Godot.TimeSpan.FromMilliseconds(milliseconds: 500), "REQ-12: local time with a space");
        ExpectEqual(Godot.DateTime.Parse(text: "2026-12-24"), Local(2026, 12, 24), "REQ-12: a day");
        ExpectEqual(Godot.DateTime.Parse(text: ""), new Godot.DateTime(), "REQ-12: an empty text, no error");
        foreach (string text in new[] { "24.12.2026", "2026-02-30" })
        {
            ExpectError(() => Godot.DateTime.Parse(text: text), new Godot.DateTime(), $"REQ-12: \"{text}\"");
        }
    }

    private void TestFormat()
    {
        var date = Godot.DateTime.FromUnixMicroseconds(unixMicroseconds: EventUsec + 500000);
        var formats = new Dictionary<string, string>
        {
            ["dddd, d MMMM yyyy, HH:mm"] = "Thursday, 24 December 2026, 18:30",
            ["MMMM d, h:mm tt"] = "December 24, 6:30 PM",
            ["yy MMM MM M ddd dd"] = "26 Dec 12 12 Thu 24",
            ["H hh h mm m ss s"] = "18 06 6 30 30 00 0",
            ["f ffffff zzz"] = "5 500000 +01:00",
            ["HH 'Uhr'"] = "18 Uhr",
            ["HH \\U\\h\\r"] = "18 Uhr",
        };
        foreach (var (format, expected) in formats)
        {
            ExpectEqual(date.ToString(format: format, offsetMinutes: 60), expected, $"REQ-13: \"{format}\"");
        }
        ExpectError(() => date.ToString(format: "HH:xx"), date.ToString(), "REQ-13: an unknown letter");
        ExpectError(() => date.ToString(format: "HH:mm", offsetMinutes: 1), date.ToString(), "REQ-13: no zone has 1 minute");

        var translation = new Translation();
        translation.Locale = "de";
        translation.AddMessage(srcMessage: "Thursday", xlatedMessage: "Donnerstag");
        translation.AddMessage(srcMessage: "December", xlatedMessage: "Dezember");
        string locale = TranslationServer.GetLocale();
        TranslationServer.AddTranslation(translation: translation);
        TranslationServer.SetLocale(locale: "de");
        ExpectEqual(date.ToString(format: "dddd, d MMMM", offsetMinutes: Godot.DateTime.Utc), "Donnerstag, 24 Dezember", "REQ-14: names in the language of the game");
        TranslationServer.SetLocale(locale: locale);
        TranslationServer.RemoveTranslation(translation: translation);
    }

    private void TestLimits()
    {
        ExpectError(() => new Godot.DateTime(year: 2026, month: 2, day: 30), new Godot.DateTime(), "REQ-16: 30 February");
        ExpectError(() => Local(2026, 2, 1, 25, 0, 0), new Godot.DateTime(), "REQ-16: hour 25");
        ExpectError(() => Godot.DateTime.FromParts(year: 2026, month: 2, day: 30), new Godot.DateTime(), "REQ-16: FromParts");

        var latest = Godot.DateTime.Parse(text: "9999-12-31T23:59:59.999999Z");
        var earliest = Godot.DateTime.Parse(text: "0001-01-01T00:00:00Z");
        ExpectError(() => latest + Days(1), latest, "REQ-17: too late stays at the latest date");
        ExpectError(() => earliest - Days(1), earliest, "REQ-17: too early stays at the earliest date");
        ExpectError(() => Godot.DateTime.FromUnixTime(unixTime: 1e20), latest, "REQ-17: FromUnixTime");
        ExpectError(() => Godot.DateTime.FromUnixMicroseconds(unixMicroseconds: long.MaxValue), latest, "REQ-17: FromUnixMicroseconds");
        ExpectError(() => Godot.DateTime.FromUnixTime(unixTime: double.NaN), new Godot.DateTime(), "REQ-17: NaN gives an empty date");

        var today = Godot.DateTime.Now().StartOfDay();
        ExpectEqual(Godot.DateTime.Now().StartOfDay(), today, "REQ-19: already here today");
        var yesterday = Godot.DateTime.Now();
        yesterday.SubtractDays(days: 1);
        Expect(yesterday.StartOfDay() < today, "REQ-19: yesterday was another day");
        Expect(new Godot.DateTime().StartOfDay() < today, "REQ-19: a first visit counts");
        ExpectEqual(Event().StartOfDay(offsetMinutes: Godot.DateTime.Utc).ToString(offsetMinutes: Godot.DateTime.Utc), "2026-12-24T00:00:00Z", "REQ-19: StartOfDay in UTC");
        ExpectError(() => Event().StartOfDay(offsetMinutes: 1), new Godot.DateTime(), "REQ-19: no zone has 1 minute");

        ExpectEqual(Event().UnixTime, (double)EventUnix, "REQ-20: UnixTime");
        ExpectEqual(Event().UnixMicroseconds, EventUsec, "REQ-20: UnixMicroseconds");
        ExpectEqual(Godot.DateTime.FromUnixMicroseconds(unixMicroseconds: EventUsec), Event(), "REQ-20: FromUnixMicroseconds");
        string text = Time.GetDatetimeStringFromUnixTime(unixTimeVal: EventUnix);
        ExpectEqual(Godot.DateTime.Parse(text: text, offsetMinutes: Godot.DateTime.Utc), Event(), "REQ-20: a text of Time");
    }

    private void TestNet()
    {
        System.DateTime netDate = Event();
        ExpectEqual(netDate, new System.DateTime(2026, 12, 24, 17, 30, 0, System.DateTimeKind.Utc), "REQ-20: to .NET");
        ExpectEqual(netDate.Kind, System.DateTimeKind.Utc, "REQ-20: to .NET it is UTC");
        Godot.DateTime godotDate = netDate;
        ExpectEqual(godotDate, Event(), "REQ-20: from .NET, UTC");
        godotDate = netDate.ToLocalTime();
        ExpectEqual(godotDate, Event(), "REQ-20: from .NET, local");
        godotDate = default(System.DateTime);
        Expect(godotDate.IsEmpty(), "REQ-20: default of .NET is empty");
        netDate = new Godot.DateTime();
        ExpectEqual(netDate, default(System.DateTime), "REQ-20: an empty date is default of .NET");
    }

    private void TestSave()
    {
        ExpectEqual(StartsAt, Event(), "REQ-18: the date of this scene");
        Expect(Birthday.IsEmpty(), "REQ-18: the empty date of this scene");
        var saved = GD.Load<Resource>(path: "res://resources/saved_event.tres");
        ExpectEqual(saved.Get(property: "starts_at").AsDateTime(), Event(), "REQ-18: the saved event");
        Expect(saved.Get(property: "birthday").AsDateTime().IsEmpty(), "REQ-18: its empty date");
        var picker = GD.Load<PackedScene>(path: "res://scenes/saved_event.tscn").Instantiate<DateTimePicker>();
        ExpectEqual(picker.Value, Event(), "REQ-18: the saved scene");
        picker.Free();
        foreach (string path in new[] { "user://saved_event.tres", "user://saved_event.res" })
        {
            ExpectEqual(ResourceSaver.Save(resource: saved, path: path), Error.Ok, $"REQ-18, REQ-31: save {path}");
            var loaded = ResourceLoader.Load<Resource>(path: path, typeHint: "", cacheMode: ResourceLoader.CacheMode.Ignore);
            ExpectEqual(loaded.Get(property: "starts_at").AsDateTime(), Event(), $"REQ-18: the same moment after loading {path}");
            Expect(loaded.Get(property: "birthday").AsDateTime().IsEmpty(), $"REQ-18: still empty after loading {path}");
            if (path.EndsWith(".tres"))
            {
                Expect(FileAccess.GetFileAsString(path: path).Contains("DateTime(\"2026-12-24T17:30:00Z\")"), "REQ-18: stored in UTC, the same in every time zone");
            }
            DirAccess.RemoveAbsolute(path: path);
        }
        ExpectEqual(GD.BytesToVar(GD.VarToBytes(Event())).AsDateTime(), Event(), "REQ-18: bytes");
    }

    private void ExpectSharedProperties(Node node)
    {
        string type = node.GetClass();
        var defaults = new Dictionary<string, Variant>
        {
            ["value"] = new Godot.DateTime(),
            ["min_value"] = new Godot.DateTime(),
            ["max_value"] = new Godot.DateTime(),
            ["offset_minutes"] = Godot.DateTime.LocalTime,
            ["first_weekday"] = (long)Time.Weekday.Monday,
            ["twelve_hour_clock"] = false,
            ["date_visible"] = true,
            ["time_visible"] = true,
            ["seconds_visible"] = false,
            ["now_button_visible"] = true,
            ["clear_button_visible"] = false,
        };
        foreach (var (property, expected) in defaults)
        {
            ExpectEqual(node.Get(property: property).ToString(), expected.ToString(), $"{type}: {property}");
        }
        node.Set(property: "max_value", value: Event());
        node.Set(property: "value", value: Event() + Days(1));
        ExpectEqual(node.Get(property: "value").AsDateTime(), Event(), $"{type}: a value above the latest");
        node.Set(property: "max_value", value: new Godot.DateTime());
        node.Set(property: "value", value: Event());
    }

    // One click of the player on the Now button.
    private static void PressNow(DateTimePicker picker)
    {
        var now = (Button)picker.FindChildren(pattern: "Now", type: "Button", recursive: true, owned: false)[0];
        now.EmitSignal(signal: BaseButton.SignalName.Pressed);
    }

    private async Task TestPicker()
    {
        var picker = new DateTimePicker();
        AddChild(node: picker);
        var changes = new List<Godot.DateTime>();
        picker.ValueChanged += (value) => changes.Add(value);
        ExpectSharedProperties(picker);
        ExpectEqual(picker.Editable, true, "DateTimePicker: Editable");
        ExpectEqual(changes.Count, 0, "REQ-26: nothing for changes by the script");
        picker.Value = Local(2000, 1, 1);  // Another year, so Now is always a change.
        PressNow(picker);
        ExpectEqual(changes.Count, 1, "REQ-26: a change by the player comes once");
        ExpectEqual(changes[^1], picker.Value, "REQ-26: the change holds the new date");
        picker.FocusFirstField();
        Expect(picker.IsAncestorOf(node: GetViewport().GuiGetFocusOwner()), "FocusFirstField");
        ExpectEqual(picker.GetThemeConstant(name: "buttons_height"), 32, "theme constant buttons_height");
        picker.QueueFree();
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
    }

    private async Task TestButton()
    {
        var button = new DateTimePickerButton();
        AddChild(node: button);
        var changes = new List<Godot.DateTime>();
        var closed = new List<Godot.DateTime>();
        button.ValueChanged += (value) => changes.Add(value);
        button.PopupClosed += () => closed.Add(button.Value);
        ExpectEqual(button.PlaceholderText, "Pick a date", "DateTimePickerButton: PlaceholderText");
        ExpectEqual(button.TextFormat, "", "DateTimePickerButton: TextFormat");
        ExpectSharedProperties(button);
        button.OffsetMinutes = Godot.DateTime.Utc;
        button.TextFormat = "d MMM, HH:mm";
        ExpectEqual(button.Text, "24 Dec, 17:30", "DateTimePickerButton: Text");
        ExpectEqual(changes.Count, 0, "REQ-26: the button reports nothing for changes by the script");
        button.GetPopup().Popup();
        PressNow(button.GetPicker());
        Godot.DateTime picked = button.GetPicker().Value;
        button.GetPopup().Hide();
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        ExpectEqual(string.Join(", ", changes), picked.ToString(), "REQ-26: the button reports a change by the player");
        ExpectEqual(string.Join(", ", closed), picked.ToString(), "DateTimePickerButton: PopupClosed comes once");
        button.QueueFree();
    }

    private async Task TestDialog()
    {
        var dialog = new DateTimeDialog();
        AddChild(node: dialog);
        var selected = new List<Godot.DateTime>();
        dialog.ValueSelected += (value) => selected.Add(value);
        ExpectEqual(dialog.Title, "Pick a Date and Time", "DateTimeDialog: Title");
        ExpectSharedProperties(dialog);
        var nextDay = Event() + Days(1);
        dialog.PopupCentered();
        dialog.GetPicker().Value = nextDay;
        ExpectEqual(dialog.Value, Event(), "REQ-26: Value keeps the old date until OK");
        dialog.GetCancelButton().EmitSignal(signal: BaseButton.SignalName.Pressed);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        ExpectEqual(selected.Count, 0, "REQ-26: Cancel reports nothing");
        ExpectEqual(dialog.GetPicker().Value, Event(), "REQ-26: Cancel brings the calendar back");
        dialog.PopupCentered();
        dialog.GetPicker().Value = nextDay;
        dialog.GetOkButton().EmitSignal(signal: BaseButton.SignalName.Pressed);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        ExpectEqual(string.Join(", ", selected), nextDay.ToString(), "REQ-26: OK reports the date once");
        ExpectEqual(dialog.Value, nextDay, "REQ-26: Value after OK");
        Expect(!dialog.Visible, "REQ-26: OK closes the dialog");
        dialog.QueueFree();
    }

    // For the table of CONCEPT #995: 10,000 local texts of ToString(format) and of Time.
    private static void Measure()
    {
        var date = Event();
        ulong start = Time.GetTicksUsec();
        for (int i = 0; i < 10000; i++)
        {
            date.ToString(format: "yyyy-MM-dd'T'HH:mm:ss");
        }
        ulong formatUsec = Time.GetTicksUsec() - start;
        start = Time.GetTicksUsec();
        for (int i = 0; i < 10000; i++)
        {
            Time.GetDatetimeStringFromUnixTime(unixTimeVal: EventUnix);
        }
        ulong timeUsec = Time.GetTicksUsec() - start;
        GD.Print($"MEASURE C#, 10000 calls: ToString(format) {formatUsec} us, Time.GetDatetimeStringFromUnixTime() {timeUsec} us");
    }
}
