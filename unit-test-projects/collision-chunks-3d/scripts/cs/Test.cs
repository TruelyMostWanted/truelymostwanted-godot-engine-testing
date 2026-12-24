using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.CollisionChunks3d;

/// <summary>
/// Checks of Collision Chunks 3D, one method per requirement of the feature. Same checks as scripts/gd/Test.gd.
/// Every check runs with Jolt Physics and, in a second process, with GodotPhysics3D.
/// The blocks are cubes of 1 m. The level has 36 plates, 12 blocks, a door with a script and a round rock.
/// </summary>
public partial class Test : FeatureTest
{
    private const string BlockFile = "user://chunk_block_cs.tscn";
    private const string LevelFile = "user://chunk_level_cs.tscn";
    private const float Tolerance = 0.001f;

    private static readonly Vector3 Nothing = new Vector3(0, -100, 0);

    private readonly PackedScene _blockScene = GD.Load<PackedScene>("res://resources/block.tscn");
    private readonly PackedScene _levelScene = GD.Load<PackedScene>("res://resources/level.tscn");
    private readonly PackedScene _levelGroupsScene = GD.Load<PackedScene>("res://resources/level_groups.tscn");
    private readonly GDScript _otherEngine = GD.Load<GDScript>("res://scripts/gd/OtherEngine.gd");
    private Node3D _level;

    /// <summary>What the parts around the walls did.</summary>
    private record PartsResult(int MergedCount, string Clicks, Vector3 Lamp, int PolygonCount, Vector3[] Vertices);

    protected override async Task RunTests()
    {
        GD.Print($"== physics engine: {_otherEngine.Call("get_current")}");
        Func<Task>[] tests =
        [
            TestProperties, TestLevel, TestWindow, TestKinds, TestTagged, TestExceptions, TestShapes,
            TestTwoAreas, TestNeverMissing, TestChanges, TestNewWall, TestSameHits, TestPartsStillWork,
            TestOldColliders, TestThreads, TestGroups, TestGroupReasons, TestGroupKinds, TestFreedCollider,
        ];
        foreach (Func<Task> test in tests)
        {
            await StartLevel();
            await test();
        }
        _level.Free();
        RunOtherEngine();
    }

    /// <summary>An empty level. Everything after it happens before the next physics step.</summary>
    private async Task StartLevel()
    {
        _level?.Free();
        _level = new Node3D();
        AddChild(_level);
        await NextStep();
    }

    private async Task NextStep()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>The chunk is built before the next physics step, and the step hands its shapes over.</summary>
    private async Task Settle()
    {
        await NextStep();
        await NextStep();
    }

    private StaticBody3D AddBlock(Vector3 at, string group = "")
    {
        var block = _blockScene.Instantiate<StaticBody3D>();
        block.Position = at;
        if (group != "")
        {
            block.AddToGroup(group);
        }
        _level.AddChild(block);
        return block;
    }

    /// <summary>Three blocks side by side.</summary>
    private List<StaticBody3D> AddRow(float z, string group = "")
    {
        var row = new List<StaticBody3D>();
        for (int column = 0; column < 3; column++)
        {
            row.Add(AddBlock(new Vector3(column, 0, z), group));
        }
        return row;
    }

    private CollisionChunk3D AddChunk(params StringName[] groups)
    {
        var chunk = new CollisionChunk3D();
        chunk.Size = new Vector3(50, 50, 50);
        chunk.ColliderGroups = new Godot.Collections.Array<StringName>(groups);
        _level.AddChild(chunk);
        return chunk;
    }

    private static CollisionShape3D CreateBall()
    {
        var shape = new CollisionShape3D();
        shape.Shape = new SphereShape3D { Radius = 0.25f };
        return shape;
    }

    private Godot.Collections.Dictionary GetHit(Vector3 at)
    {
        var query = new PhysicsPointQueryParameters3D();
        query.Position = at;
        var hits = _level.GetWorld3D().DirectSpaceState.IntersectPoint(query, 1);
        return hits.Count == 0 ? new Godot.Collections.Dictionary() : hits[0];
    }

