using Godot;

namespace TruelyInteractive.BroadcastEvents;

/// <summary>Minimal example of Broadcast Events: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Control
{
    private int _points;
    private StringName _eventName;
    private int _left;
    private int _count;

    public override async void _Ready()
    {
        // The senders are plain nodes, the circles on the screen stay when a sender is freed.
        var goblin = GetNode<Node>(path: "Enemies/Goblin");
        var orc = GetNode<Node>(path: "Enemies/Orc");
        var boss = GetNode<Node>(path: "Enemies/Troll");
        var otherTroll = GetNode<Node>(path: "Enemies/OtherTroll");

        // Step 2: listen to an event.
        var listener = Callable.From<GodotObject, StringName, int>(action: OnEnemyDefeated);
        EventServer.AddListener(@event: "enemy/defeated", listener: listener);

        // Step 3: listen to one sender, to one event and to everything it sends.
        listener = Callable.From<GodotObject, StringName, int>(action: OnHealthChanged);
        EventServer.AddListener(@event: "boss/health_changed", listener: listener, sender: boss);
        listener = Callable.From<GodotObject, StringName, Variant>(action: OnBossEvent);
        EventServer.AddSenderListener(sender: boss, listener: listener);

        // Step 4: hear everything.
        EventServer.EventEmitted += OnEventEmitted;

        // Step 5: wait for an event from a file, here with the text of the file.
        Start(data: Json.ParseString(jsonString: "{\"event\": \"enemy/defeated\", \"count\": 3}").AsGodotDictionary());

        // Step 1: send events. The bar ignores the other troll.
        EventServer.Emit(sender: this, @event: "wave/started", payload: 1);
        await Pause();
        EventServer.Emit(sender: otherTroll, @event: "boss/health_changed", payload: 50);
        await Pause();
        EventServer.Emit(sender: boss, @event: "boss/health_changed", payload: 140);
        await Pause();
        Die(enemy: goblin);
        await Pause();
        Die(enemy: orc);
        await Pause();
        EventServer.Emit(sender: boss, @event: "boss/health_changed", payload: 0);
        Die(enemy: boss);
        await Pause();

        // Step 8: send from a thread. The scene of this example stands for the level.
        listener = Callable.From<GodotObject, StringName, PackedScene>(action: OnLevelLoaded);
        EventServer.AddListener(@event: "level/loaded", listener: listener);
        WorkerThreadPool.AddTask(action: Callable.From(action: () =>
        {
            var level = GD.Load(path: "res://broadcast-events/scenes/example_cs.tscn");
            EventServer.Emit(sender: null, @event: "level/loaded", payload: level);
        }));
    }

    public override void _ExitTree()
    {
        EventServer.EventEmitted -= OnEventEmitted;
    }

    /// <summary>Waits one second, so that each change can be seen. Without a window it does not wait.</summary>
    private SignalAwaiter Pause()
    {
        var seconds = DisplayServer.GetName() == "headless" ? 0.0 : 1.0;
        return ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);
    }

    // Step 1: the enemy sends its points.
    private void Die(Node enemy)
    {
        EventServer.Emit(sender: enemy, @event: "enemy/defeated", payload: 10);
        enemy.QueueFree();
    }

    // Step 2: add the points and fade the circle of the enemy.
    private void OnEnemyDefeated(GodotObject sender, StringName eventName, int payload)
    {
        _points += payload;
        GetNode<Label>(path: "Score/Points").Text = _points.ToString();
        GetNode<Control>(path: ((Node)sender).Name.ToString()).Modulate = new Color(r: 1, g: 1, b: 1, a: 0.25f);
    }

    // Step 3: the bar follows its own troll.
    private void OnHealthChanged(GodotObject sender, StringName eventName, int payload)
    {
        GetNode<ProgressBar>(path: "Boss/Bar").Value = payload;
        GetNode<Label>(path: "Boss/Health").Text = $"{payload} / 200";
    }

    private void OnBossEvent(GodotObject sender, StringName eventName, Variant payload)
    {
        GD.Print("boss: ", eventName, " ", payload);
    }

    // Step 4: print every event and show two of them in the message line.
    private void OnEventEmitted(GodotObject sender, StringName eventName, Variant payload)
    {
        GD.Print(eventName, " ", payload);
        if (eventName == "wave/started")
        {
            GetNode<Label>(path: "Message").Text = $"Wave {payload}";
        }
        else if (eventName == "enemy/defeated")
        {
            GetNode<Label>(path: "Message").Text = $"{((Node)sender).Name} defeated, {payload} points";
        }
    }

    // Step 5: the script does not have to know the name of the event.
    public void Start(Godot.Collections.Dictionary data)
    {
        _eventName = data["event"].AsStringName();
        _left = data["count"].AsInt32();
        _count = _left;
        var listener = Callable.From<GodotObject, StringName, Variant>(action: OnEvent);
        EventServer.AddListener(@event: _eventName, listener: listener);
    }

    private void OnEvent(GodotObject sender, StringName eventName, Variant payload)
    {
        _left--;
        GetNode<Label>(path: "Quest/Progress").Text = $"{_count - _left} of {_count}";
        if (_left == 0)
        {
            var listener = Callable.From<GodotObject, StringName, Variant>(action: OnEvent);
            EventServer.RemoveListener(@event: _eventName, listener: listener);
            EventServer.Emit(sender: this, @event: "quest/advanced");
        }
    }

    private void OnLevelLoaded(GodotObject sender, StringName eventName, PackedScene payload)
    {
        GD.Print("main thread: ", OS.GetThreadCallerId() == OS.GetMainThreadId(), " ", payload != null);
        // Step 9: remove all listeners of an object, as for one that goes back into a pool.
        // Here all listeners belong to this node, so it removes its own. The signal of step 4 stays connected.
        GD.Print("removed: ", EventServer.RemoveAllListeners(@object: this));
        // The other troll is still there. Nobody counts its points any more.
        EventServer.Emit(sender: GetNode<Node>(path: "Enemies/OtherTroll"), @event: "enemy/defeated", payload: 10);
        GD.Print("points: ", _points);
        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
    }
}
