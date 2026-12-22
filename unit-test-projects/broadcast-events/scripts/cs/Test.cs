using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.BroadcastEvents;

/// <summary>
/// Test of Broadcast Events (EventServer and the project setting of the event names). Same tests as scripts/gd/Test.gd.
/// Some checks print an ERROR or a WARNING by design. The last check fails if there was one that no check expects.
/// </summary>
public partial class Test : FeatureTest
{
    private const int TestCount = 11;
    private const string NamesSetting = "application/events/declared_names";

    /// <summary>Keeps the text of every error and warning.</summary>
    private partial class ErrorLog : Logger
    {
        private readonly List<string> _lines = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            var kind = errorType == (int)ErrorType.Warning ? "WARNING: " : "ERROR: ";
            lock (_lines)
            {
                _lines.Add(kind + (rationale == "" ? code : rationale));
            }
        }

        /// <summary>Removes the lines that match the pattern and returns them.</summary>
        public List<string> Take(string pattern)
        {
            lock (_lines)
            {
                var taken = _lines.Where(line => line.Match(pattern)).ToList();
                _lines.RemoveAll(line => line.Match(pattern));
                return taken;
            }
        }
    }

    /// <summary>Writes down what it hears, then runs the action of the test. Also used as a sender.</summary>
    private partial class Listener : Node
    {
        public List<string> Heard;
        public Action Action;

        /// <summary>A new Callable each time: the same function counts as the same listener.</summary>
        public Callable HearCallable => Callable.From<GodotObject, StringName, Variant>(Hear);

        public void Hear(GodotObject sender, StringName eventName, Variant payload)
        {
            var senderName = sender == null ? "null" : ((Node)sender).Name.ToString();
            var payloadText = payload.VariantType == Variant.Type.Nil ? "null" : payload.ToString();
            Heard.Add($"{Name}: {senderName} {eventName} {payloadText}");
            Action?.Invoke();
        }

        public void HearInt(GodotObject sender, StringName eventName, int payload) => Heard.Add($"{Name}: int {payload}");

        public void HearTwo(GodotObject sender, StringName eventName) => Heard.Add($"{Name}: two");
    }

    private readonly ErrorLog _log = new();
    private readonly List<string> _heard = new();
    private int _finished;

    protected override async Task RunTests()
    {
        OS.AddLogger(_log);
        TestEmit();
        TestFilters();
        TestOrder();
        TestAddAndRemove();
        TestFreedObjects();
        TestChangesDuringAnEvent();
        TestEndlessLoop();
        TestWrongParameters();
        TestInvalidInput();
        await TestThread();
        TestDeclaredNames();
        ExpectEqual(_finished, TestCount, "every test ran to its end");
        ExpectEqual(string.Join("\n", _log.Take("*")), "", "no other error or warning");
        OS.RemoveLogger(_log);
    }

    private Listener AddNode(string nodeName)
    {
        var node = new Listener { Name = nodeName, Heard = _heard };
        AddChild(node);
        return node;
    }

    private string TakeHeard()
    {
        var text = string.Join(", ", _heard);
        _heard.Clear();
        return text;
    }

    /// <summary>Last line of every test: an exception before it leaves the count too low.</summary>
    private void EndTest()
    {
        foreach (var node in GetChildren())
        {
            EventServer.RemoveAllListeners(node);
            node.Free();
        }
        _heard.Clear();
        _finished++;
    }

    // REQ-1, REQ-2
    private void TestEmit()
    {
        var enemy = AddNode("enemy");
        var a = AddNode("a");
        EventServer.Emit(sender: enemy, @event: "emit/nobody", payload: 1);
        ExpectEqual(string.Join("\n", _log.Take("*")), "", "nobody listens: no error and no warning");
        EventServer.AddListener(@event: "emit/one", listener: a.HearCallable);
        EventServer.Emit(sender: enemy, @event: "emit/one", payload: 10);
        ExpectEqual(TakeHeard(), "a: enemy emit/one 10", "a listener gets sender, name and payload");
        EventServer.Emit(sender: enemy, @event: "emit/one");
        ExpectEqual(TakeHeard(), "a: enemy emit/one null", "without a payload it gets null");
        EventServer.Emit(sender: null, @event: "emit/one", payload: 10);
        ExpectEqual(TakeHeard(), "a: null emit/one 10", "an event may have no sender");
        EndTest();
    }

    // REQ-3, REQ-4, REQ-5
    private void TestFilters()
    {
        var enemy = AddNode("enemy");
        var boss = AddNode("boss");
        var byName = AddNode("by_name");
        var bySender = AddNode("by_sender");
        var byBoth = AddNode("by_both");
        EventServer.AddListener(@event: "filter/hit", listener: byName.HearCallable);
        EventServer.AddSenderListener(sender: enemy, listener: bySender.HearCallable);
        EventServer.AddListener(@event: "filter/hit", listener: byBoth.HearCallable, sender: enemy);
        EventServer.Emit(sender: enemy, @event: "filter/hit", payload: 1);
        ExpectEqual(TakeHeard(), "by_name: enemy filter/hit 1, by_sender: enemy filter/hit 1, by_both: enemy filter/hit 1", "name and sender fit: all three hear it");
        EventServer.Emit(sender: boss, @event: "filter/hit", payload: 2);
        ExpectEqual(TakeHeard(), "by_name: boss filter/hit 2", "another sender: only the listener by name hears it");
        EventServer.Emit(sender: enemy, @event: "filter/heal", payload: 3);
        ExpectEqual(TakeHeard(), "by_sender: enemy filter/heal 3", "another name: only the listener by sender hears it");
        EventServer.Emit(sender: boss, @event: "filter/heal", payload: 4);
        ExpectEqual(TakeHeard(), "", "another name and sender: nobody hears it");
        EventServer.AddListener(@event: "filter/twice", listener: bySender.HearCallable);
        EventServer.Emit(sender: enemy, @event: "filter/twice", payload: 5);
        ExpectEqual(TakeHeard(), "by_sender: enemy filter/twice 5, by_sender: enemy filter/twice 5", "the same function by name and by sender is called twice");
        EndTest();
    }

    // REQ-6, REQ-7
    private void TestOrder()
    {
        var enemy = AddNode("enemy");
        var boss = AddNode("boss");
        var every = AddNode("signal");
        var first = AddNode("first");
        var second = AddNode("second");
        var third = AddNode("third");
        var fourth = AddNode("fourth");
        EventServer.EventEmitted += every.Hear;
        EventServer.AddSenderListener(sender: enemy, listener: first.HearCallable);
        EventServer.AddListener(@event: "order/hit", listener: second.HearCallable);
        EventServer.AddSenderListener(sender: enemy, listener: third.HearCallable);
        EventServer.AddListener(@event: "order/hit", listener: fourth.HearCallable, sender: enemy);
        EventServer.Emit(sender: enemy, @event: "order/hit", payload: 1);
        ExpectEqual(TakeHeard(), "first: enemy order/hit 1, second: enemy order/hit 1, third: enemy order/hit 1, fourth: enemy order/hit 1, signal: enemy order/hit 1", "listeners run in the order they were added, the signal comes last");
        EventServer.Emit(sender: boss, @event: "order/other", payload: 2);
        ExpectEqual(TakeHeard(), "signal: boss order/other 2", "the signal reports every event once");
        EventServer.EventEmitted -= every.Hear;
        EndTest();
    }

    // REQ-8, REQ-9
    private void TestAddAndRemove()
    {
        var enemy = AddNode("enemy");
        var a = AddNode("a");
        var b = AddNode("b");
        ExpectEqual(EventServer.AddListener(@event: "add/hit", listener: a.HearCallable), Error.Ok, "add_listener returns OK");
        ExpectEqual(EventServer.AddSenderListener(sender: enemy, listener: b.HearCallable), Error.Ok, "add_sender_listener returns OK");
        Engine.PrintErrorMessages = false;
        var again = EventServer.AddListener(@event: "add/hit", listener: a.HearCallable);
        var senderAgain = EventServer.AddSenderListener(sender: enemy, listener: b.HearCallable);
        Engine.PrintErrorMessages = true;
        ExpectEqual(again, Error.AlreadyExists, "the same listener by name twice is an error");
        ExpectEqual(senderAgain, Error.AlreadyExists, "the same listener by sender twice is an error");
        EventServer.Emit(sender: enemy, @event: "add/hit", payload: 1);
        ExpectEqual(TakeHeard(), "a: enemy add/hit 1, b: enemy add/hit 1", "both are still called once");

        Expect(EventServer.HasListener(@event: "add/hit", listener: a.HearCallable), "has_listener is true for an added listener");
        Expect(!EventServer.HasListener(@event: "add/hit", listener: a.HearCallable, sender: enemy), "has_listener is false for another sender");
        Expect(EventServer.HasSenderListener(sender: enemy, listener: b.HearCallable), "has_sender_listener is true for an added listener");
        Expect(!EventServer.HasSenderListener(sender: a, listener: b.HearCallable), "has_sender_listener is false for another sender");
        Expect(EventServer.RemoveListener(@event: "add/hit", listener: a.HearCallable), "remove_listener is true for an added listener");
        Expect(!EventServer.RemoveListener(@event: "add/hit", listener: a.HearCallable), "remove_listener is false the second time");
        Expect(!EventServer.HasListener(@event: "add/hit", listener: a.HearCallable), "has_listener is false after the removal");
        Expect(EventServer.RemoveSenderListener(sender: enemy, listener: b.HearCallable), "remove_sender_listener is true for an added listener");
        Expect(!EventServer.RemoveSenderListener(sender: enemy, listener: b.HearCallable), "remove_sender_listener is false the second time");
        Expect(!EventServer.HasSenderListener(sender: enemy, listener: b.HearCallable), "has_sender_listener is false after the removal");
        EventServer.Emit(sender: enemy, @event: "add/hit", payload: 2);
        ExpectEqual(TakeHeard(), "", "removed listeners hear nothing");

        EventServer.AddListener(@event: "add/hit", listener: a.HearCallable);
        EventServer.AddListener(@event: "add/hit", listener: a.HearCallable, sender: enemy);
        EventServer.AddSenderListener(sender: enemy, listener: a.HearCallable);
        EventServer.AddSenderListener(sender: a, listener: b.HearCallable);
        ExpectEqual(EventServer.RemoveAllListeners(@object: a), 3, "remove_all_listeners returns how many it removed");
        ExpectEqual(EventServer.RemoveAllListeners(@object: a), 0, "remove_all_listeners finds none the second time");
        EventServer.Emit(sender: a, @event: "add/hit", payload: 3);
        ExpectEqual(TakeHeard(), "b: a add/hit 3", "a listener that waits for the object as sender stays");

        EventServer.AddListener(@event: "add/sender", listener: a.HearCallable);
        EventServer.AddListener(@event: "add/sender", listener: a.HearCallable, sender: enemy);
        Expect(EventServer.HasListener(@event: "add/sender", listener: a.HearCallable, sender: enemy), "has_listener is true for the sender it was added with");
        Expect(EventServer.RemoveListener(@event: "add/sender", listener: a.HearCallable, sender: enemy), "remove_listener with a sender is true for an added listener");
        Expect(!EventServer.RemoveListener(@event: "add/sender", listener: a.HearCallable, sender: enemy), "remove_listener with a sender is false the second time");
        Expect(EventServer.HasListener(@event: "add/sender", listener: a.HearCallable), "the listener for every sender is still there");
        EndTest();
    }

    // REQ-10
    private void TestFreedObjects()
    {
        var enemy = AddNode("enemy");
        var a = AddNode("a");
        var b = AddNode("b");
        var c = AddNode("c");
        var d = AddNode("d");
        EventServer.AddListener(@event: "freed/hit", listener: a.HearCallable);
        EventServer.AddListener(@event: "freed/hit", listener: b.HearCallable);
        EventServer.AddListener(@event: "freed/hit", listener: c.HearCallable);
        EventServer.AddListener(@event: "freed/hit", listener: d.HearCallable);
        a.Free();
        EventServer.Emit(sender: enemy, @event: "freed/hit", payload: 1);
        ExpectEqual(TakeHeard(), "b: enemy freed/hit 1, c: enemy freed/hit 1, d: enemy freed/hit 1", "a freed listener is not called");
        b.Action = c.Free;
        EventServer.Emit(sender: enemy, @event: "freed/hit", payload: 2);
        ExpectEqual(TakeHeard(), "b: enemy freed/hit 2, d: enemy freed/hit 2", "a listener freed by the one before it is not called");
        b.Action = enemy.Free;
        EventServer.Emit(sender: enemy, @event: "freed/hit", payload: 3);
        ExpectEqual(TakeHeard(), "b: enemy freed/hit 3, d: null freed/hit 3", "after a listener freed the sender the next one gets null");
        EndTest();
    }

    // REQ-12
    private void TestChangesDuringAnEvent()
    {
        var a = AddNode("a");
        var b = AddNode("b");
        var c = AddNode("c");
        EventServer.AddListener(@event: "during/outer", listener: a.HearCallable);
        EventServer.AddListener(@event: "during/outer", listener: b.HearCallable);
        EventServer.AddListener(@event: "during/inner", listener: b.HearCallable);
        a.Action = () => EventServer.Emit(sender: null, @event: "during/inner", payload: 2);
        EventServer.Emit(sender: null, @event: "during/outer", payload: 1);
        ExpectEqual(TakeHeard(), "a: null during/outer 1, b: null during/inner 2, b: null during/outer 1", "an event sent by a listener runs before the next listener");
        a.Action = () => EventServer.AddListener(@event: "during/outer", listener: c.HearCallable);
        EventServer.Emit(sender: null, @event: "during/outer", payload: 3);
        ExpectEqual(TakeHeard(), "a: null during/outer 3, b: null during/outer 3", "an added listener does not hear the current event");
        a.Action = () => EventServer.RemoveListener(@event: "during/outer", listener: b.HearCallable);
        EventServer.Emit(sender: null, @event: "during/outer", payload: 4);
        ExpectEqual(TakeHeard(), "a: null during/outer 4, b: null during/outer 4, c: null during/outer 4", "the added one hears the next event, a removed one still hears the current event");
        EventServer.Emit(sender: null, @event: "during/outer", payload: 5);
        ExpectEqual(TakeHeard(), "a: null during/outer 5, c: null during/outer 5", "the removed one does not hear the next event");
        EndTest();
    }

    // REQ-13
    private void TestEndlessLoop()
    {
        var a = AddNode("a");
        EventServer.AddListener(@event: "loop/again", listener: a.HearCallable);
        a.Action = () => EventServer.Emit(sender: null, @event: "loop/again");
        EventServer.Emit(sender: null, @event: "loop/again");
        ExpectEqual(EventServer.MaxEmitDepth, 64, "MAX_EMIT_DEPTH is 64");
        ExpectEqual(_heard.Count, 64, "an endless loop stops after 64 events");
        ExpectEqual(_log.Take("ERROR: *\"loop/again\"*").Count, 1, "an endless loop gives one error with the event name");
        _heard.Clear();
        a.Action = null;
        EventServer.Emit(sender: null, @event: "loop/again", payload: 1);
        ExpectEqual(TakeHeard(), "a: null loop/again 1", "the next event arrives as usual");
        EndTest();
    }

    // REQ-14
    private void TestWrongParameters()
    {
        var a = AddNode("a");
        var b = AddNode("b");
        EventServer.AddListener(@event: "wrong/type", listener: Callable.From<GodotObject, StringName, int>(a.HearInt));
        EventServer.AddListener(@event: "wrong/type", listener: b.HearCallable);
        EventServer.Emit(sender: null, @event: "wrong/type", payload: 5);
        ExpectEqual(TakeHeard(), "a: int 5, b: null wrong/type 5", "a listener with a typed payload hears a value that fits");
        EventServer.Emit(sender: null, @event: "wrong/type", payload: "text");
        // C# converts a value of the wrong type silently, so the server sees no error and the listener is called.
        // This gap is not a wanted behavior: neither the converted value nor the missing error is checked here.
        Expect(TakeHeard().EndsWith("b: null wrong/type text"), "wrong type: the others still hear the event");
        _log.Take("ERROR: *\"wrong/type\"*");
        // By name: with Callable.From the error of a wrong number of parameters does not contain the event name.
        EventServer.AddListener(@event: "wrong/count", listener: new Callable(a, nameof(Listener.HearTwo)));
        EventServer.AddListener(@event: "wrong/count", listener: b.HearCallable);
        EventServer.Emit(sender: null, @event: "wrong/count", payload: 6);
        ExpectEqual(TakeHeard(), "b: null wrong/count 6", "wrong number of parameters: the others still hear the event");
        ExpectEqual(_log.Take("ERROR: *\"wrong/count\"*").Count, 1, "wrong number of parameters: one error with the event name");
        EndTest();
    }

    // REQ-15
    private void TestInvalidInput()
    {
        var enemy = AddNode("enemy");
        var a = AddNode("a");
        var every = AddNode("signal");
        EventServer.EventEmitted += every.Hear;
        Engine.PrintErrorMessages = false;
        var emptyName = EventServer.AddListener(@event: "", listener: a.HearCallable);
        var invalidListener = EventServer.AddListener(@event: "invalid/hit", listener: new Callable());
        var nullSender = EventServer.AddSenderListener(sender: null, listener: a.HearCallable);
        var invalidSenderListener = EventServer.AddSenderListener(sender: enemy, listener: new Callable());
        var removed = EventServer.RemoveAllListeners(@object: null);
        EventServer.Emit(sender: enemy, @event: "", payload: 1);
        Engine.PrintErrorMessages = true;
        ExpectEqual(emptyName, Error.InvalidParameter, "add_listener refuses an empty name");
        ExpectEqual(invalidListener, Error.InvalidParameter, "add_listener refuses an invalid listener");
        ExpectEqual(nullSender, Error.InvalidParameter, "add_sender_listener refuses null as sender");
        ExpectEqual(invalidSenderListener, Error.InvalidParameter, "add_sender_listener refuses an invalid listener");
        ExpectEqual(removed, 0, "remove_all_listeners returns 0 for null");
        ExpectEqual(TakeHeard(), "", "an event with an empty name is not sent");
        EventServer.Emit(sender: enemy, @event: "invalid/hit", payload: 2);
        ExpectEqual(TakeHeard(), "signal: enemy invalid/hit 2", "nothing was added");
        EventServer.EventEmitted -= every.Hear;
        Expect(!EventServer.HasListener(@event: "", listener: a.HearCallable), "has_listener is false for an empty name");
        Expect(!EventServer.HasSenderListener(sender: null, listener: a.HearCallable), "has_sender_listener is false for null as sender");
        Expect(!EventServer.RemoveListener(@event: "invalid/hit", listener: new Callable()), "remove_listener is false for an invalid listener");
        Expect(!EventServer.RemoveSenderListener(sender: null, listener: a.HearCallable), "remove_sender_listener is false for null as sender");
        EndTest();
    }

    // REQ-16, REQ-22: the web export without threads skips this test.
    private async Task TestThread()
    {
        if (!OS.HasFeature("threads"))
        {
            GD.Print("  SKIP  events from a thread: this platform has no threads");
            EndTest();
            return;
        }
        var enemy = AddNode("enemy");
        var a = AddNode("a");
        a.Action = () => _heard.Add($"main thread {(OS.GetThreadCallerId() == OS.GetMainThreadId() ? "true" : "false")}");
        EventServer.AddListener(@event: "thread/hit", listener: a.HearCallable);
        var thread = new System.Threading.Thread(() =>
        {
            EventServer.Emit(sender: enemy, @event: "thread/hit", payload: 1);
            EventServer.Emit(sender: enemy, @event: "thread/hit", payload: 2);
        });
        thread.Start();
        thread.Join();
        ExpectEqual(TakeHeard(), "", "an event from a thread waits for the main thread");
        await ToSignal(GetTree().CreateTimer(0.0), SceneTreeTimer.SignalName.Timeout);
        ExpectEqual(TakeHeard(), "a: enemy thread/hit 1, main thread true, a: enemy thread/hit 2, main thread true", "then it arrives on the main thread, in the order sent");
        thread = new System.Threading.Thread(() => EventServer.Emit(sender: enemy, @event: "thread/hit", payload: 3));
        thread.Start();
        thread.Join();
        enemy.Free();
        await ToSignal(GetTree().CreateTimer(0.0), SceneTreeTimer.SignalName.Timeout);
        ExpectEqual(TakeHeard(), "a: null thread/hit 3, main thread true", "a sender freed in between arrives as null");
        EndTest();
    }

    // REQ-17. Every name warns once per run, so no other test uses these names.
    private void TestDeclaredNames()
    {
        var a = AddNode("a");
        ExpectEqual(ProjectSettings.GetSetting(NamesSetting).AsStringArray().Length, 0, "the list of names is empty by default");
        EventServer.AddListener(@event: "enemy/defeatd", listener: a.HearCallable);
        EventServer.Emit(sender: null, @event: "enemy/defeatd", payload: 1);
        ExpectEqual(TakeHeard(), "a: null enemy/defeatd 1", "empty list: the event arrives");
        ExpectEqual(string.Join("\n", _log.Take("*")), "", "empty list: no name is checked");
        ProjectSettings.SetSetting(NamesSetting, new[] { "enemy/defeated", "quest/advanced" });
        EventServer.Emit(sender: null, @event: "enemy/defeatd", payload: 2);
        EventServer.Emit(sender: null, @event: "enemy/defeatd", payload: 3);
        ExpectEqual(TakeHeard(), "a: null enemy/defeatd 2, a: null enemy/defeatd 3", "a name outside the list still arrives");
        ExpectEqual(_log.Take("WARNING: *\"enemy/defeatd\"*\"enemy/defeated\"*").Count, 1, "it gives one warning with the closest name");
        ExpectEqual(EventServer.AddListener(@event: "quest/advancd", listener: a.HearCallable), Error.Ok, "a listener for a name outside the list is added");
        ExpectEqual(_log.Take("WARNING: *\"quest/advancd\"*\"quest/advanced\"*").Count, 1, "it gives one warning too");
        EventServer.AddListener(@event: "enemy/defeated", listener: a.HearCallable);
        EventServer.Emit(sender: null, @event: "enemy/defeated", payload: 4);
        ExpectEqual(TakeHeard(), "a: null enemy/defeated 4", "a name of the list arrives");
        ExpectEqual(string.Join("\n", _log.Take("*")), "", "a name of the list gives no warning");
        ProjectSettings.SetSetting(NamesSetting, System.Array.Empty<string>());
        EndTest();
    }
}