    private GodotObject Hit(Vector3 at) => GetHit(at).TryGetValue("collider", out Variant collider) ? collider.AsGodotObject() : null;

    private Rid HitRid(Vector3 at) => GetHit(at).TryGetValue("rid", out Variant rid) ? rid.AsRid() : default;

    private Vector3 Cast(Vector3 from, Vector3 to)
    {
        var query = PhysicsRayQueryParameters3D.Create(from, to);
        var hit = _level.GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.TryGetValue("position", out Variant position) ? position.AsVector3() : Nothing;
    }

    private static CollisionShape3D ShapeOf(Node wall) => wall.GetNode<CollisionShape3D>("CollisionShape3D");

    // REQ-23
    private Task TestProperties()
    {
        var chunk = new CollisionChunk3D();
        ExpectEqual(chunk.Enabled, true, "REQ-23: enabled by default");
        ExpectEqual(chunk.Size, new Vector3(20, 20, 20), "REQ-23: size by default");
        ExpectEqual(chunk.ColliderGroups.Count, 0, "REQ-23: collider_groups by default");
        chunk.ColliderGroups = new Godot.Collections.Array<StringName> { "wood" };
        chunk.ColliderGroups.Add("stone");
        ExpectEqual(chunk.ColliderGroups.Count, 1, "REQ-23: the returned list is a copy");
        ExpectEqual(chunk.GetMergedBodies().Count, 0, "REQ-23: nothing is merged outside the tree");
        chunk.Free();
        return Task.CompletedTask;
    }

    // REQ-1
    private async Task TestLevel()
    {
        Node level = _levelScene.Instantiate();
        _level.AddChild(level);
        var chunk = level.GetNode<CollisionChunk3D>("CollisionChunk3D");
        var door = level.GetNode<StaticBody3D>("Walls/Door");
        var rock = level.GetNode<StaticBody3D>("Walls/Rock");
        await ToSignal(chunk, CollisionChunk3D.SignalName.Baked);
        await Settle();
        ExpectEqual(chunk.GetMergedBodies().Count, 48, "REQ-1: all plates and blocks are merged");
        ExpectEqual(chunk.GetShapeCount(), 2, "REQ-1: two boxes are left, the floor and the wall");
        ExpectEqual(chunk.GetSkipReason(level.GetNode<StaticBody3D>("Walls/Plate1")), CollisionChunk3D.SkipReason.None, "REQ-1: no reason for a merged plate");
        ExpectEqual(Hit(new Vector3(0.4f, -0.1f, 0.4f)), chunk, "REQ-1: a hit on the floor returns the chunk");
        ExpectEqual(Hit(new Vector3(0.4f, 1.4f, -2.4f)), chunk, "REQ-1: a hit on the wall returns the chunk");
        ExpectEqual(chunk.GetSkipReason(door), CollisionChunk3D.SkipReason.Tagged, "REQ-5: the door has a script");
        ExpectEqual(Hit(new Vector3(-1.4f, 0.7f, 0.5f)), door, "REQ-5: the door is a body of its own");
        ExpectEqual(chunk.GetSkipReason(rock), CollisionChunk3D.SkipReason.Shape, "REQ-7: the rock is not a box");
        ExpectEqual(Hit(new Vector3(1.5f, 0.4f, 0.5f)), rock, "REQ-7: the rock is a body of its own");
        ExpectEqual(chunk.GetSkippedBodies().Count, 2, "REQ-1: only the door and the rock stay single");
    }

