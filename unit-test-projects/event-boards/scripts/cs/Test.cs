using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.EventBoards;

/// <summary>
/// Full API test of Event Boards: EventPad with NamedEvents and the EventServer. Same tests as scripts/gd/Test.gd.
/// MIDI comes as an InputEventMidi, so no device is needed. The editor (REQ-17 to 19) is in the unit tests of the engine.
/// Every check adds its own listeners and removes them at its end.
/// Expected in the console: 2 errors of TestFailingEvents(), no warning.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Dragon = "res://resources/dragon.tres";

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
        TestFailingEvents();
        TestSender();
        TestOnePadOnly();
        TestNobodyListens();
        TestChangedValue();
        TestOnAndOff();
        TestGroup();
        TestLitAtTheStart();
        TestSwitchByScript();
        TestFinger();
        TestKeyAndGamepad();
        TestMidi();
        TestPadConfig();
        TestWithoutAPad();
        TestThread();
        await TestSendFromAThread();
    }

    // The listeners. They write down what they heard.

    private void OnSay(GodotObject sender, StringName eventName, string payload)
    {
        _log.Add(payload);
    }

    private void OnAny(GodotObject sender, StringName eventName, Variant payload)
    {
        _log.Add($"{eventName} {(payload.VariantType == Variant.Type.Nil ? "nothing" : payload)}");
    }

    private void OnDragonAppears(GodotObject sender, StringName eventName, int payload)
    {
        if (sender is Pad pad)
        {
            _log.Add($"{payload} from {pad.Name}, strength {Mathf.RoundToInt(pad.GetPressVelocity() * 127.0f)}");
        }
        else
        {
            _log.Add($"{payload} from {(sender is null ? "nobody" : sender.GetClass())}");
        }
    }

    private void OnOnePad(GodotObject sender, StringName eventName, int payload)
    {
        _log.Add("one pad");
    }

    private void ChangeDictionary(GodotObject sender, StringName eventName, Godot.Collections.Dictionary payload)
    {
        var loot = (Godot.Collections.Array)payload["loot"];
        _log.Add($"{(payload.ContainsKey("gold") ? (int)payload["gold"] : 0)} gold, {loot.Count} items");
        payload.Remove("gold");
        loot.Clear();
    }

    private void WriteThread(GodotObject sender, StringName eventName, Variant payload)
    {
        _log.Add(OS.GetThreadCallerId() == OS.GetMainThreadId() ? "main" : "other");
    }

    private void ListenToSay()
    {
        EventServer.AddListener("check/say", Callable.From<GodotObject, StringName, string>(OnSay));
    }

    /// <summary>What the listeners wrote down since the last call.</summary>
    private string TakeLog()
    {
        string taken = string.Join(", ", _log);
        _log.Clear();
        return taken;
    }

    private static NamedEvent MakeEvent(string eventName, Variant payload = default)
    {
        return new NamedEvent { EventName = eventName, Payload = payload };
    }

    private static NamedEvents MakeEvents(params NamedEvent[] list)
    {
        return new NamedEvents { Events = new Godot.Collections.Array<NamedEvent>(list) };
    }

    /// <summary>A file with one event that makes the listener write down the text.</summary>
    private static NamedEvents Saying(string text)
    {
        return MakeEvents(MakeEvent("check/say", text));
    }

    /// <summary>Adds the pad at 0, 100 x 100 pixels.</summary>
    private EventPad AddPad(NamedEvents events, NamedEvents eventsWhenOff = null, bool toggle = false)
    {
        var pad = new EventPad { Size = new Vector2(100.0f, 100.0f), Events = events, EventsWhenOff = eventsWhenOff, ToggleMode = toggle };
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
        var pad = new EventPad();
        Expect((object)pad is Pad, "REQ-23: an EventPad is a pad");
        ExpectEqual(pad.Events, null, "REQ-23: Events defaults to null");
        ExpectEqual(pad.EventsWhenOff, null, "REQ-23: EventsWhenOff defaults to null");
        var on = new NamedEvents();
        var off = new NamedEvents();
        pad.Events = on;
        pad.EventsWhenOff = off;
        ExpectEqual(pad.Events, on, "REQ-23: Events keeps its file");
        ExpectEqual(pad.EventsWhenOff, off, "REQ-23: EventsWhenOff keeps its file");
        pad.Free();
        var namedEvent = new NamedEvent();
        ExpectEqual(namedEvent.EventName.ToString(), "", "REQ-23: EventName defaults to an empty name");
        ExpectEqual(namedEvent.Payload.VariantType, Variant.Type.Nil, "REQ-23: Payload defaults to null");
        ExpectEqual(on.Events.Count, 0, "REQ-23: the list of a new file is empty");
    }

    private void TestPress()
    {
        ListenToSay();
        EventPad pad = AddPad(Saying("dragon"));
        pad.Press();
        ExpectEqual(TakeLog(), "dragon", "REQ-1: a press sends the event");
        pad.Press();
        ExpectEqual(TakeLog(), "dragon", "REQ-1: every press sends it again");
        pad.Events = null;
        pad.Press();
        pad.Events = new NamedEvents();
        pad.Press();
        ExpectEqual(TakeLog(), "", "REQ-1: without events nothing is sent");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestSharedFile()
    {
        var any = Callable.From<GodotObject, StringName, Variant>(OnAny);
        EventServer.AddListener("dragon/appears", any);
        EventServer.AddListener("message/shown", any);
        ListenToSay();
        var file = (NamedEvents)GD.Load<NamedEvents>(Dragon).Duplicate();
        EventPad first = AddPad(file);
        EventPad second = AddPad(file);
        first.Press();
        ExpectEqual(TakeLog(), "dragon/appears 2, message/shown A dragon appears!", "REQ-2: a pad sends the events of a file");
        second.Press();
        ExpectEqual(TakeLog(), "dragon/appears 2, message/shown A dragon appears!", "REQ-2: a second pad shares the file");
        file.Events = [MakeEvent("check/say", "storm")];
        first.Press();
        second.Press();
        ExpectEqual(TakeLog(), "storm, storm", "REQ-2: a change of the file counts for every pad from the next press on");
        first.Free();
        second.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestValuesAndOrder()
    {
        var any = Callable.From<GodotObject, StringName, Variant>(OnAny);
        EventServer.AddListener("check/a", any);
        EventServer.AddListener("check/b", any);
        EventPad pad = AddPad(MakeEvents(MakeEvent("check/b", 2), MakeEvent("check/a", "text"), MakeEvent("check/b", new Vector2I(1, 2)), MakeEvent("check/a")));
        pad.Press();
        const string expected = "check/b 2, check/a text, check/b (1, 2), check/a nothing";
        string actual = TakeLog();
        ExpectEqual(actual, expected, "REQ-3: every event has one value of any type, or none");
        ExpectEqual(actual, expected, "REQ-4: the events go out in their order");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestFailingEvents()
    {
        ListenToSay();
        var arena = new Node();
        EventServer.AddListener("check/wrong", new Callable(arena, "set_process_priority")); // Takes one value.
        EventPad pad = AddPad(MakeEvents(MakeEvent("check/say", "a"), MakeEvent("check/wrong"), null, MakeEvent(""), MakeEvent("check/say", "b")));
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        OS.RemoveLogger(catcher);
        ExpectEqual(TakeLog(), "a, b", "REQ-4: an event that fails does not stop the others");
        ExpectEqual(catcher.Messages.Count, 2, "REQ-4: an error for the wrong listener and one for the missing name, none for an empty entry");
        Expect(catcher.Messages.Count == 2 && catcher.Messages[0].Contains("check/wrong") && catcher.Messages[0].Contains("set_process_priority"), "REQ-4: the error has the event and the function");
        pad.Free();
        arena.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestSender()
    {
        EventServer.AddListener("dragon/appears", Callable.From<GodotObject, StringName, int>(OnDragonAppears));
        EventPad pad = AddPad(MakeEvents(MakeEvent("dragon/appears", 2)));
        pad.Name = "Dragon";
        pad.MidiNote = 36;
        SendMidi(36, 64);
        ExpectEqual(TakeLog(), "2 from Dragon, strength 64", "REQ-6: the listener learns which pad it was and how hard it was hit");
        pad.Press();
        ExpectEqual(TakeLog(), "2 from Dragon, strength 127", "REQ-6: Press() has full strength");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestOnePadOnly()
    {
        NamedEvents file = MakeEvents(MakeEvent("dragon/appears", 2));
        EventPad pad = AddPad(file);
        EventPad other = AddPad(file);
        EventServer.AddListener("dragon/appears", Callable.From<GodotObject, StringName, int>(OnOnePad), pad);
        other.Press();
        ExpectEqual(TakeLog(), "", "REQ-6: a listener of one pad does not hear another one");
        pad.Press();
        ExpectEqual(TakeLog(), "one pad", "REQ-6: it hears its own pad");
        pad.Free();
        other.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestNobodyListens()
    {
        ListenToSay();
        var arena = new Node();
        EventServer.AddListener("check/freed", new Callable(arena, "set_process_priority"));
        arena.Free();
        EventPad pad = AddPad(MakeEvents(MakeEvent("check/nobody", 1), MakeEvent("check/freed", 1), MakeEvent("check/say", "next")));
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        pad.Press();
        OS.RemoveLogger(catcher);
        ExpectEqual(catcher.Messages.Count, 0, "REQ-7: no message if nobody listens or the listener was freed");
        ExpectEqual(TakeLog(), "next, next", "REQ-7: the game goes on");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestChangedValue()
    {
        EventServer.AddListener("check/loot", Callable.From<GodotObject, StringName, Godot.Collections.Dictionary>(ChangeDictionary));
        var loot = new Godot.Collections.Dictionary { ["gold"] = 5, ["loot"] = new Godot.Collections.Array { "sword", "ring" } };
        EventPad pad = AddPad(MakeEvents(MakeEvent("check/loot", loot)));
        pad.Press();
        ExpectEqual(TakeLog(), "5 gold, 2 items", "REQ-9: the first press sends the value of the file");
        pad.Press();
        ExpectEqual(TakeLog(), "5 gold, 2 items", "REQ-9: the second one too, although a listener changed what it got");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestOnAndOff()
    {
        ListenToSay();
        EventPad storm = AddPad(Saying("on"), Saying("off"), true);
        storm.Toggled += isOn => _log.Add(isOn ? "signal true" : "signal false");
        storm.Press();
        Expect(storm.ButtonPressed, "REQ-11: the pad stays lit while it is on");
        ExpectEqual(TakeLog(), "on, signal true", "REQ-11: on sends Events, before the signal");
        storm.Press();
        Expect(!storm.ButtonPressed, "REQ-11: the second press turns the pad off");
        ExpectEqual(TakeLog(), "off, signal false", "REQ-11: off sends EventsWhenOff, before the signal");
        storm.EventsWhenOff = null;
        storm.Press();
        storm.Press();
        ExpectEqual(TakeLog(), "on, signal true, signal false", "REQ-11: without EventsWhenOff the pad goes off and sends nothing");
        storm.ToggleMode = false;
        storm.EventsWhenOff = Saying("off");
        storm.Press();
        ExpectEqual(TakeLog(), "on", "REQ-11: without ToggleMode only Events go out");
        storm.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestGroup()
    {
        ListenToSay();
        var music = new ButtonGroup();
        EventPad calm = AddPad(Saying("calm on"), Saying("calm off"), true);
        EventPad battle = AddPad(Saying("battle on"), Saying("battle off"), true);
        calm.ButtonGroup = music;
        battle.ButtonGroup = music;
        calm.Press();
        TakeLog();
        battle.Press();
        ExpectEqual(TakeLog(), "calm off, battle on", "REQ-12: the old pad goes off first, then the new one on");
        Expect(battle.ButtonPressed && !calm.ButtonPressed, "REQ-12: only one is lit");
        battle.Press();
        battle.ButtonPressed = true;
        Expect(battle.ButtonPressed, "REQ-13: a lit pad stays lit when it is pressed again");
        ExpectEqual(TakeLog(), "", "REQ-13: it sends nothing");
        music.AllowUnpress = true;
        battle.Press();
        ExpectEqual(TakeLog(), "battle off", "REQ-13: with AllowUnpress it goes off");
        calm.Free();
        battle.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestLitAtTheStart()
    {
        ListenToSay();
        var calm = new EventPad { Events = Saying("on"), EventsWhenOff = Saying("off"), ToggleMode = true, ButtonPressed = true };
        AddChild(calm);
        Expect(calm.ButtonPressed, "REQ-14: the pad is lit at the start");
        ExpectEqual(TakeLog(), "", "REQ-14: a pad that is lit at the start sends nothing");
        RemoveChild(calm);
        ExpectEqual(TakeLog(), "", "REQ-14: a pad that leaves the scene sends nothing");
        calm.Press();
        calm.Press();
        ExpectEqual(TakeLog(), "", "REQ-14: outside the scene a press sends nothing");
        AddChild(calm);
        calm.Press();
        ExpectEqual(TakeLog(), "off", "REQ-14: back in the scene it works");
        calm.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestSwitchByScript()
    {
        ListenToSay();
        EventPad storm = AddPad(Saying("on"), Saying("off"), true);
        storm.Press();
        storm.ButtonPressed = false;
        storm.ButtonPressed = true;
        ExpectEqual(TakeLog(), "on, off, on", "REQ-15: Press() and ButtonPressed switch the pad with its events");
        storm.SetPressedNoSignal(false);
        Expect(!storm.ButtonPressed, "REQ-15: SetPressedNoSignal() switches the pad");
        storm.SetPressedNoSignal(true);
        ExpectEqual(TakeLog(), "", "REQ-15: SetPressedNoSignal() sends nothing");
        storm.Press();
        ExpectEqual(TakeLog(), "off", "REQ-15: the next press goes on from there");
        storm.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestFinger()
    {
        ListenToSay();
        EventPad pad = AddPad(Saying("dragon"));
        SendTouch(true);
        ExpectEqual(TakeLog(), "dragon", "REQ-16: a finger sends the event at once");
        SendTouch(false);
        ExpectEqual(TakeLog(), "", "REQ-16: letting go sends nothing");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestKeyAndGamepad()
    {
        ListenToSay();
        EventPad pad = AddPad(Saying("dragon"));
        pad.Shortcut = MakeShortcut();
        SendKey(Key.K);
        SendKey(Key.K, pressed: false);
        ExpectEqual(TakeLog(), "dragon", "REQ-16: a key sends the event once");
        SendJoypad(JoyButton.X);
        SendJoypad(JoyButton.X, pressed: false);
        ExpectEqual(TakeLog(), "dragon", "REQ-16: a gamepad button sends the event once");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestMidi()
    {
        ListenToSay();
        EventPad pad = AddPad(Saying("dragon"));
        pad.MidiNote = 36;
        SendMidi(36);
        ExpectEqual(TakeLog(), "dragon", "REQ-16: a MIDI note sends the event");
        SendMidi(37);
        ExpectEqual(TakeLog(), "", "REQ-16: another note sends nothing");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestPadConfig()
    {
        ListenToSay();
        var config = new PadConfig { Color = Colors.Gold, Shortcut = MakeShortcut(), MidiNote = 39 };
        EventPad pad = AddPad(Saying("dragon"));
        pad.Color = Colors.Red;
        pad.PadConfig = config;
        SendKey(Key.K);
        SendKey(Key.K, pressed: false);
        SendMidi(39);
        ExpectEqual(TakeLog(), "dragon, dragon", "REQ-16: the key and the note of a settings file send the event");
        ExpectEqual(pad.Color, Colors.Red, "REQ-16: the pad keeps its own color beside the file");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestWithoutAPad()
    {
        EventServer.AddListener("dragon/appears", Callable.From<GodotObject, StringName, int>(OnDragonAppears));
        var dragon = GD.Load<NamedEvents>(Dragon);
        dragon.Emit();
        ExpectEqual(TakeLog(), "2 from nobody", "REQ-21: a script sends the events of a file");
        dragon.Emit(this);
        ExpectEqual(TakeLog(), "2 from Node", "REQ-21: a script can name the sender");
        dragon.Events[0].Emit();
        ExpectEqual(TakeLog(), "2 from nobody", "REQ-21: a script sends one event");
        var timer = new Timer();
        AddChild(timer);
        timer.Timeout += () => dragon.Emit();
        timer.EmitSignal(Timer.SignalName.Timeout);
        ExpectEqual(TakeLog(), "2 from nobody", "REQ-21: a signal sends the events of a file");
        timer.Free();
        EventServer.RemoveAllListeners(this);
    }

    private void TestThread()
    {
        EventServer.AddListener("check/thread", Callable.From<GodotObject, StringName, Variant>(WriteThread));
        EventPad pad = AddPad(MakeEvents(MakeEvent("check/thread")));
        pad.Press();
        ExpectEqual(TakeLog(), "main", "REQ-24: the listeners run in the main thread, before Press() returns");
        pad.Free();
        EventServer.RemoveAllListeners(this);
    }

    private async Task TestSendFromAThread()
    {
        EventServer.AddListener("check/thread", Callable.From<GodotObject, StringName, Variant>(WriteThread));
        NamedEvents file = MakeEvents(MakeEvent("check/thread"));
        await Task.Run(() => file.Emit());
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ExpectEqual(TakeLog(), "main", "REQ-21: a file sent from another thread is heard in the main thread");
        EventServer.RemoveAllListeners(this);
    }
}
