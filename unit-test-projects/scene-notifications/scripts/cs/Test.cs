using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.SceneNotifications;

/// <summary>
/// Full API test of Scene Notifications (SceneNotificationServer). Same tests as scripts/gd/Test.gd, without the class of the GDExtension.
/// Every receiver writes "name notification" into one list, the signal "sent notification count": the text shows who was told and in which order.
/// The error cases check that nothing is sent; the error texts are checked by the unit tests of the engine.
/// </summary>
[GlobalClass]
public partial class Test : FeatureTest
{
    private const int TestCount = 14;

    private static readonly List<string> Heard = new();

    private int _finished;
    private Node _village;

    protected override async Task RunTests()
    {
        SceneNotificationServer.NotificationSent += OnNotificationSent;
        // From here on every step is exactly one frame.
        await NextFrame();
        TestNames();
        TestTargets();
        TestTypes();
        await TestSpread();
        await TestOrder();
        await TestNodesThatLeave();
        TestReceiverChangesTree();
        TestEndlessAnswers();
        await TestPaused();
        await TestThread();
        TestWrongNames();
        TestWrongCalls();
        TestWrongTargets();
        TestGodotCalls();
        SceneNotificationServer.NotificationSent -= OnNotificationSent;
        ExpectEqual(_finished, TestCount, "all test functions ran to their end");
    }

    /// <summary>REQ-1, REQ-2, REQ-4.</summary>
    private void TestNames()
    {
        Expect(!SceneNotificationServer.HasNotification(name: "weather/rain"), "names: a new name is not taken");
        int weather = SceneNotificationServer.RegisterNotification(name: "weather/rain");
        int village = SceneNotificationServer.RegisterNotification(name: "village/rain");
        Expect(SceneNotificationServer.HasNotification(name: "weather/rain"), "names: a registered name is taken");
        ExpectEqual(SceneNotificationServer.FirstNotification, 1000000000L, "names: FIRST_NOTIFICATION");
        ExpectEqual(SceneNotificationServer.MaxSendDepth, 64L, "names: MAX_SEND_DEPTH");
        Expect(weather >= SceneNotificationServer.FirstNotification, "names: the first number is not one of Godot");
        Expect(village >= SceneNotificationServer.FirstNotification, "names: the second number is not one of Godot");
        Expect(weather != village, "names: two addons get different numbers");
        int again = SceneNotificationServer.RegisterNotification(name: "weather/rain");
        Expect(again == weather && again >= SceneNotificationServer.FirstNotification, "names: the same name gives the same number");
        ExpectEqual(SceneNotificationServer.GetNotificationName(notification: weather).ToString(), "weather/rain", "names: number to first name");
        ExpectEqual(SceneNotificationServer.GetNotificationName(notification: village).ToString(), "village/rain", "names: number to second name");
        ExpectEqual(SceneNotificationServer.GetNotificationName(notification: 2000000000).ToString(), "", "names: an unknown number has no name");
        ExpectEqual(SceneNotificationServer.GetNotificationName(notification: (int)NotificationReady).ToString(), "", "names: a number of Godot has no name");
        _finished++;
    }

