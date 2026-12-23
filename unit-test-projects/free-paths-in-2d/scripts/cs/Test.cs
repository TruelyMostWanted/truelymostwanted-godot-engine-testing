using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using Dictionary = Godot.Collections.Dictionary;

namespace TruelyInteractive.FreePathsIn2D;

/// <summary>
/// Test of Free Paths in 2D (PathGraph2D, WaypointGraph2D), one method for each requirement.
/// Same tests as scripts/gd/Test.gd. The names for C++ are only checked there.
/// </summary>
public partial class Test : FeatureTest
{
    private const string VillagePath = "res://resources/village_roads.tres";
    private static readonly Vector2 Gate = new(96, 320);
    private static readonly Vector2 Crossroads = new(288, 320);
    private static readonly Vector2 Cliff = new(288, 160);
    private static readonly Vector2 Bridge = new(480, 320);
    private static readonly Vector2 Shop = new(672, 320);
    private static readonly Vector2 Ford = new(480, 480);
    // Beside the road from the gate to the crossroads. The nearest place of the road is Roadside.
    private static readonly Vector2 Guard = new(150, 350);
    private static readonly Vector2 Roadside = new(150, 320);

    /// <summary>Collects the messages of the errors and warnings, from any thread.</summary>
    private partial class ErrorCatcher : Logger
    {
        public List<string> Messages { get; } = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (Messages)
            {
                Messages.Add(string.IsNullOrEmpty(rationale) ? code : rationale); // A warning has its text in code.
            }
        }
    }

    protected override Task RunTests()
    {
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        TestOneWay();
        TestSlowPoint();
        TestClosedPoint();
        TestSavedGraph();
        TestNumbers();
        TestWayBetweenPositions();
        TestNearestPlace();
        TestNoWay();
        TestCloseAndOpen();
        TestSharedFile();
        TestMovedNode();
        TestBuildByScript();
        OS.RemoveLogger(catcher);
        ExpectEqual(string.Join("; ", catcher.Messages), "", "no error and no warning in all checks");
        return Task.CompletedTask;
    }

    /// <summary>A copy of the village, so that no check changes the file of the next one.</summary>
    private static WaypointGraph2D Village() => (WaypointGraph2D)GD.Load<WaypointGraph2D>(VillagePath).Duplicate();

    /// <summary>A node in the scene tree. The check frees it.</summary>
    private PathGraph2D Roads(WaypointGraph2D graph)
    {
        var roads = new PathGraph2D { Name = "Roads", Graph = graph };
        AddChild(roads);
        return roads;
    }

    private void ExpectWay(Vector2[] way, Vector2[] expected, string message)
    {
        bool same = way.Length == expected.Length && way.Zip(expected).All(pair => pair.First.IsEqualApprox(pair.Second));
        Expect(same, $"{message} (expected {string.Join(", ", expected)}, got {string.Join(", ", way)})");
    }

    private void ExpectIds(long[] ids, long[] expected, string message)
        => ExpectEqual(string.Join(", ", ids), string.Join(", ", expected), message);

    /// <summary>The saved data as text, because a Dictionary of C# compares only the reference.</summary>
    private static string Data(WaypointGraph2D graph) => GD.VarToStr(graph.Get("_data"));

    private void TestOneWay()
    {
        var village = Village();
        Expect(village.ArePointsConnected(1, 2, false), "REQ-5: from the gate to the crossroads");
        Expect(village.ArePointsConnected(2, 1, false), "REQ-5: and back");
        Expect(village.ArePointsConnected(3, 5, false), "REQ-5: from the cliff down to the shop");
        Expect(!village.ArePointsConnected(5, 3, false), "REQ-5: not up again");
        Expect(village.ArePointsConnected(5, 3), "REQ-5: connected in any direction");
        var roads = Roads(village);
        ExpectWay(roads.GetGlobalPath(Cliff, Shop), [Cliff, Shop], "REQ-5: the way jumps down");
        ExpectWay(roads.GetGlobalPath(Shop, Cliff), [Shop, Bridge, Crossroads, Cliff], "REQ-5: the way back goes around");
        roads.Free();
    }

    private void TestSlowPoint()
    {
        var village = Village();
        var roads = Roads(village);
        ExpectEqual(village.GetPointWeightScale(6), 3.0f, "REQ-6: the ford is slow");
        village.SetPointDisabled(4);
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Cliff, Shop], "REQ-6: the way avoids the slow ford");
        village.SetPointWeightScale(6, 1.0f);
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Ford, Shop], "REQ-6: with the normal weight the ford is the shortest way");
        roads.Free();
    }

    private void TestClosedPoint()
    {
        var village = Village();
        var roads = Roads(village);
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Bridge, Shop], "REQ-7: the open bridge is the shortest way");
        village.SetPointDisabled(4);
        Expect(village.IsPointDisabled(4), "REQ-7: the bridge is closed in the graph");
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Cliff, Shop], "REQ-7: closed bridge, the way takes the cliff");
        ExpectWay(roads.GetGlobalPath(Shop, Gate), [Shop, Ford, Crossroads, Gate], "REQ-7: the way back takes the ford");
        ExpectWay(roads.GetGlobalPath(Bridge, Gate), [Bridge, Crossroads, Gate], "REQ-7: a unit walks off the closed bridge");
        roads.Free();
    }

    private void TestSavedGraph()
    {
        var expected = new Dictionary
        {
            ["connections"] = new int[] { 1, 2, 2, 3, 2, 4, 4, 5, 2, 6, 6, 5 },
            ["disabled"] = System.Array.Empty<int>(),
            ["ids"] = new int[] { 1, 2, 3, 4, 5, 6 },
            ["next_id"] = 7,
            ["one_way_connections"] = new int[] { 3, 5 },
            ["positions"] = new Vector2[] { Gate, Crossroads, Cliff, Bridge, Shop, Ford },
            ["weight_scales"] = new float[] { 1, 1, 1, 1, 1, 3 },
        };
        ExpectEqual(Data(GD.Load<WaypointGraph2D>(VillagePath)), GD.VarToStr(expected), "REQ-8: village_roads.tres has the points and connections of the guide");

        var village = Village();
        village.SetPointDisabled(4);
        string saved = Data(village);
        ExpectEqual(ResourceSaver.Save(village, "user://roads.tres"), Error.Ok, "REQ-8: save the graph in a file of its own");
        var fromFile = ResourceLoader.Load<WaypointGraph2D>("user://roads.tres", "", ResourceLoader.CacheMode.Ignore);
        ExpectEqual(Data(fromFile), saved, "REQ-8: the file comes back the same");

        var roads = Roads(village);
        var scene = new PackedScene();
        ExpectEqual(scene.Pack(roads), Error.Ok, "REQ-8: pack the scene");
        roads.Free();
        ExpectEqual(ResourceSaver.Save(scene, "user://roads.tscn"), Error.Ok, "REQ-8: save the graph in the scene");
        var fromScene = ResourceLoader.Load<PackedScene>("user://roads.tscn", "", ResourceLoader.CacheMode.Ignore);
        var loaded = fromScene.Instantiate<PathGraph2D>();
        ExpectEqual(Data(loaded.Graph), saved, "REQ-8: the scene comes back the same");
        loaded.Free();
        DirAccess.RemoveAbsolute("user://roads.tres");
        DirAccess.RemoveAbsolute("user://roads.tscn");
    }

    private void TestNumbers()
    {
        var village = Village();
        village.RemovePoint(4);
        ExpectIds(village.GetPointIds(), [1, 2, 3, 5, 6], "REQ-9: the other points keep their numbers");
        ExpectEqual(village.GetPointPosition(5), Shop, "REQ-9: number 5 is still the shop");
        ExpectEqual(village.AddPoint(Bridge), 7L, "REQ-9: a new point gets a new number");
        village.RemovePoint(7);
        var copy = (WaypointGraph2D)village.Duplicate();
        ExpectEqual(copy.AddPoint(Bridge), 8L, "REQ-9: a copy does not use the number of a deleted point");
        village.Clear();
        ExpectEqual(village.GetPointCount(), 0L, "REQ-9: clear() removes all points");
        ExpectEqual(village.AddPoint(Gate), 8L, "REQ-9: also after clear() the number is new");
    }

    private void TestWayBetweenPositions()
    {
        var roads = Roads(Village());
        ExpectWay(roads.GetGlobalPath(Guard, Shop), [Roadside, Crossroads, Bridge, Shop], "REQ-11: the way from the guard to the shop");
        roads.Free();
    }

    private void TestNearestPlace()
    {
        var roads = Roads(Village());
        ExpectWay(roads.GetGlobalPath(Guard, new Vector2(250, 300)), [Roadside, new Vector2(250, 320)], "REQ-12: straight along one road");
        ExpectWay(roads.GetGlobalPath(new Vector2(250, 300), Guard), [new Vector2(250, 320), Roadside], "REQ-12: and back");
        ExpectWay(roads.GetGlobalPath(new Vector2(400, 330), new Vector2(600, 330)), [new Vector2(400, 320), Bridge, new Vector2(600, 320)], "REQ-12: over the bridge without walking back first");
        roads.Free();
    }

    private void TestNoWay()
    {
        var roads = Roads(Village());
        roads.SetPointDisabled(3);
        roads.SetPointDisabled(4);
        roads.SetPointDisabled(6);
        ExpectWay(roads.GetGlobalPath(Guard, Shop), [], "REQ-13: without a way the result is empty");
        ExpectWay(roads.GetGlobalPath(Guard, Shop, true), [Roadside, Crossroads], "REQ-13: on request the way leads as far as possible");
        roads.Free();
    }

    private void TestCloseAndOpen()
    {
        var roads = Roads(Village());
        roads.SetPointDisabled(4);
        Expect(roads.IsPointDisabled(4), "REQ-14: the bridge is closed");
        Expect(roads.GetAstar().IsPointDisabled(4), "REQ-14: also in the search");
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Cliff, Shop], "REQ-14: the way takes the cliff");
        roads.SetPointDisabled(4, false);
        Expect(!roads.IsPointDisabled(4), "REQ-14: the bridge is open again");
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Bridge, Shop], "REQ-14: the way takes the bridge");

        roads.SetPointDisabled(4);
        var level = new PackedScene();
        ExpectEqual(level.Pack(roads), Error.Ok, "REQ-14: pack the level with the closed bridge");
        roads.Free();
        var restarted = level.Instantiate<PathGraph2D>();
        AddChild(restarted);
        Expect(!restarted.IsPointDisabled(4), "REQ-14: after a restart the bridge is open as drawn");
        restarted.Free();
    }

    private void TestSharedFile()
    {
        var village = Village();
        string drawn = Data(village);
        var first = Roads(village);
        var second = Roads(village);
        first.SetPointDisabled(4);
        Expect(first.IsPointDisabled(4), "REQ-15: closed for the first node");
        Expect(!second.IsPointDisabled(4), "REQ-15: open for the second node");
        ExpectWay(second.GetGlobalPath(Gate, Shop), [Gate, Crossroads, Bridge, Shop], "REQ-15: the second node still uses the bridge");
        Expect(!village.IsPointDisabled(4), "REQ-15: open in the graph");
        ExpectEqual(Data(village), drawn, "REQ-15: the graph is unchanged");
        first.Free();
        second.Free();
    }

    private void TestMovedNode()
    {
        var level = new Node2D { Position = new Vector2(500, -200) };
        AddChild(level);
        var roads = new PathGraph2D
        {
            Graph = Village(),
            Position = new Vector2(40, 30),
            RotationDegrees = 30,
            Scale = new Vector2(2, 2),
        };
        level.AddChild(roads);
        Vector2[] places = [Roadside, Crossroads, Bridge, Shop];
        Vector2[] expected = places.Select(roads.ToGlobal).ToArray();
        ExpectWay(roads.GetGlobalPath(roads.ToGlobal(Guard), roads.ToGlobal(Shop)), expected, "REQ-16: the way fits the moved, rotated and scaled node");
        level.Free();
    }

    private void TestBuildByScript()
    {
        var graph = new WaypointGraph2D();
        int changes = 0;
        graph.Changed += () => changes++;
        ExpectEqual(graph.AddPoint(Gate), 1L, "REQ-17: the first point is number 1");
        ExpectEqual(graph.AddPoint(Bridge), 2L, "REQ-17: the second point is number 2");
        ExpectEqual(graph.AddPoint(Ford, 3.0f), 3L, "REQ-17: a slow point");
        ExpectEqual(graph.GetPointWeightScale(1), 1.0f, "REQ-17: the weight is 1 by default");
        ExpectEqual(graph.GetPointWeightScale(3), 3.0f, "REQ-17: the weight of the slow point");
        graph.ConnectPoints(1, 2);
        graph.ConnectPoints(1, 3, false);
        ExpectEqual(changes, 5, "REQ-17: every change emits changed");
        ExpectIds(graph.GetPointConnections(1), [2, 3], "REQ-17: the neighbors of the first point");
        ExpectIds(graph.GetPointConnections(3), [], "REQ-17: no neighbor against the one-way direction");

        graph.DisconnectPoints(1, 2, false);
        ExpectIds(graph.GetPointConnections(1), [3], "REQ-17: one direction is removed");
        ExpectIds(graph.GetPointConnections(2), [1], "REQ-17: the other direction stays");
        graph.DisconnectPoints(1, 2);
        Expect(!graph.ArePointsConnected(1, 2), "REQ-17: the connection is removed");
        graph.SetPointPosition(3, Shop);
        ExpectEqual(graph.GetPointPosition(3), Shop, "REQ-17: a point is moved");
        graph.RemovePoint(2);
        Expect(!graph.HasPoint(2), "REQ-17: a point is removed");
        ExpectEqual(graph.GetPointCount(), 2L, "REQ-17: two points are left");

        var roads = Roads(graph);
        ExpectWay(roads.GetGlobalPath(Gate, Shop), [Gate, Shop], "REQ-17: a way on the graph of the script");
        graph.ConnectPoints(3, graph.AddPoint(Ford));
        ExpectWay(roads.GetGlobalPath(Gate, Ford), [Gate, Shop, Ford], "REQ-17: the node sees a later change");
        roads.Graph = Village();
        ExpectIds(roads.GetAstar().GetIdPath(1, 5), [1, 2, 4, 5], "REQ-17: the search has the numbers of the new graph");
        ExpectIds(roads.Graph.GetPointConnections(2), [1, 3, 4, 6], "REQ-17: the neighbors of the crossroads");
        roads.Free();
    }
}
