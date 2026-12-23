using System.Diagnostics;
using Godot;
using Stopwatch = Godot.Stopwatch;  // 8. Work next to .NET in C#

namespace TruelyInteractive.MeasuringCode;

/// <summary>
/// Minimal example of Measuring Code: a level that loads slowly, the snippets of the wiki guide in order. Same as scripts/gd/Example.gd.
/// With a window it stays open: M starts and ends a measurement, Esc cancels it, Enter switches between the fast and the slow path search.
/// </summary>
public partial class Example : Node2D
{
    private static readonly Color Grass = new Color("5b7a52");
    private static readonly Color Outline = new Color("32432d");
    private static readonly Color EnemyColor = new Color("a14b4b");
    private static readonly Color Wall = new Color("3d4652");
    private static readonly Color House = new Color("8a6a3c");
    private static readonly Color Path = new Color("f3e3a0");
    private static readonly Color Slow = new Color("ffd45c");

    private static readonly Rect2[] FewWalls = [new Rect2(180, 120, 40, 150), new Rect2(330, 40, 40, 150)];
    private static readonly Rect2[] ManyWalls = [new Rect2(150, 110, 36, 170), new Rect2(235, 50, 36, 160), new Rect2(320, 110, 36, 170), new Rect2(405, 60, 36, 150)];
    private static readonly Vector2[] ShortPath = [new Vector2(88, 202), new Vector2(160, 90), new Vector2(260, 90), new Vector2(300, 230), new Vector2(390, 230), new Vector2(430, 75), new Vector2(484, 75)];
    private static readonly Vector2[] LongPath = [new Vector2(90, 202), new Vector2(125, 80), new Vector2(201, 80), new Vector2(213, 245), new Vector2(292, 245), new Vector2(300, 80), new Vector2(372, 80), new Vector2(385, 235), new Vector2(452, 235), new Vector2(461, 119), new Vector2(481, 89)];

    private sealed class Enemy(Vector2 position)
    {
        public Vector2 Position { get; } = position;

        public void FindPath() => OS.DelayUsec(usec: 600);

        public void DrawPath() => OS.DelayUsec(usec: 2000);
    }

    private Rect2[] _walls = [];
    private Enemy[] _enemies = [];
    private readonly Godot.Stopwatch _keyStopwatch = new();
    private readonly Godot.Stopwatch _pathStopwatch = new();
    private Label _label;

    public override async void _Ready()
    {
        _label = GetNode<Label>(path: "Overlay/PathTime");
        InputMap.AddAction(action: "measure");
        InputMap.ActionAddEvent(action: "measure", @event: new InputEventKey { Keycode = Key.M });

        MeasureLevel();
        MeasureParts();
        MeasureOneCall();
        MeasureShortCode();
        CompareTwoWays();

        if (DisplayServer.GetName() != "headless")
        {
            return;  // The level stays open.
        }
        Press(keycode: Key.M);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        Press(keycode: Key.M);
        Press(keycode: Key.Escape);
        GD.Print("After Esc: ", _keyStopwatch);
        GD.Print("Overlay: ", _label.Text);
        WorkNextToNet();
        GetTree().Quit();
    }

    // 1. How long does the level take?
    private void MeasureLevel()
    {
        Godot.Stopwatch stopwatch = Godot.Stopwatch.StartNew();
        BuildMap();
        PlaceEnemies();
        stopwatch.Stop();
        GD.Print("Level: ", stopwatch);  // Level: 00:00:00.223400
    }

    // 2. Which part is slow?
    private void MeasureParts()
    {
        Godot.Stopwatch stopwatch = Godot.Stopwatch.StartNew();
        BuildMap();
        Godot.TimeSpan mapTime = stopwatch.Elapsed;
        PlaceEnemies();
        Godot.TimeSpan enemyTime = stopwatch.Elapsed - mapTime;
        GD.Print($"Map: {mapTime.TotalMilliseconds:F1} ms");        // Map: 182.4 ms
        GD.Print($"Enemies: {enemyTime.TotalMilliseconds:F1} ms");  // Enemies: 41.0 ms
    }

    // 3. Measure only one call in a loop
    private void MeasureOneCall()
    {
        var stopwatch = new Godot.Stopwatch();
        foreach (Enemy enemy in _enemies)
        {
            stopwatch.Start();
            enemy.FindPath();
            stopwatch.Stop();
            enemy.DrawPath();  // not measured
        }
        GD.Print("All paths: ", stopwatch);
    }