    /// <summary>REQ-5, REQ-6, REQ-7, REQ-9, REQ-10, REQ-17.</summary>
    private void TestTargets()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "targets/night");
        BuildVillage(new Receiver());
        AddNode(_village, "Tree", new Node());
        AddNode(_village, "Silent", new Silent());
        Node market = AddNode(_village, "Market", new Receiver());
        Node bird = AddNode(_village, "Bird", new Receiver());
        Node lamp = AddNode(market, "Lamp1", new Receiver());
        Node stone = AddNode(market, "Stone", new Node());
        // The bird joins first, but the lamp stands before it in the scene tree.
        bird.AddToGroup("targets_shops");
        lamp.AddToGroup("targets_shops");
        stone.AddToGroup("targets_shops");

        ExpectEqual(SceneNotificationServer.SendToAll(notification: night), 4, "all: only nodes with _notification count");
        ExpectEqual(TakeHeard(), "Village night, Market night, Lamp1 night, Bird night, sent night 4", "all: each once, parents before children, then the signal");
        ExpectEqual(SceneNotificationServer.SendToSubtree(root: market, notification: night), 2, "subtree: returns the number of nodes");
        ExpectEqual(TakeHeard(), "Market night, Lamp1 night, sent night 2", "subtree: the node and everything below it");
        ExpectEqual(SceneNotificationServer.SendToGroup(group: "targets_shops", notification: night), 2, "group: returns the number of nodes");
        ExpectEqual(TakeHeard(), "Lamp1 night, Bird night, sent night 2", "group: in the order of the scene tree");
        ExpectEqual(SceneNotificationServer.SendToGroup(group: "targets_nobody", notification: night), 0, "empty group: returns 0");
        ExpectEqual(TakeHeard(), "sent night 0", "empty group: only the signal");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-8. This test node is of the own class too, but it has no _Notification and must not count.</summary>
    private void TestTypes()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "types/night");
        BuildVillage(new Node());
        AddNode(_village, "Cat", new Animal());
        AddNode(_village, "Cow", new Cow());
        AddNode(_village, "Bell", new Receiver());
        AddNode(_village, "Sign", new Receiver2D());

        ExpectEqual(SceneNotificationServer.SendToType(type: "Node", notification: night), 4, "engine class Node: returns the number of nodes");
        ExpectEqual(TakeHeard(), "Cat night, Cow night, Bell night, Sign night, sent night 4", "engine class Node: everything that extends it");
        ExpectEqual(SceneNotificationServer.SendToType(type: "CanvasItem", notification: night), 1, "engine class CanvasItem: returns the number of nodes");
        ExpectEqual(TakeHeard(), "Sign night, sent night 1", "engine class CanvasItem: nobody else");
        ExpectEqual(SceneNotificationServer.SendToType(type: "Test", notification: night), 2, "own class: returns the number of nodes");
        ExpectEqual(TakeHeard(), "Cat night, Cow night, sent night 2", "own class: everything that extends it");
        ExpectEqual(SceneNotificationServer.SendToType(type: "res://scripts/cs/Test.cs", notification: night), 2, "path of a script: returns the number of nodes");
        ExpectEqual(TakeHeard(), "Cat night, Cow night, sent night 2", "path of a script: everything that extends it");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-11, REQ-17.</summary>
    private async Task TestSpread()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "spread/night");
        var steps = new List<string>();
        ulong firstFrame = Engine.GetProcessFrames();
        BuildVillage(new Node());
        foreach (string nodeName in new[] { "A", "B", "C", "D", "E" })
        {
            Receiver receiver = AddNode(_village, nodeName, new Receiver());
            receiver.Reaction = _ => steps.Add((Engine.GetProcessFrames() - firstFrame).ToString());
        }

        ExpectEqual(SceneNotificationServer.SendToAll(notification: night, nodesPerFrame: 2), 5, "spread: returns all chosen nodes");
        ExpectEqual(TakeHeard(), "A night, B night", "spread: the first two at once");
        await NextFrame();
        ExpectEqual(TakeHeard(), "C night, D night", "spread: two more in the next frame");
        await NextFrame();
        ExpectEqual(TakeHeard(), "E night, sent night 5", "spread: the last one, then the signal");
        ExpectEqual(string.Join(", ", steps), "0, 0, 1, 1, 2", "spread: one portion per frame");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-12.</summary>
    private async Task TestOrder()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "order/night");
        int day = SceneNotificationServer.RegisterNotification(name: "order/day");
        BuildVillage(new Node());
        foreach (string nodeName in new[] { "A", "B", "C" })
            AddNode(_village, nodeName, new Receiver());

        ExpectEqual(SceneNotificationServer.SendToAll(notification: night, nodesPerFrame: 1), 3, "order: night is spread");
        ExpectEqual(SceneNotificationServer.SendToAll(notification: day), 3, "order: day comes at once");
        ExpectEqual(TakeHeard(), "A night, A day, B night, B day, C night, sent night 3, C day, sent day 3", "order: every node hears night first, then day");
        await NextFrame();
        ExpectEqual(TakeHeard(), "", "order: nothing is left for the next frame");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-13.</summary>
    private async Task TestNodesThatLeave()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "leave/night");
        BuildVillage(new Node());
        foreach (string nodeName in new[] { "A", "B", "C", "D" })
            AddNode(_village, nodeName, new Receiver());

        ExpectEqual(SceneNotificationServer.SendToAll(notification: night, nodesPerFrame: 1), 4, "leave: four nodes were chosen");
        _village.GetNode("B").Free();
        Node moved = _village.GetNode("C");
        _village.RemoveChild(moved);
        _village.AddChild(moved);
        AddNode(_village, "E", new Receiver());
        for (int step = 0; step < 4; step++)
            await NextFrame();
        ExpectEqual(TakeHeard(), "A night, D night, sent night 2", "leave: freed, moved and new nodes are skipped");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-14.</summary>
    private void TestReceiverChangesTree()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "change/night");
        int bell = SceneNotificationServer.RegisterNotification(name: "change/bell");
        var root = new Receiver();
        BuildVillage(root);
        foreach (string nodeName in new[] { "Freed", "Removed", "Lamp" })
            AddNode(root, nodeName, new Receiver());
        int innerCount = 0;
        root.Reaction = notificationName =>
        {
            if (notificationName != "night")
                return;
            root.GetNode("Freed").Free();
            Node removed = root.GetNode("Removed");
            root.RemoveChild(removed);
            removed.QueueFree();
            AddNode(root, "Later", new Receiver());
            innerCount = SceneNotificationServer.SendToAll(notification: bell);
        };

        ExpectEqual(SceneNotificationServer.SendToAll(notification: night), 4, "change: night chose four nodes");
        ExpectEqual(innerCount, 3, "change: bell inside of night chose three nodes");
        ExpectEqual(TakeHeard(), "Village night, Village bell, Lamp night, sent night 2, Lamp bell, Later bell, sent bell 3", "change: nodes added, removed and freed, night before bell");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-15.</summary>
    private void TestEndlessAnswers()
    {
        int bell = SceneNotificationServer.RegisterNotification(name: "endless/bell");
        BuildVillage(new Node());
        Receiver first = AddNode(_village, "First", new Receiver());
        Receiver second = AddNode(_village, "Second", new Receiver());
        first.Reaction = _ => SceneNotificationServer.SendToSubtree(root: second, notification: bell);
        second.Reaction = _ => SceneNotificationServer.SendToSubtree(root: first, notification: bell);

        ExpectEqual(Quietly(() => SceneNotificationServer.SendToSubtree(root: first, notification: bell)), 1, "endless: the first call returns its own node");
        ExpectEqual(Heard.Count(line => line == "First bell"), 32, "endless: the first node was told 32 times");
        ExpectEqual(Heard.Count(line => line == "Second bell"), 32, "endless: the second node was told 32 times");
        ExpectEqual(Heard.Count(line => line == "sent bell 1"), 64, "endless: stopped after 64 inside each other");
        Heard.Clear();
        first.Reaction = null;
        second.Reaction = null;
        ExpectEqual(SceneNotificationServer.SendToAll(notification: bell), 2, "endless: a normal one is sent afterwards");
        ExpectEqual(TakeHeard(), "First bell, Second bell, sent bell 2", "endless: a normal one arrives afterwards");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-16.</summary>
    private async Task TestPaused()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "paused/night");
        BuildVillage(new Node());
        AddNode(_village, "A", new Receiver());
        AddNode(_village, "B", new Receiver());

        GetTree().Paused = true;
        ExpectEqual(SceneNotificationServer.SendToAll(notification: night, nodesPerFrame: 1), 2, "paused: returns all chosen nodes");
        ExpectEqual(TakeHeard(), "A night", "paused: the first one at once");
        await NextFrame();
        ExpectEqual(TakeHeard(), "B night, sent night 2", "paused: spreading goes on");
        GetTree().Paused = false;
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-18. Not with await Task.Run(): the calls could already be done after the await.</summary>
    private async Task TestThread()
    {
        if (!OS.HasFeature("threads"))
        {
            GD.Print("  SKIP  thread (this build has no threads)");
            _finished++;
            return;
        }
        int night = SceneNotificationServer.RegisterNotification(name: "thread/night");
        var onMainThread = new List<bool>();
        BuildVillage(new Node());
        Receiver lamp = AddNode(_village, "Lamp", new Receiver());
        Receiver bird = AddNode(_village, "Bird", new Receiver());
        lamp.AddToGroup("thread_shops");
        foreach (Receiver receiver in new[] { lamp, bird })
            receiver.Reaction = _ => onMainThread.Add(OS.GetThreadCallerId() == OS.GetMainThreadId());

        var told = new List<int>();
        var thread = new System.Threading.Thread(() =>
        {
            told.Add(SceneNotificationServer.SendToAll(notification: night));
            told.Add(SceneNotificationServer.SendToSubtree(root: bird, notification: night));
            told.Add(SceneNotificationServer.SendToGroup(group: "thread_shops", notification: night));
            told.Add(SceneNotificationServer.SendToType(type: "Node", notification: night));
        });
        thread.Start();
        thread.Join();
        ExpectEqual(string.Join(", ", told), "0, 0, 0, 0", "thread: every call returns 0");
        ExpectEqual(TakeHeard(), "", "thread: nobody is told yet");
        await NextFrame();
        ExpectEqual(TakeHeard(), "Lamp night, Bird night, sent night 2, Bird night, sent night 1, Lamp night, sent night 1, Lamp night, Bird night, sent night 2", "thread: all are told in the order of the calls");
        ExpectEqual(onMainThread.Count(isMain => isMain), 6, "thread: told on the main thread");
        ExpectEqual(onMainThread.Count(isMain => !isMain), 0, "thread: never told on another thread");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-19: an empty name.</summary>
    private void TestWrongNames()
    {
        ExpectEqual(Quietly(() => SceneNotificationServer.RegisterNotification(name: "")), -1, "wrong name: an empty name gives -1");
        Expect(!SceneNotificationServer.HasNotification(name: ""), "wrong name: an empty name is not taken");
        _finished++;
    }

    /// <summary>REQ-19: a wrong number of the notification or of the nodes per frame.</summary>
    private void TestWrongCalls()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "wrong/night");
        BuildVillage(new Receiver());
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToAll(notification: 2000000000)), 0, "wrong call: a number that was never given out");
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToAll(notification: (int)NotificationReady)), 0, "wrong call: a number of Godot");
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToAll(notification: night, nodesPerFrame: -1)), 0, "wrong call: -1 nodes per frame");
        ExpectEqual(TakeHeard(), "", "wrong call: nobody is told, no signal");
        ExpectEqual(SceneNotificationServer.SendToAll(notification: night), 1, "wrong call: the right call reaches the node");
        ExpectEqual(TakeHeard(), "Village night, sent night 1", "wrong call: the right call arrives");
        _village.Free();
        _finished++;
    }

    /// <summary>REQ-19: a target that does not exist.</summary>
    private void TestWrongTargets()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "nowhere/night");
        BuildVillage(new Receiver());
        var outside = new Receiver();
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToGroup(group: "", notification: night)), 0, "wrong target: an empty group");
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToType(type: "", notification: night)), 0, "wrong target: an empty class");
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToType(type: "Anmial", notification: night)), 0, "wrong target: an unknown class");
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToSubtree(root: null, notification: night)), 0, "wrong target: null");
        ExpectEqual(Quietly(() => SceneNotificationServer.SendToSubtree(root: outside, notification: night)), 0, "wrong target: a node outside the scene tree");
        ExpectEqual(TakeHeard(), "", "wrong target: nobody is told, no signal");
        ExpectEqual(SceneNotificationServer.SendToSubtree(root: _village, notification: night), 1, "wrong target: the right call reaches the node");
        ExpectEqual(TakeHeard(), "Village night, sent night 1", "wrong target: the right call arrives");
        outside.Free();
        _village.Free();
        _finished++;
    }

    /// <summary>The class page: the number also works with Godot's own calls.</summary>
    private void TestGodotCalls()
    {
        int night = SceneNotificationServer.RegisterNotification(name: "godot/night");
        BuildVillage(new Receiver());
        Node lamp = AddNode(_village, "Lamp", new Receiver());
        lamp.AddToGroup("godot_shops");
        _village.PropagateNotification(night);
        ExpectEqual(TakeHeard(), "Village night, Lamp night", "Godot: propagate_notification() takes the number");
        GetTree().NotifyGroup("godot_shops", night);
        ExpectEqual(TakeHeard(), "Lamp night", "Godot: notify_group() takes the number");
        _village.Free();
        _finished++;
    }

    private void OnNotificationSent(long notification, long nodeCount)
        => Heard.Add($"sent {ShortName((int)notification)} {nodeCount}");

    /// <summary>Called by every receiver. The numbers of Godot come here too, also while the node is created and freed.</summary>
    private static void Hear(Node node, int what, Action<string> reaction)
    {
        if (what < SceneNotificationServer.FirstNotification)
            return;
        string notificationName = ShortName(what);
        Heard.Add($"{node.Name} {notificationName}");
        reaction?.Invoke(notificationName);
    }

    /// <summary>"night" of "order/night": every test function has its own names.</summary>
    private static string ShortName(int notification)
        => SceneNotificationServer.GetNotificationName(notification: notification).ToString().GetFile();

    private static string TakeHeard()
    {
        string text = string.Join(", ", Heard);
        Heard.Clear();
        return text;
    }

    /// <summary>Below this node, not below the root: that one is busy in _Ready().</summary>
    private void BuildVillage(Node root)
    {
        Heard.Clear();
        _village = AddNode(this, "Village", root);
    }

    private static T AddNode<T>(Node parent, string nodeName, T node) where T : Node
    {
        node.Name = nodeName;
        parent.AddChild(node);
        return node;
    }

    /// <summary>The server tells the nodes of a frame before the timers run, so one call is exactly one portion.</summary>
    private async Task NextFrame() => await ToSignal(GetTree().CreateTimer(0.0), SceneTreeTimer.SignalName.Timeout);

    /// <summary>For a call that reports an error on purpose. FAIL lines are errors too, so they are on again right after it.</summary>
    private static int Quietly(Func<int> action)
    {
        Engine.PrintErrorMessages = false;
        int result = action();
        Engine.PrintErrorMessages = true;
        return result;
    }

    private partial class Receiver : Node
    {
        public Action<string> Reaction;

        public override void _Notification(int what) => Hear(this, what, Reaction);
    }

    private partial class Receiver2D : Node2D
    {
        public override void _Notification(int what) => Hear(this, what, null);
    }

    private partial class Silent : Node
    {
    }

    /// <summary>Of the own class. It inherits _Ready(), which would run all tests again.</summary>
    private partial class Animal : Test
    {
        public override void _Ready()
        {
        }

        public override void _Notification(int what) => Hear(this, what, null);
    }

    private partial class Cow : Animal
    {
    }
}
