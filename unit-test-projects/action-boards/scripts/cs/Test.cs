using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ActionBoards;

/// <summary>
/// Full API test of Action Boards: CallablePad with NamedCalls and the CallableServer. Same tests as scripts/gd/Test.gd.
/// MIDI comes as an InputEventMidi, so no device is needed. The editor (REQ-15 to 17) is in the unit tests of the engine.
/// Every check registers its own functions and removes them at its end.
/// Expected in the console: 3 warnings of TestFailingCalls(), TestMissingFunction() and TestFreedObject(),
/// 4 errors of TestFailingCalls() and TestWrongValues().
/// </summary>
public partial class Test : FeatureTest
{
    private const string NextWave = "res://resources/next_wave.tres";

    private readonly List<string> _log = new();

    /// <summary>Collects the messages of the errors and warnings, from any thread.</summary>
    private partial class ErrorCatcher : Logger
    {
        public List<string> Messages { get; } = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (Messages)
            {
                Messages.Add(string.IsNullOrEmpty(rationale) ? code : rationale); // An error without a condition has its text in `code`.
            }
        }
    }

    protected override async Task RunTests()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        TestProperties();
        TestPress();
        TestSharedFile();
        TestValuesAndOrder();
        TestFailingCalls();
        TestSource();
        TestMissingFunction();
        TestFreedObject();
        TestWrongValues();
        TestOnAndOff();
        TestGroup();
        TestLitAtTheStart();
        TestSwitchByScript();
        TestFinger();
        TestKeyAndGamepad();
        TestMidi();
        TestPadConfig();
        TestThread();
    }

    // The functions of the game. They write down what they were called with.

    private void Say(string text)
    {
        _log.Add(text);
    }

    private void HealAll()
    {
        _log.Add("heal");
    }

    private void StartWave(int enemies)
    {
        _log.Add($"wave {enemies}");
    }

    private void StartWaveFrom(int enemies, GodotObject source)
    {
        var pad = (Pad)source;
        _log.Add($"wave {enemies} from {pad.Name}, strength {Mathf.RoundToInt(pad.GetPressVelocity() * 127.0f)}");
    }

    private void WriteThread()
    {
        _log.Add(OS.GetThreadCallerId() == OS.GetMainThreadId() ? "main" : "other");
    }

    private void RegisterSay(string name = "check/say")
    {
        CallableServer.RegisterCallable(name, Callable.From<string>(Say));
    }

    /// <summary>What the functions wrote down since the last call.</summary>
    private string TakeLog()
    {
        string taken = string.Join(", ", _log);
        _log.Clear();
        return taken;
    }

    private static NamedCall MakeCall(string callName, params Variant[] arguments)
    {
        return new NamedCall { CallName = callName, Arguments = new Godot.Collections.Array(arguments) };
    }

    private static NamedCalls MakeCalls(params NamedCall[] list)
    {
        return new NamedCalls { Calls = new Godot.Collections.Array<NamedCall>(list) };
    }

    /// <summary>A file with one call that writes down the text.</summary>
    private static NamedCalls Saying(string text)
    {
        return MakeCalls(MakeCall("check/say", text));
    }

    /// <summary>Adds the pad at 0, 100 x 100 pixels.</summary>
    private CallablePad AddPad(NamedCalls calls, NamedCalls callsWhenOff = null, bool toggle = false)
    {
        var pad = new CallablePad { Size = new Vector2(100.0f, 100.0f), Calls = calls, CallsWhenOff = callsWhenOff, ToggleMode = toggle };
        AddChild(pad);
        return pad;
    }

    private void SendMidi(int pitch, int velocity = 127)
    {
        GetViewport().PushInput(new InputEventMidi { Message = MidiMessage.NoteOn, Pitch = pitch, Velocity = velocity });
    }

    private void SendKey(Key key, bool pressed = true)
    {
        GetViewport().PushInput(new InputEventKey { PhysicalKeycode = key, Pressed = pressed });
    }

    private void SendJoypad(JoyButton button, bool pressed = true)
    {
        GetViewport().PushInput(new InputEventJoypadButton { ButtonIndex = button, Pressed = pressed });
    }

    private void SendTouch(bool pressed)
    {
        GetViewport().PushInput(new InputEventScreenTouch { Position = new Vector2(50.0f, 50.0f), Pressed = pressed });
    }

    /// <summary>A shortcut with the key K and the gamepad button X.</summary>
    private static Shortcut MakeShortcut()
    {
        return new Shortcut { Events = [new InputEventKey { PhysicalKeycode = Key.K }, new InputEventJoypadButton { ButtonIndex = JoyButton.X }] };
    }

    private void TestProperties()
    {
        var pad = new CallablePad();
        Expect((object)pad is Pad, "REQ-21: a CallablePad is a pad");
        ExpectEqual(pad.Calls, null, "REQ-21: Calls defaults to null");
        ExpectEqual(pad.CallsWhenOff, null, "REQ-21: CallsWhenOff defaults to null");
        var on = new NamedCalls();
        var off = new NamedCalls();
        pad.Calls = on;
        pad.CallsWhenOff = off;
        ExpectEqual(pad.Calls, on, "REQ-21: Calls keeps its file");
        ExpectEqual(pad.CallsWhenOff, off, "REQ-21: CallsWhenOff keeps its file");
        pad.Free();
    }

    private void TestPress()
    {
        RegisterSay();
        CallablePad pad = AddPad(Saying("wave"));
        pad.Press();
        ExpectEqual(TakeLog(), "wave", "REQ-1: a press calls the function");
        pad.Press();
        ExpectEqual(TakeLog(), "wave", "REQ-1: every press calls it again");
        pad.Calls = null;
        pad.Press();
        pad.Calls = new NamedCalls();
        pad.Press();
        ExpectEqual(TakeLog(), "", "REQ-1: without calls nothing is called");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestSharedFile()
    {
        CallableServer.RegisterCallable("arena/heal_all", Callable.From(HealAll));
        CallableServer.RegisterCallable("arena/start_wave", Callable.From<int>(StartWave));
        RegisterSay();
        var file = (NamedCalls)GD.Load<NamedCalls>(NextWave).Duplicate();
        CallablePad first = AddPad(file);
        CallablePad second = AddPad(file);
        var button = new CallableButton { Calls = file };
        AddChild(button);
        first.Press();
        ExpectEqual(TakeLog(), "heal, wave 2", "REQ-2: a pad runs the calls of a file");
        second.Press();
        button.Press();
        ExpectEqual(TakeLog(), "heal, wave 2, heal, wave 2", "REQ-2: a second pad and a button share the file");
        file.Calls = [MakeCall("check/say", "storm")];
        first.Press();
        second.Press();
        ExpectEqual(TakeLog(), "storm, storm", "REQ-2: a change of the file counts for every pad from the next press on");
        first.Free();
        second.Free();
        button.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestValuesAndOrder()
    {
        RegisterSay();
        CallableServer.RegisterCallable("arena/start_wave", Callable.From<int>(StartWave));
        CallablePad pad = AddPad(MakeCalls(MakeCall("arena/start_wave", 2), MakeCall("check/say", "b"), MakeCall("arena/start_wave", 7), MakeCall("check/say", "a")));
        pad.Press();
        const string expected = "wave 2, b, wave 7, a";
        string actual = TakeLog();
        ExpectEqual(actual, expected, "REQ-3: every call has its own values");
        ExpectEqual(actual, expected, "REQ-4: the calls run in their order");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestFailingCalls()
    {
        RegisterSay();
        CallablePad pad = AddPad(MakeCalls(MakeCall("check/say", "a"), MakeCall("check/nobody"), null, MakeCall(""), MakeCall("check/say", "b")));
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        OS.RemoveLogger(catcher);
        ExpectEqual(TakeLog(), "a, b", "REQ-4: a call that fails does not stop the others");
        ExpectEqual(catcher.Messages.Count, 2, "REQ-4: a message for the missing function and one for the missing name, none for an empty entry");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestSource()
    {
        CallableServer.RegisterCallable("arena/start_wave", Callable.From<int, GodotObject>(StartWaveFrom));
        NamedCall wave = MakeCall("arena/start_wave", 2);
        wave.AppendSource = true;
        CallablePad pad = AddPad(MakeCalls(wave));
        pad.Name = "NextWave";
        pad.MidiNote = 36;
        SendMidi(36, 64);
        ExpectEqual(TakeLog(), "wave 2 from NextWave, strength 64", "REQ-5: the function gets the pad and how hard it was hit");
        pad.Press();
        ExpectEqual(TakeLog(), "wave 2 from NextWave, strength 127", "REQ-5: Press() has full strength");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestMissingFunction()
    {
        RegisterSay();
        CallablePad pad = AddPad(MakeCalls(MakeCall("check/later", "later"), MakeCall("check/say", "next")));
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        pad.Press();
        OS.RemoveLogger(catcher);
        Expect(catcher.Messages.Count == 1 && catcher.Messages[0].Contains("\"check/later\""), "REQ-6: one warning with the name for two presses");
        ExpectEqual(TakeLog(), "next, next", "REQ-6: the other calls still run");
        RegisterSay("check/later");
        pad.Press();
        ExpectEqual(TakeLog(), "later, next", "REQ-7: the pad works as soon as the function is there");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestFreedObject()
    {
        RegisterSay();
        var arena = new Node();
        CallableServer.RegisterCallable("check/arena", new Callable(arena, "is_inside_tree"));
        CallablePad pad = AddPad(MakeCalls(MakeCall("check/arena"), MakeCall("check/say", "next")));
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        ExpectEqual(catcher.Messages.Count, 0, "REQ-6: no message while the object lives");
        arena.Free();
        pad.Press();
        pad.Press();
        OS.RemoveLogger(catcher);
        Expect(catcher.Messages.Count == 1 && catcher.Messages[0].Contains("\"check/arena\""), "REQ-6: one warning with the name when the object is gone");
        ExpectEqual(TakeLog(), "next, next, next", "REQ-6: the game goes on");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestWrongValues()
    {
        RegisterSay();
        var arena = new Node();
        CallableServer.RegisterCallable("check/priority", new Callable(arena, "set_process_priority"));
        CallablePad pad = AddPad(MakeCalls(MakeCall("check/priority"), MakeCall("check/priority", 1, 2), MakeCall("check/say", "next")));
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        ExpectEqual(catcher.Messages.Count, 2, "REQ-8: too few and too many values give an error each");
        Expect(catcher.Messages.Count == 2 && catcher.Messages[0].Contains("set_process_priority") && catcher.Messages[0].Contains("called with 0"), "REQ-8: the error has the function and the reason");
        Expect(catcher.Messages.Count == 2 && catcher.Messages[1].Contains("called with 2"), "REQ-8: the second error has its own reason");
        catcher.Messages.Clear();
        if (OS.IsDebugBuild()) // A release build converts the value without a check.
        {
            pad.Calls = MakeCalls(MakeCall("check/priority", "high"), MakeCall("check/say", "next"));
            pad.Press();
            Expect(catcher.Messages.Count == 1 && catcher.Messages[0].Contains("Cannot convert argument 1 from String to int"), "REQ-8: a value of the wrong type gives an error");
            ExpectEqual(TakeLog(), "next, next", "REQ-8: the other calls still run");
        }
        OS.RemoveLogger(catcher);
        TakeLog();
        pad.Free();
        arena.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestOnAndOff()
    {
        RegisterSay();
        CallablePad fog = AddPad(Saying("on"), Saying("off"), true);
        fog.Toggled += isOn => _log.Add(isOn ? "signal true" : "signal false");
        fog.Press();
        Expect(fog.ButtonPressed, "REQ-9: the pad stays lit while it is on");
        ExpectEqual(TakeLog(), "on, signal true", "REQ-9: on runs Calls, before the signal");
        fog.Press();
        Expect(!fog.ButtonPressed, "REQ-9: the second press turns the pad off");
        ExpectEqual(TakeLog(), "off, signal false", "REQ-9: off runs CallsWhenOff, before the signal");
        fog.CallsWhenOff = null;
        fog.Press();
        fog.Press();
        ExpectEqual(TakeLog(), "on, signal true, signal false", "REQ-9: without CallsWhenOff the pad goes off and calls nothing");
        fog.ToggleMode = false;
        fog.CallsWhenOff = Saying("off");
        fog.Press();
        ExpectEqual(TakeLog(), "on", "REQ-9: without ToggleMode only Calls run");
        fog.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestGroup()
    {
        RegisterSay();
        var weather = new ButtonGroup();
        CallablePad sun = AddPad(Saying("sun on"), Saying("sun off"), true);
        CallablePad rain = AddPad(Saying("rain on"), Saying("rain off"), true);
        sun.ButtonGroup = weather;
        rain.ButtonGroup = weather;
        sun.Press();
        TakeLog();
        rain.Press();
        ExpectEqual(TakeLog(), "sun off, rain on", "REQ-10: the old pad goes off first, then the new one on");
        Expect(rain.ButtonPressed && !sun.ButtonPressed, "REQ-10: only one is lit");
        rain.Press();
        rain.ButtonPressed = true;
        Expect(rain.ButtonPressed, "REQ-11: a lit pad stays lit when it is pressed again");
        ExpectEqual(TakeLog(), "", "REQ-11: it calls nothing");
        weather.AllowUnpress = true;
        rain.Press();
        ExpectEqual(TakeLog(), "rain off", "REQ-11: with AllowUnpress it goes off");
        sun.Free();
        rain.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestLitAtTheStart()
    {
        RegisterSay();
        var sun = new CallablePad { Calls = Saying("on"), CallsWhenOff = Saying("off"), ToggleMode = true, ButtonPressed = true };
        AddChild(sun);
        Expect(sun.ButtonPressed, "REQ-12: the pad is lit at the start");
        ExpectEqual(TakeLog(), "", "REQ-12: a pad that is lit at the start calls nothing");
        RemoveChild(sun);
        ExpectEqual(TakeLog(), "", "REQ-12: a pad that leaves the scene calls nothing");
        sun.Press();
        sun.Press();
        ExpectEqual(TakeLog(), "", "REQ-12: outside the scene a press calls nothing");
        AddChild(sun);
        sun.Press();
        ExpectEqual(TakeLog(), "off", "REQ-12: back in the scene it works");
        sun.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestSwitchByScript()
    {
        RegisterSay();
        CallablePad fog = AddPad(Saying("on"), Saying("off"), true);
        fog.Press();
        fog.ButtonPressed = false;
        fog.ButtonPressed = true;
        ExpectEqual(TakeLog(), "on, off, on", "REQ-13: Press() and ButtonPressed switch the pad with its calls");
        fog.SetPressedNoSignal(false);
        Expect(!fog.ButtonPressed, "REQ-13: SetPressedNoSignal() switches the pad");
        fog.SetPressedNoSignal(true);
        ExpectEqual(TakeLog(), "", "REQ-13: SetPressedNoSignal() calls nothing");
        fog.Press();
        ExpectEqual(TakeLog(), "off", "REQ-13: the next press goes on from there");
        fog.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestFinger()
    {
        RegisterSay();
        CallablePad pad = AddPad(Saying("wave"));
        SendTouch(true);
        ExpectEqual(TakeLog(), "wave", "REQ-14: a finger calls the function at once");
        SendTouch(false);
        ExpectEqual(TakeLog(), "", "REQ-14: letting go calls nothing");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestKeyAndGamepad()
    {
        RegisterSay();
        CallablePad pad = AddPad(Saying("wave"));
        pad.Shortcut = MakeShortcut();
        SendKey(Key.K);
        SendKey(Key.K, pressed: false);
        ExpectEqual(TakeLog(), "wave", "REQ-14: a key calls the function once");
        SendJoypad(JoyButton.X);
        SendJoypad(JoyButton.X, pressed: false);
        ExpectEqual(TakeLog(), "wave", "REQ-14: a gamepad button calls the function once");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestMidi()
    {
        RegisterSay();
        CallablePad pad = AddPad(Saying("wave"));
        pad.MidiNote = 36;
        SendMidi(36);
        ExpectEqual(TakeLog(), "wave", "REQ-14: a MIDI note calls the function");
        SendMidi(37);
        ExpectEqual(TakeLog(), "", "REQ-14: another note calls nothing");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestPadConfig()
    {
        RegisterSay();
        var config = new PadConfig { Color = Colors.Gold, Shortcut = MakeShortcut(), MidiNote = 39 };
        CallablePad pad = AddPad(Saying("wave"));
        pad.Color = Colors.Red;
        pad.PadConfig = config;
        SendKey(Key.K);
        SendKey(Key.K, pressed: false);
        SendMidi(39);
        ExpectEqual(TakeLog(), "wave, wave", "REQ-14: the key and the note of a settings file call the function");
        ExpectEqual(pad.Color, Colors.Red, "REQ-14: the pad keeps its own color beside the file");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }

    private void TestThread()
    {
        CallableServer.RegisterCallable("check/thread", Callable.From(WriteThread));
        CallablePad pad = AddPad(MakeCalls(MakeCall("check/thread")));
        pad.Press();
        ExpectEqual(TakeLog(), "main", "REQ-22: the calls run in the main thread, before Press() returns");
        pad.Free();
        CallableServer.UnregisterAll(this);
    }
}