    // 4. Measure very short code
    private static void MeasureShortCode()
    {
        const int Runs = 10000;

        Godot.Stopwatch stopwatch = Godot.Stopwatch.StartNew();
        for (int i = 0; i < Runs; i++)
        {
            GetDamage();
        }
        stopwatch.Stop();
        GD.Print(stopwatch.Elapsed.TotalMicroseconds / (double)Runs, " microseconds per call");
    }

    // 5. Compare two ways
    private static void CompareTwoWays()
    {
        Godot.Stopwatch stopwatch = Godot.Stopwatch.StartNew();
        FindPathOld();
        Godot.TimeSpan oldTime = stopwatch.Elapsed;
        stopwatch.Restart();
        FindPathNew();
        Godot.TimeSpan newTime = stopwatch.Elapsed;
        if (newTime < oldTime)
        {
            GD.Print("Faster by ", oldTime - newTime);
        }
    }

    // 6. Measure only when asked
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event.IsActionPressed(action: "measure"))
        {
            if (_keyStopwatch.IsRunning())
            {
                _keyStopwatch.Stop();
                GD.Print("Measured: ", _keyStopwatch);
            }
            else
            {
                _keyStopwatch.Restart();
            }
        }
        else if (@event.IsActionPressed(action: "ui_cancel"))
        {
            _keyStopwatch.Reset();  // stopped, 00:00:00
        }
        else if (@event.IsActionPressed(action: "ui_accept"))
        {
            _walls = _walls == FewWalls ? ManyWalls : FewWalls;
            QueueRedraw();
        }
    }

    // 7. Show it in the game
    public override void _Process(double delta)
    {
        _pathStopwatch.Restart();
        FindPaths();
        _pathStopwatch.Stop();
        _label.Text = $"Path search: {_pathStopwatch.Elapsed.TotalMilliseconds:F1} ms";
        // 16 ms is one frame at 60 images per second.
        _label.Modulate = _pathStopwatch.Elapsed > Godot.TimeSpan.FromMilliseconds(milliseconds: 16) ? Slow : Colors.White;
    }

    // 8. Work next to .NET in C#: with the line "using Stopwatch = ..." the short name is the one of Godot.
    private static void WorkNextToNet()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        System.Diagnostics.Stopwatch netStopwatch = System.Diagnostics.Stopwatch.StartNew();
        FindPathNew();
        GD.Print("Godot: ", stopwatch, ", .NET: ", netStopwatch.Elapsed.ToString());
        GD.Print("Process: ", Process.GetCurrentProcess().ProcessName);
    }

    // The level: the waiting times stand for real work.
    private void BuildMap()
    {
        OS.DelayUsec(usec: 182400);
        _walls = FewWalls;
        QueueRedraw();
    }

    private void PlaceEnemies()
    {
        OS.DelayUsec(usec: 41000);
        _enemies = [new Enemy(new Vector2(40, 180)), new Enemy(new Vector2(74, 180)), new Enemy(new Vector2(40, 214)), new Enemy(new Vector2(74, 214))];
    }

    private void FindPaths() => OS.DelayUsec(usec: _walls == FewWalls ? 2400 : 19700);

    private static void FindPathOld() => OS.DelayUsec(usec: 9000);

    private static void FindPathNew() => OS.DelayUsec(usec: 2000);

    private static int GetDamage() => 3 * 7;

    // As the player.
    private void Press(Key keycode)
    {
        GetViewport().PushInput(@event: new InputEventKey { Keycode = keycode, Pressed = true });
    }

    public override void _Draw()
    {
        DrawRect(rect: GetViewportRect(), color: Grass);
        float zoom = GetViewportRect().Size.X / 560.0f;
        DrawSetTransform(position: Vector2.Zero, rotation: 0.0f, scale: new Vector2(zoom, zoom));
        foreach (Rect2 wall in _walls)
        {
            DrawRect(rect: wall, color: Wall);
        }
        Vector2[] path = _walls == FewWalls ? ShortPath : LongPath;
        for (int i = 0; i < path.Length - 1; i++)
        {
            DrawDashedLine(from: path[i], to: path[i + 1], color: Path, width: 4.0f, dash: 8.0f);
        }
        var house = new Rect2(484, 52, 44, 44);
        DrawRect(rect: house, color: House);
        DrawRect(rect: house, color: Outline, filled: false, width: 3.0f);
        foreach (Enemy enemy in _enemies)
        {
            DrawCircle(position: enemy.Position, radius: 13.0f, color: EnemyColor);
            DrawCircle(position: enemy.Position, radius: 13.0f, color: Outline, filled: false, width: 3.0f);
        }
    }
}
