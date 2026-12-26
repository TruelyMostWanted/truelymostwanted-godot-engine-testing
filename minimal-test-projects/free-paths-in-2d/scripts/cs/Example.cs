using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.FreePathsIn2D;

/// <summary>
/// Minimal example of Free Paths in 2D: the snippets of the wiki guide, in order. The script of the guard. Same as scripts/gd/Example.gd.
/// "Draw the roads", "One-way, slow and closed" and "Try a way" are editor-only: their result is resources/village_roads.tres.
/// Turn on "Visible Paths" in the Debug menu to see the roads. The yellow line is the way of the guard, drawn by this script.
/// </summary>
public partial class Example : Node2D
{
    // 7. Walk from level to level
    private readonly Dictionary<long, string> _levels = new() { [1] = "res://levels/gate.tscn", [5] = "res://levels/shop.tscn" };

    // 4. Let the guard walk
    [Export] public float Speed { get; set; } = 120.0f;

    private PathGraph2D _roads;
    private Marker2D _shop;
    private Queue<Vector2> _way = new();

    public override async void _Ready()
    {
        _roads = GetNode<PathGraph2D>(path: "../Roads");
        _shop = GetNode<Marker2D>(path: "../Shop");
        Vector2 home = GlobalPosition;
        FindWay();
        GD.Print("Way to the shop: ", string.Join(", ", _way));

        // 5. Close the bridge, when the guard is at the crossroads
        while (_way.Count > 2)
        {
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        }
        OnBridgeBroken();
        GD.Print("Bridge broken: ", string.Join(", ", _way));
        while (_way.Count > 0)
        {
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        }
        GD.Print("Guard at the shop: ", GlobalPosition);
        GD.Print("Way back: ", string.Join(", ", _roads.GetGlobalPath(from: _shop.GlobalPosition, to: home)));
        GlobalPosition = home;
        OnBridgeRepaired();
        GD.Print("Bridge repaired: ", string.Join(", ", _way));

        // 6. If there is no way
        _roads.SetPointDisabled(id: 3);
        _roads.SetPointDisabled(id: 4);
        _roads.SetPointDisabled(id: 6);
        GD.Print("No way: ", string.Join(", ", _roads.GetGlobalPath(from: GlobalPosition, to: _shop.GlobalPosition)));
        Vector2[] way = _roads.GetGlobalPath(from: GlobalPosition, to: _shop.GlobalPosition, allowPartialPath: true);
        GD.Print("As far as possible: ", string.Join(", ", way));
        _way = new Queue<Vector2>(collection: way);
        while (_way.Count > 0)
        {
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        }
        _roads.SetPointDisabled(id: 3, disabled: false);
        _roads.SetPointDisabled(id: 6, disabled: false);

        // 7. Walk from level to level, the bridge is still closed
        GD.Print("Next levels after the crossroads: ", string.Join(", ", GetNextLevels(current: 2)));
        GD.Print("Level of the shop: ", _levels[5]);

        // 8. Build a graph by script
        BuildRoad(positions: [new Vector2(x: 96, y: 480), new Vector2(x: 288, y: 480), new Vector2(x: 672, y: 320)]);
        GD.Print("Way on the new road: ", string.Join(", ", _roads.GetGlobalPath(from: new Vector2(x: 96, y: 480), to: _shop.GlobalPosition)));
        GetTree().Quit();
    }

    // 4. Let the guard walk
    public void FindWay()
    {
        _way = new Queue<Vector2>(collection: _roads.GetGlobalPath(from: GlobalPosition, to: _shop.GlobalPosition));
    }

    public override void _Process(double delta)
    {
        QueueRedraw();
        if (_way.Count == 0)
        {
            return;
        }
        GlobalPosition = GlobalPosition.MoveToward(to: _way.Peek(), delta: Speed * (float)delta);
        if (GlobalPosition.IsEqualApprox(other: _way.Peek()))
        {
            _way.Dequeue();
        }
    }

    // 5. Close the bridge
    private void OnBridgeBroken()
    {
        _roads.SetPointDisabled(id: 4);
        FindWay();
    }

    private void OnBridgeRepaired()
    {
        _roads.SetPointDisabled(id: 4, disabled: false);
        FindWay();
    }

    // 7. Walk from level to level
    private List<long> GetNextLevels(long current)
    {
        var next = new List<long>();
        foreach (long id in _roads.Graph.GetPointConnections(id: current))
        {
            if (!_roads.IsPointDisabled(id: id))
            {
                next.Add(item: id);
            }
        }
        return next;
    }

    // 8. Build a graph by script
    private void BuildRoad(Vector2[] positions)
    {
        var graph = new WaypointGraph2D();
        long last = -1;
        foreach (Vector2 point in positions)
        {
            long id = graph.AddPoint(position: point);
            if (last != -1)
            {
                graph.ConnectPoints(id: last, toId: id);
            }
            last = id;
        }
        _roads.Graph = graph;
    }

    // The yellow way in front of the guard, and the guard himself
    public override void _Draw()
    {
        if (_way.Count > 0)
        {
            var line = new List<Vector2> { Vector2.Zero };
            foreach (Vector2 place in _way)
            {
                line.Add(item: ToLocal(globalPoint: place));
            }
            DrawPolyline(points: line.ToArray(), color: Colors.Black, width: 7.0f);
            DrawPolyline(points: line.ToArray(), color: new Color(r: 1.0f, g: 0.84f, b: 0.29f), width: 4.0f);
        }
        DrawRect(rect: new Rect2(x: -8, y: -18, width: 16, height: 22), color: new Color(r: 0.7f, g: 0.2f, b: 0.2f));
        DrawCircle(position: new Vector2(x: 0, y: -24), radius: 7.0f, color: new Color(r: 0.95f, g: 0.8f, b: 0.65f));
    }
}