    // REQ-3
    private async Task TestWindow()
    {
        for (int x = 0; x < 5; x++)
        {
            for (int y = 0; y < 5; y++)
            {
                if (x is 0 or 4 || y is 0 or 4)
                {
                    AddBlock(new Vector3(x, y, 0));
                }
            }
        }
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetMergedBodies().Count, 16, "REQ-3: the wall with a window is merged");
        ExpectEqual(chunk.GetShapeCount(), 4, "REQ-3: one box per side of the window");
        ExpectEqual(Cast(new Vector3(2.1f, 2.1f, 5), new Vector3(2.1f, 2.1f, -5)), Nothing, "REQ-3: a ray through the window hits nothing");
        ExpectEqual(Cast(new Vector3(1.1f, 1.1f, 5), new Vector3(1.1f, 1.1f, -5)), Nothing, "REQ-3: the corner of the window is open too");
        Expect(Cast(new Vector3(0.1f, 2.1f, 5), new Vector3(0.1f, 2.1f, -5)) != Nothing, "REQ-3: a ray beside the window hits the wall");
    }

    // REQ-4
    private async Task TestKinds()
    {
        AddRow(0);
        var ice = new PhysicsMaterial();
        ice.Friction = 0.25f;
        ice.Bounce = 0.5f;
        foreach (StaticBody3D block in AddRow(1))
        {
            block.CollisionLayer = 3;
            block.CollisionMask = 4;
            block.PhysicsMaterialOverride = ice;
        }
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetShapeCount(), 2, "REQ-4: two kinds of walls do not mix");
        Rid plain = HitRid(new Vector3(0.1f, 0.1f, 0.1f));
        Rid slippery = HitRid(new Vector3(0.1f, 0.1f, 1.1f));
        ExpectEqual(PhysicsServer3D.BodyGetCollisionLayer(plain), 1u, "REQ-4: layer of the first kind");
        ExpectEqual(PhysicsServer3D.BodyGetCollisionLayer(slippery), 3u, "REQ-4: layer of the second kind");
        ExpectEqual(PhysicsServer3D.BodyGetCollisionMask(slippery), 4u, "REQ-4: mask of the second kind");
        ExpectEqual(PhysicsServer3D.BodyGetParam(plain, PhysicsServer3D.BodyParameter.Friction).AsSingle(), 1.0f, "REQ-4: friction of the first kind");
        ExpectEqual(PhysicsServer3D.BodyGetParam(slippery, PhysicsServer3D.BodyParameter.Friction).AsSingle(), 0.25f, "REQ-4: friction of the second kind");
        ExpectEqual(PhysicsServer3D.BodyGetParam(slippery, PhysicsServer3D.BodyParameter.Bounce).AsSingle(), 0.5f, "REQ-4: bounce of the second kind");
    }

    // REQ-5
    private async Task TestTagged()
    {
        AddRow(0);
        List<StaticBody3D> blocks = AddRow(1);
        blocks[0].SetMeta("damage", 3);
        blocks[1].NodeTags = 1;
        blocks[2].TreeExited += () => { };
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        string[] names = ["metadata", "a node tag", "a signal"];
        for (int i = 0; i < blocks.Count; i++)
        {
            ExpectEqual(chunk.GetSkipReason(blocks[i]), CollisionChunk3D.SkipReason.Tagged, $"REQ-5: reason of a wall with {names[i]}");
            ExpectEqual(Hit(new Vector3(i + 0.1f, 0.1f, 1.1f)), blocks[i], $"REQ-5: own collider of a wall with {names[i]}");
        }
        ExpectEqual(chunk.GetMergedBodies().Count, 3, "REQ-5: the others are merged");
    }

    // REQ-6
    private async Task TestExceptions()
    {
        List<StaticBody3D> row = AddRow(0);
        var player = new CharacterBody3D();
        player.AddChild(CreateBall());
        player.Position = new Vector3(0, 0, 2);
        _level.AddChild(player);
        player.AddCollisionExceptionWith(row[0]);
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(row[0]), CollisionChunk3D.SkipReason.Tagged, "REQ-6: reason of the wall with an exception");
        ExpectEqual(chunk.GetMergedBodies().Count, 2, "REQ-6: the others are merged");
        ExpectEqual(player.MoveAndCollide(new Vector3(0, 0, -4)), null, "REQ-6: the player passes the wall it has an exception for");
        Expect(player.Position.Z < -1.9f, "REQ-6: it is on the other side");
        player.Position = new Vector3(2, 0, 2);
        Expect(player.MoveAndCollide(new Vector3(0, 0, -4)) != null, "REQ-6: a merged wall stops the player");
    }

    // REQ-7
    private async Task TestShapes()
    {
        AddRow(0);
        List<StaticBody3D> blocks = AddRow(1);
        ShapeOf(blocks[0]).Shape = new CylinderShape3D();
        blocks[1].ConstantLinearVelocity = new Vector3(1, 0, 0);
        ShapeOf(blocks[2]).Disabled = true;
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(blocks[0]), CollisionChunk3D.SkipReason.Shape, "REQ-7: a round shape");
        ExpectEqual(chunk.GetSkipReason(blocks[1]), CollisionChunk3D.SkipReason.SurfaceVelocity, "REQ-7: a conveyor belt");
        ExpectEqual(chunk.GetSkipReason(blocks[2]), CollisionChunk3D.SkipReason.Disabled, "REQ-7: a switched-off shape");
        ExpectEqual(chunk.GetSkippedBodies().Count, 3, "REQ-7: all three are in the list");
        ExpectEqual(chunk.GetMergedBodies().Count, 3, "REQ-7: the others are merged");
    }

    // REQ-9
    private async Task TestTwoAreas()
    {
        var blocks = new List<StaticBody3D>();
        for (int x = 0; x < 6; x++)
        {
            blocks.Add(AddBlock(new Vector3(x, 0, 0)));
        }
        var first = new CollisionChunk3D();
        first.Position = new Vector3(1, 0, 0);
        first.Size = new Vector3(3, 3, 3);
        _level.AddChild(first);
        var second = new CollisionChunk3D();
        second.Position = new Vector3(3.5f, 0, 0);
        second.Size = new Vector3(4, 3, 3);
        _level.AddChild(second);
        await Settle();
        ExpectEqual(first.GetMergedBodies().Count, 3, "REQ-9: the first chunk has the wall in both areas");
        ExpectEqual(second.GetMergedBodies().Count, 3, "REQ-9: the second one has only the others");
        ExpectEqual(second.GetSkipReason(blocks[2]), CollisionChunk3D.SkipReason.OtherChunk, "REQ-9: the second one tells why");
        ExpectEqual(Hit(new Vector3(2.1f, 0.1f, 0.1f)), first, "REQ-9: a hit on the wall returns the first one");
        ExpectEqual(Hit(new Vector3(2.7f, 0.1f, 0.1f)), second, "REQ-9: its neighbor belongs to the second one");
    }

    // REQ-10
    private async Task TestNeverMissing()
    {
        AddRow(0);
        CollisionChunk3D chunk = AddChunk();
        await NextStep();
        Expect(Cast(new Vector3(1.1f, 5, 0.1f), new Vector3(1.1f, -5, 0.1f)) != Nothing, "REQ-10: a ray hits the wall in the first physics step");
        ExpectEqual(Hit(new Vector3(1.1f, 0.1f, 0.1f)), chunk, "REQ-10: it is merged by then");
        bool isSolid = true;
        for (int step = 0; step < 10; step++)
        {
            chunk.Enabled = !chunk.Enabled;
            await NextStep();
            isSolid = isSolid && Hit(new Vector3(1.1f, 0.1f, 0.1f)) != null;
        }
        Expect(isSolid, "REQ-10: solid in every step while the chunk is switched");
    }

    // REQ-11
    private async Task TestChanges()
    {
        List<StaticBody3D> row = AddRow(0);
        row.Add(AddBlock(new Vector3(3, 0, 0)));
        row.Add(AddBlock(new Vector3(4, 0, 0)));
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        row[4].Position = new Vector3(4, 5, 0);
        row[2].QueueFree();
        await Settle();
        ExpectEqual(Hit(new Vector3(4.1f, 0.1f, 0.1f)), null, "REQ-11: nothing is left where the moved wall was");
        ExpectEqual(Hit(new Vector3(4.1f, 5.1f, 0.1f)), row[4], "REQ-11: the moved wall is solid at its new place");
        ExpectEqual(chunk.GetSkipReason(row[4]), CollisionChunk3D.SkipReason.Changed, "REQ-11: reason of the moved wall");
        ExpectEqual(Cast(new Vector3(2.1f, 0.1f, 5), new Vector3(2.1f, 0.1f, -5)), Nothing, "REQ-11: a ray flies through the hole of the freed wall");
        ExpectEqual(Hit(new Vector3(1.1f, 0.1f, 0.1f)), chunk, "REQ-11: the neighbors stay merged");
        ExpectEqual(Hit(new Vector3(3.1f, 0.1f, 0.1f)), row[3], "REQ-11: a wall without neighbors has its own collider again");
    }

    // REQ-13
    private async Task TestNewWall()
    {
        AddRow(0);
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        StaticBody3D block = AddBlock(new Vector3(3, 0, 0));
        await Settle();
        ExpectEqual(Hit(new Vector3(3.1f, 0.1f, 0.1f)), block, "REQ-13: a new wall works at once");
        ExpectEqual(chunk.GetSkipReason(block), CollisionChunk3D.SkipReason.Outside, "REQ-13: it is new since the last build");
        chunk.Bake();
        await Settle();
        ExpectEqual(Hit(new Vector3(3.1f, 0.1f, 0.1f)), chunk, "REQ-13: bake() merges it");
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-13: still one box");
    }

    // REQ-14
    private async Task TestSameHits()
    {
        Node level = _levelScene.Instantiate();
        var chunk = level.GetNode<CollisionChunk3D>("CollisionChunk3D");
        chunk.Enabled = false;
        _level.AddChild(level);
        await Settle();
        ExpectEqual(chunk.GetShapeCount(), 0, "REQ-14: switched off, no merged box is left");
        ExpectEqual(Hit(new Vector3(0.4f, -0.1f, 0.4f)), level.GetNode("Walls/Plate22"), "REQ-14: switched off, a hit returns the plate");
        List<Vector3> singleHits = CastRays();
        Vector3 singleBall = await DropBall();

        chunk.Enabled = true;
        await Settle();
        ExpectEqual(chunk.GetShapeCount(), 2, "REQ-14: switched on, two boxes are left");
        List<Vector3> mergedHits = CastRays();
        float difference = 0;
        for (int i = 0; i < singleHits.Count; i++)
        {
            difference = Mathf.Max(difference, singleHits[i].DistanceTo(mergedHits[i]));
        }
        Expect(difference < Tolerance, $"REQ-14: {singleHits.Count} rays hit the same points, less than 1 mm apart");
        Vector3 mergedBall = await DropBall();
        Expect(singleBall.DistanceTo(mergedBall) < Tolerance, "REQ-14: a ball falls to the same place");

        chunk.Free();
        await Settle();
        ExpectEqual(Hit(new Vector3(0.4f, -0.1f, 0.4f)), level.GetNode("Walls/Plate22"), "REQ-14: the same with the chunk deleted");
    }

    /// <summary>Rays from above and from the front, also beside the level.</summary>
    private List<Vector3> CastRays()
    {
        var hits = new List<Vector3>();
        for (int x = 0; x < 14; x++)
        {
            for (int i = 0; i < 14; i++)
            {
                var at = new Vector3(x * 0.5f - 3.25f, i * 0.25f - 0.6f, i * 0.5f - 3.25f);
                hits.Add(Cast(new Vector3(at.X, 5, at.Z), new Vector3(at.X, -5, at.Z)));
                hits.Add(Cast(new Vector3(at.X, at.Y, 5), new Vector3(at.X, at.Y, -5)));
            }
        }
        return hits;
    }

    /// <summary>Returns where the ball lies after one second.</summary>
    private async Task<Vector3> DropBall()
    {
        var ball = new RigidBody3D();
        ball.AddChild(CreateBall());
        ball.Position = new Vector3(0.5f, 1, 1.5f);
        _level.AddChild(ball);
        for (int step = 0; step < 60; step++)
        {
            await NextStep();
        }
        Vector3 place = ball.Position;
        ball.Free();
        return place;
    }

    // REQ-15
    private async Task TestPartsStillWork()
    {
        PartsResult single = await UseParts(false);
        await StartLevel();
        PartsResult merged = await UseParts(true);
        ExpectEqual(single.MergedCount, 0, "REQ-15: the first run is without merged walls");
        ExpectEqual(merged.MergedCount, 7, "REQ-15: walls with a joint and without clicks are merged");
        ExpectEqual(single.Clicks, "behind", "REQ-15: a click passes only the wall that is not pickable");
        ExpectEqual(merged.Clicks, single.Clicks, "REQ-15: a click gives the same with merged walls");
        Expect(single.Lamp.DistanceTo(new Vector3(1, 1.5f, 0)) < 0.1f, "REQ-15: the hinge holds the lamp");
        Expect(single.Lamp.DistanceTo(merged.Lamp) < Tolerance, "REQ-15: it holds the lamp at the same place on a merged wall");
        Expect(single.PolygonCount > 0, "REQ-15: the navigation mesh has polygons");
        ExpectEqual(merged.PolygonCount, single.PolygonCount, "REQ-15: the navigation mesh is the same with merged walls");
        Expect(merged.Vertices.SequenceEqual(single.Vertices), "REQ-15: its points are the same too");
    }

    /// <summary>A beam with a lamp on a hinge, walls to walk on for the navigation, and a wall in front of another one that waits for clicks.</summary>
    private async Task<PartsResult> UseParts(bool isMerged)
    {
        var beam = new List<StaticBody3D>();
        for (int x = 0; x < 3; x++)
        {
            beam.Add(AddBlock(new Vector3(x, 3, 0)));
        }
        var lamp = new RigidBody3D();
        lamp.AddChild(CreateBall());
        lamp.Position = new Vector3(1, 1.5f, 0);
        _level.AddChild(lamp);
        var hinge = new HingeJoint3D();
        hinge.Position = new Vector3(1, 2.5f, 0);
        hinge.ExcludeNodesFromCollision = false;
        _level.AddChild(hinge);
        hinge.NodeA = hinge.GetPathTo(beam[1]);
        hinge.NodeB = hinge.GetPathTo(lamp);

        // The left half of the front wall can be clicked, the right half lets clicks through.
        var clicks = new List<string>();
        for (int x = 0; x < 4; x++)
        {
            StaticBody3D front = AddBlock(new Vector3(x, 0, 10));
            front.InputRayPickable = x < 2;
        }
        StaticBody3D behind = AddBlock(new Vector3(1.5f, 0, 8));
        ShapeOf(behind).Shape = new BoxShape3D { Size = new Vector3(6, 1, 1) };
        behind.InputEvent += (_, @event, _, _, _) =>
        {
            if (@event is InputEventMouseButton)
            {
                clicks.Add("behind");
            }
        };
        var view = new SubViewport();
        view.PhysicsObjectPicking = true;
        var camera = new Camera3D();
        camera.Position = new Vector3(1.5f, 0, 15);
        view.AddChild(camera);
        _level.AddChild(view);
        camera.MakeCurrent();

        CollisionChunk3D chunk = AddChunk();
        chunk.Enabled = isMerged;
        await Settle();
        view.NotifyMouseEntered();
        foreach (float x in new[] { 0.1f, 2.9f })
        {
            var click = new InputEventMouseButton();
            click.ButtonIndex = MouseButton.Left;
            click.Pressed = true;
            click.Position = camera.UnprojectPosition(new Vector3(x, 0.1f, 10.5f));
            view.PushInput(click, true);
        }
        for (int step = 0; step < 30; step++)
        {
            await NextStep();
        }

        var geometry = new NavigationMeshSourceGeometryData3D();
        var mesh = new NavigationMesh();
        mesh.GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders;
        mesh.CellSize = 0.1f; // The walls are only 1 m wide.
        mesh.AgentRadius = 0.1f;
        NavigationServer3D.ParseSourceGeometryData(mesh, geometry, _level);
        NavigationServer3D.BakeFromSourceGeometryData(mesh, geometry);
        return new PartsResult(chunk.GetMergedBodies().Count, string.Join(", ", clicks), lamp.Position, mesh.GetPolygonCount(), mesh.GetVertices());
    }

    // REQ-16
    private async Task TestOldColliders()
    {
        ExpectEqual(SaveBlock(0), Error.Ok, "REQ-16: save the wall scene");
        for (int column = 0; column < 3; column++)
        {
            var block = ResourceLoader.Load<PackedScene>(BlockFile).Instantiate<Node3D>();
            block.Position = new Vector3(column, 0, 0);
            block.AddToGroup("wood", true);
            _level.AddChild(block);
            block.Owner = _level;
        }
        CollisionChunk3D chunk = AddChunk("wood");
        chunk.Name = "Chunk";
        chunk.Owner = _level;
        await Settle();
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-16: merged before the level is saved");
        var packed = new PackedScene();
        ExpectEqual(packed.Pack(_level), Error.Ok, "REQ-16: pack the running level");
        ExpectEqual(packed.GetState().GetNodeCount(), 5, "REQ-16: the collider of the group is not saved");
        ExpectEqual(ResourceSaver.Save(packed, LevelFile), Error.Ok, "REQ-16: save the level");

        ExpectEqual(SaveBlock(5), Error.Ok, "REQ-16: change the wall scene");
        await StartLevel();
        var changed = ResourceLoader.Load<PackedScene>(LevelFile, "", ResourceLoader.CacheMode.IgnoreDeep);
        Node level = changed.Instantiate();
        _level.AddChild(level);
        await Settle();
        ExpectEqual(Hit(new Vector3(1.1f, 0.1f, 0.1f)), null, "REQ-16: no old collider is left");
        var collider = Hit(new Vector3(1.1f, 5.1f, 0.1f)) as Node;
        Expect(collider != null && collider.GetParent() == level.GetNode("Chunk"), "REQ-16: the changed wall is merged at its new place");
        DirAccess.RemoveAbsolute(LevelFile);
        DirAccess.RemoveAbsolute(BlockFile);
    }

    private Error SaveBlock(float shapeY)
    {
        Node block = _blockScene.Instantiate();
        ShapeOf(block).Position = new Vector3(0, shapeY, 0);
        var packed = new PackedScene();
        packed.Pack(block);
        block.Free();
        return ResourceSaver.Save(packed, BlockFile);
    }

    // REQ-24
    private async Task TestThreads()
    {
        AddRow(0);
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        ExpectEqual(ProjectSettings.GetSetting("physics/3d/run_on_separate_thread").AsBool(), false, "REQ-24: physics on the main thread");
        ExpectEqual(ProjectSettings.GetSetting("threading/worker_pool/max_threads").AsInt32(), 1, "REQ-24: as few threads as possible");
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-24: merged on the main thread");
    }

    // REQ-25
    private async Task TestGroups()
    {
        Node level = _levelGroupsScene.Instantiate();
        _level.AddChild(level);
        var chunk = level.GetNode<CollisionChunk3D>("CollisionChunk3D");
        await Settle();
        var wood = Hit(new Vector3(0.4f, -0.1f, 0.4f)) as StaticBody3D;
        var stone = Hit(new Vector3(0.4f, 1.4f, -2.4f)) as StaticBody3D;
        if (!Expect(wood != null && stone != null, "REQ-25: a hit on a group returns a StaticBody3D"))
        {
            return;
        }
        Expect(wood.IsInGroup("wood") && !wood.IsInGroup("stone"), "REQ-25: a hit tells the group wood");
        Expect(stone.IsInGroup("stone") && !stone.IsInGroup("wood"), "REQ-25: a hit tells the group stone");
        ExpectEqual(Hit(new Vector3(2.4f, -0.1f, -2.4f)), wood, "REQ-25: one collider for all walls of a group");
        ExpectEqual(Hit(new Vector3(-0.6f, -0.1f, 0.4f)), chunk, "REQ-25: without a group, a hit returns the chunk");
        ExpectEqual(wood.GetParent(), chunk, "REQ-25: the collider is below the chunk");
        ExpectEqual(chunk.GetChildCount(), 0, "REQ-25: but hidden");
        ExpectEqual(GetTree().GetNodesInGroup("wood").Count, 19, "REQ-25: 18 plates and the collider are in the group");
        ExpectEqual(chunk.GetMergedBodies().Count, 48, "REQ-25: merged walls of all groups");
        ExpectEqual(chunk.GetShapeCount(), 3, "REQ-25: shapes of all groups");
        chunk.Enabled = false;
        await Settle();
        var plate = Hit(new Vector3(0.4f, -0.1f, 0.4f)) as StaticBody3D;
        Expect(plate == level.GetNode("Walls/Plate22") && plate.IsInGroup("wood"), "REQ-25: a hit on a single wall tells the same group");
    }

    // REQ-26
    private async Task TestGroupReasons()
    {
        List<StaticBody3D> wood = AddRow(0, "wood");
        wood[2].AddToGroup("stone");
        CollisionChunk3D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(wood[0]), CollisionChunk3D.SkipReason.Group, "REQ-26: with an empty list, the group stays single");
        ExpectEqual(Hit(new Vector3(0.1f, 0.1f, 0.1f)), wood[0], "REQ-26: it keeps its own collider");
        chunk.ColliderGroups = new Godot.Collections.Array<StringName> { "wood", "stone" };
        chunk.Bake();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(wood[0]), CollisionChunk3D.SkipReason.None, "REQ-26: a listed group is merged");
        ExpectEqual(chunk.GetSkipReason(wood[2]), CollisionChunk3D.SkipReason.Group, "REQ-26: a wall in two listed groups stays single");
        ExpectEqual(Hit(new Vector3(2.1f, 0.1f, 0.1f)), wood[2], "REQ-26: it keeps its own collider too");
    }

    // REQ-27
    private async Task TestGroupKinds()
    {
        AddRow(0, "wood");
        var ice = new PhysicsMaterial();
        ice.Friction = 0.25f;
        foreach (StaticBody3D block in AddRow(1, "wood"))
        {
            block.CollisionLayer = 3;
            block.PhysicsMaterialOverride = ice;
        }
        AddChunk("wood");
        await Settle();
        var plain = Hit(new Vector3(0.1f, 0.1f, 0.1f)) as StaticBody3D;
        var slippery = Hit(new Vector3(0.1f, 0.1f, 1.1f)) as StaticBody3D;
        if (!Expect(plain != null && slippery != null && plain != slippery, "REQ-27: one collider per kind"))
        {
            return;
        }
        Expect(plain.IsInGroup("wood") && slippery.IsInGroup("wood"), "REQ-27: both tell the group");
        ExpectEqual(plain.CollisionLayer, 1u, "REQ-27: layer of the first kind");
        ExpectEqual(slippery.CollisionLayer, 3u, "REQ-27: layer of the second kind");
        ExpectEqual(slippery.PhysicsMaterialOverride, ice, "REQ-27: material of the second kind");
    }

    // REQ-28
    private async Task TestFreedCollider()
    {
        List<StaticBody3D> wood = AddRow(0, "wood");
        CollisionChunk3D chunk = AddChunk("wood");
        await Settle();
        var collider = Hit(new Vector3(1.1f, 0.1f, 0.1f)) as StaticBody3D;
        if (!Expect(collider != null && collider != wood[1], "REQ-28: the group has a collider"))
        {
            return;
        }
        collider.QueueFree();
        await Settle();
        ExpectEqual(Hit(new Vector3(1.1f, 0.1f, 0.1f)), wood[1], "REQ-28: the wall is solid again");
        ExpectEqual(chunk.GetSkipReason(wood[1]), CollisionChunk3D.SkipReason.Changed, "REQ-28: reason of the wall");
    }

    // REQ-22
    private void RunOtherEngine()
    {
        if (_otherEngine.Call("can_run").AsBool())
        {
            ExpectEqual(_otherEngine.Call("run", SceneFilePath).AsInt32(), 0, $"REQ-22: every check passes with {_otherEngine.Call("get_other")}");
        }
    }
}
