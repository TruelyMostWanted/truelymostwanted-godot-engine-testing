using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using Stopwatch = Godot.Stopwatch;  // REQ-17: System.Diagnostics has a Stopwatch too.

namespace TruelyInteractive.MeasuringCode;

/// <summary>
/// Checks of Stopwatch, one or more lines per requirement of #1026, and its cost next to subtracting ticks by hand (REQ-21).
/// Same tests as scripts/gd/Test.gd. Only here: REQ-17, both classes named Stopwatch in one file.
/// Not here: REQ-2 and 15 (unit tests of the engine), REQ-12, 19 and 20 (playtest), REQ-22 (example).
/// </summary>
public partial class Test : FeatureTest
{
    private const int Rounds = 100000;
    private const int Runs = 5;
    private const double MaxFactor = 3.0;

    private readonly ErrorCounter _errors = new ErrorCounter();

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
        TestMeasure();
        TestIntervals();
        TestResetAndRestart();
        TestResult();
        TestPrint();
        await TestPauseAndSlowMotion();
        TestCallTooMany();
        TestReadOnly();
        TestApi();
        TestNextToNet();
        TestCost();
        ExpectEqual(_errors.Count, 0, "REQ-13: no error in the console");
        OS.RemoveLogger(_errors);
    }

    // Busy waiting: a sleep of the system can end too early or much too late.
    private static void LetPass(ulong microseconds)
    {
        ulong begin = Time.GetTicksUsec();
        while (Time.GetTicksUsec() - begin < microseconds)
        {
        }
    }

    private static Godot.TimeSpan Since(ulong begin)
        => Godot.TimeSpan.FromMicroseconds((long)(Time.GetTicksUsec() - begin));

    private void TestMeasure()
    {
        var stopwatch = new Stopwatch();
        stopwatch.Start();
        LetPass(2000);
        stopwatch.Stop();
        Godot.TimeSpan measured = stopwatch.Elapsed;
        Expect(measured >= Godot.TimeSpan.FromMilliseconds(2), "REQ-1: start, stop and read at least 2 ms");
        LetPass(1000);
        ExpectEqual(stopwatch.Elapsed, measured, "REQ-1: a stopped stopwatch keeps its time");

        stopwatch = Stopwatch.StartNew();
        Expect(stopwatch.IsRunning(), "REQ-7: StartNew() runs at once");
        Godot.TimeSpan first = stopwatch.Elapsed;
        LetPass(1000);
        Godot.TimeSpan second = stopwatch.Elapsed;
        Expect(second >= first + Godot.TimeSpan.FromMilliseconds(1), "REQ-3: the time goes on while it runs");
        Expect(stopwatch.IsRunning(), "REQ-3: reading does not stop it");
        bool wentBack = false;
        for (int i = 0; i < 1000; i++)
        {
            first = second;
            second = stopwatch.Elapsed;
            wentBack = wentBack || second < first;
        }
        Expect(!wentBack, "REQ-3: the time never goes back");
    }

    private void TestIntervals()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        LetPass(2000);
        stopwatch.Stop();
        Godot.TimeSpan first = stopwatch.Elapsed;
        LetPass(20000);
        ulong begin = Time.GetTicksUsec();
        stopwatch.Start();
        LetPass(3000);
        stopwatch.Stop();
        Godot.TimeSpan second = Since(begin);
        Expect(stopwatch.Elapsed >= first + Godot.TimeSpan.FromMilliseconds(3), "REQ-4: two intervals add up");
        Expect(stopwatch.Elapsed <= first + second, "REQ-4: the time between them does not count");
    }

    private void TestResetAndRestart()
    {
        var stopwatch = new Stopwatch();
        Expect(!stopwatch.IsRunning(), "REQ-8: a new one does not run");
        stopwatch.Start();
        Expect(stopwatch.IsRunning(), "REQ-8: it runs after Start()");
        stopwatch.Stop();
        Expect(!stopwatch.IsRunning(), "REQ-8: it does not run after Stop()");

        stopwatch.Start();
        LetPass(1000);
        stopwatch.Reset();
        Expect(!stopwatch.IsRunning(), "REQ-5: Reset() stops");
        ExpectEqual(stopwatch.Elapsed, new Godot.TimeSpan(), "REQ-5: Reset() sets the time to zero");

        stopwatch.Start();
        LetPass(20000);
        ulong begin = Time.GetTicksUsec();
        stopwatch.Restart();
        Expect(stopwatch.IsRunning(), "REQ-6: Restart() runs on");
        stopwatch.Stop();
        Expect(stopwatch.Elapsed <= Since(begin), "REQ-6: Restart() begins at zero");
        stopwatch.Restart();
        Expect(stopwatch.IsRunning(), "REQ-6: Restart() starts a stopped one");
    }

    private void TestResult()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        LetPass(2000);
        stopwatch.Stop();
        Godot.TimeSpan elapsed = stopwatch.Elapsed;
        ExpectEqual(elapsed.TotalMilliseconds, elapsed.TotalMicroseconds / 1000.0, "REQ-9: as milliseconds");
        ExpectEqual(elapsed.TotalSeconds, elapsed.TotalMicroseconds / 1000000.0, "REQ-9: as seconds");
        Expect(elapsed > Godot.TimeSpan.FromMilliseconds(1), "REQ-9: compare with a duration");
        ExpectEqual(elapsed.ToString("ss.fff"), $"{elapsed.Seconds:00}.{elapsed.Milliseconds:000}", "REQ-9: in my own format");
    }

    private void TestPrint()
    {
        var stopwatch = new Stopwatch();
        ExpectEqual(stopwatch.ToString(), "00:00:00", "REQ-10: the text before the first start");
        stopwatch.Start();
        LetPass(1000);
        stopwatch.Stop();
        ExpectEqual(stopwatch.ToString(), stopwatch.Elapsed.ToString(), "REQ-10: the text is the measured time");
    }

    private async Task TestPauseAndSlowMotion()
    {
        GetTree().Paused = true;
        Engine.TimeScale = 0.1;
        Stopwatch stopwatch = Stopwatch.StartNew();
        ulong begin = Time.GetTicksUsec();
        // This timer runs in the pause and in real time.
        SceneTreeTimer timer = GetTree().CreateTimer(timeSec: 0.05, processAlways: true, processInPhysics: false, ignoreTimeScale: true);
        await ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
        Godot.TimeSpan real = Since(begin);
        stopwatch.Stop();
        GetTree().Paused = false;
        Engine.TimeScale = 1.0;
        Expect(real > new Godot.TimeSpan(), "REQ-11: time passed in the pause");
        Expect(stopwatch.Elapsed >= real, "REQ-11: it runs on in the pause and in slow motion");
    }

    private void TestCallTooMany()
    {
        var stopwatch = new Stopwatch();
        ExpectEqual(stopwatch.Elapsed, new Godot.TimeSpan(), "REQ-13: zero before the first start");
        stopwatch.Stop();
        ExpectEqual(stopwatch.Elapsed, new Godot.TimeSpan(), "REQ-13: Stop() without Start()");
        stopwatch.Start();
        LetPass(1000);
        stopwatch.Start();
        Expect(stopwatch.Elapsed >= Godot.TimeSpan.FromMilliseconds(1), "REQ-13: a second Start() does not begin anew");
        stopwatch.Stop();
        Godot.TimeSpan measured = stopwatch.Elapsed;
        stopwatch.Stop();
        ExpectEqual(stopwatch.Elapsed, measured, "REQ-13: a second Stop() changes nothing");
    }

    private void TestReadOnly()
    {
        // "stopwatch.Elapsed.Hours = 4" does not compile either: Elapsed gives a copy (CS1612).
        Expect(!typeof(Stopwatch).GetProperty(nameof(Stopwatch.Elapsed)).CanWrite, "REQ-14: Elapsed has no setter");

        var stopwatch = new Stopwatch();
        Godot.TimeSpan copy = stopwatch.Elapsed;
        copy.Hours = 4;
        ExpectEqual(stopwatch.Elapsed, new Godot.TimeSpan(), "REQ-14: changing a copy does not change the stopwatch");
    }

    private void TestApi()
    {
        var names = ClassDB.ClassGetMethodList("Stopwatch", noInheritance: true).Select(method => (string)method["name"]);
        ExpectEqual(string.Join(", ", names.OrderBy(name => name, System.StringComparer.Ordinal)), "get_elapsed, is_running, reset, restart, start, start_new, stop", "REQ-16: the same steps in GDScript and C#");
        Expect(ClassDB.CanInstantiate("Stopwatch"), $"REQ-18: it exists on {OS.GetName()}");
    }

    private void TestNextToNet()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        System.Diagnostics.Stopwatch netStopwatch = System.Diagnostics.Stopwatch.StartNew();
        LetPass(1000);
        netStopwatch.Stop();
        stopwatch.Stop();
        Expect(stopwatch.Elapsed > new Godot.TimeSpan() && netStopwatch.ElapsedTicks > 0, "REQ-17: both classes named Stopwatch measure in one file");
        Expect(typeof(Stopwatch) == typeof(Godot.Stopwatch) && typeof(Process).Namespace == "System.Diagnostics", "REQ-17: the short name is the one of Godot, the rest of System.Diagnostics stays usable");
    }

    private void TestCost()
    {
        // Baseline first: two calls of Time.GetTicksUsec() and a subtraction.
        ulong byHand = Best(RunByHand);
        ulong measured = Best(RunStopwatch);
        double factor = (double)measured / byHand;
        GD.Print($"  REQ-21, C#, {Rounds} rounds, best of {Runs} runs");
        GD.Print("  Expected | Measured");
        GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"  {byHand} us (ticks by hand, the same within the noise) | {measured} us (Start() and Stop()), factor {factor:F2}"));
        Expect(factor <= MaxFactor, $"REQ-21: costs at most {MaxFactor} times as much as by hand");
    }

    private static ulong Best(System.Func<ulong> run)
        => Enumerable.Range(0, Runs).Select(_ => run()).Min();

    private static ulong RunByHand()
    {
        ulong sum = 0;
        ulong begin = Time.GetTicksUsec();
        for (int i = 0; i < Rounds; i++)
        {
            ulong start = Time.GetTicksUsec();
            sum += Time.GetTicksUsec() - start;
        }
        return Time.GetTicksUsec() - begin;
    }

    private static ulong RunStopwatch()
    {
        var stopwatch = new Stopwatch();
        ulong begin = Time.GetTicksUsec();
        for (int i = 0; i < Rounds; i++)
        {
            stopwatch.Start();
            stopwatch.Stop();
        }
        return Time.GetTicksUsec() - begin;
    }
}
