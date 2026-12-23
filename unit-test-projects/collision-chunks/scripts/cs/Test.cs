using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.CollisionChunks;

/// <summary>
/// Full API test of Collision Chunks, one method per requirement of the feature. Same tests as scripts/gd/Test.gd.
/// The walls are 32 x 32 px. A row is three walls side by side.
/// </summary>
public partial class Test : FeatureTest
{
    private const string WallFile = "user://chunk_wall_cs.tscn";
    private const string LevelFile = "user://chunk_level_cs.tscn";

    private readonly PackedScene _wallScene = GD.Load<PackedScene>("res://wall.tscn");
    private Node2D _level;

    protected override async Task RunTests()
    {
        Func<Task>[] tests =
        [
            TestProperties, TestOneCollider, TestHollowRing, TestKinds, TestTagged, TestShapes,
            TestTwoAreas, TestNeverMissing, TestChanges, TestNewWall, TestSwitchOff, TestPartsStillWork,
            TestPainted, TestOldColliders, TestThreads, TestGroups, TestGroupReasons, TestGroupKinds,
            TestFreedCollider, TestExceptions,
        ];
        foreach (Func<Task> test in tests)
        {
            await StartLevel();
            await test();
        }
        _level.Free();
    }

    /// <summary>An empty level. Everything after it happens before the next physics step.</summary>
    private async Task StartLevel()
    {
        _level?.Free();
        _level = new Node2D();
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

    private StaticBody2D AddWall(Vector2 at, string group = "")
    {
        var wall = _wallScene.Instantiate<StaticBody2D>();
        wall.Position = at;
        if (group != "")
        {
            wall.AddToGroup(group);
        }
        _level.AddChild(wall);
        return wall;
    }

    private List<StaticBody2D> AddRow(float y, string group = "")
    {
        var row = new List<StaticBody2D>();
        for (int column = 0; column < 3; column++)
        {
            row.Add(AddWall(new Vector2(column * 32, y), group));
        }
        return row;
    }

    private CollisionChunk2D AddChunk(params StringName[] groups)
    {
        var chunk = new CollisionChunk2D();
        chunk.Size = new Vector2(2000, 2000);
        chunk.ColliderGroups = new Godot.Collections.Array<StringName>(groups);
        _level.AddChild(chunk);
        return chunk;
    }

    private Godot.Collections.Dictionary GetHit(Vector2 at)
    {
        var query = new PhysicsPointQueryParameters2D();
        query.Position = at;
        var hits = _level.GetWorld2D().DirectSpaceState.IntersectPoint(query, 1);
        return hits.Count == 0 ? new Godot.Collections.Dictionary() : hits[0];
    }

    private GodotObject Hit(Vector2 at) => GetHit(at).TryGetValue("collider", out Variant collider) ? collider.AsGodotObject() : null;

    private Rid HitRid(Vector2 at) => GetHit(at).TryGetValue("rid", out Variant rid) ? rid.AsRid() : default;

    private static CollisionShape2D ShapeOf(Node wall) => wall.GetNode<CollisionShape2D>("CollisionShape2D");

    // REQ-22
    private Task TestProperties()
    {
        var chunk = new CollisionChunk2D();
        ExpectEqual(chunk.Enabled, true, "REQ-22: enabled by default");
        ExpectEqual(chunk.Size, new Vector2(1024, 1024), "REQ-22: size by default");
        ExpectEqual(chunk.BakePolygons, false, "REQ-22: bake_polygons by default");
        ExpectEqual(chunk.ColliderGroups.Count, 0, "REQ-22: collider_groups by default");
        chunk.ColliderGroups = new Godot.Collections.Array<StringName> { "wood" };
        chunk.ColliderGroups.Add("stone");
        ExpectEqual(chunk.ColliderGroups.Count, 1, "REQ-22: the returned list is a copy");
        ExpectEqual(chunk.GetMergedBodies().Count, 0, "REQ-22: nothing is merged outside the tree");
        chunk.Free();
        return Task.CompletedTask;
    }

    // REQ-1
    private async Task TestOneCollider()
    {
        List<StaticBody2D> row = AddRow(0);
        CollisionChunk2D chunk = AddChunk();
        await ToSignal(chunk, CollisionChunk2D.SignalName.Baked);
        await Settle();
        ExpectEqual(chunk.GetMergedBodies().Count, 3, "REQ-1: three walls are merged");
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-1: one shape is left");
        ExpectEqual(chunk.GetSkippedBodies().Count, 0, "REQ-1: no wall stays single");
        ExpectEqual(chunk.GetSkipReason(row[0]), CollisionChunk2D.SkipReason.None, "REQ-1: no reason for a merged wall");
        ExpectEqual(Hit(new Vector2(1, 1)), chunk, "REQ-1: a hit returns the chunk");
    }

    // REQ-3
    private async Task TestHollowRing()
    {
        for (int column = 0; column < 5; column++)
        {
            for (int line = 0; line < 5; line++)
            {
                if (column is 0 or 4 || line is 0 or 4)
                {
                    AddWall(new Vector2(column, line) * 32);
                }
            }
        }
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetMergedBodies().Count, 16, "REQ-3: the ring is merged");
        Expect(chunk.GetShapeCount() < 16, "REQ-3: fewer shapes than walls");
        ExpectEqual(Hit(new Vector2(65, 65)), null, "REQ-3: the middle is empty");
        ExpectEqual(Hit(new Vector2(33, 33)), null, "REQ-3: the inner corner is empty");
        ExpectEqual(Hit(new Vector2(1, 1)), chunk, "REQ-3: the ring is solid");
    }

    // REQ-4
    private async Task TestKinds()
    {
        AddRow(0);
        var ice = new PhysicsMaterial();
        ice.Friction = 0.25f;
        ice.Bounce = 0.5f;
        foreach (StaticBody2D wall in AddRow(32))
        {
            wall.CollisionLayer = 3;
            wall.CollisionMask = 4;
            wall.PhysicsMaterialOverride = ice;
        }
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetShapeCount(), 2, "REQ-4: two kinds of walls do not mix");
        Rid plain = HitRid(new Vector2(1, 1));
        Rid slippery = HitRid(new Vector2(1, 33));
        ExpectEqual(PhysicsServer2D.BodyGetCollisionLayer(plain), 1u, "REQ-4: layer of the first kind");
        ExpectEqual(PhysicsServer2D.BodyGetCollisionLayer(slippery), 3u, "REQ-4: layer of the second kind");
        ExpectEqual(PhysicsServer2D.BodyGetCollisionMask(slippery), 4u, "REQ-4: mask of the second kind");
        ExpectEqual(PhysicsServer2D.BodyGetParam(plain, PhysicsServer2D.BodyParameter.Friction).AsSingle(), 1.0f, "REQ-4: friction of the first kind");
        ExpectEqual(PhysicsServer2D.BodyGetParam(slippery, PhysicsServer2D.BodyParameter.Friction).AsSingle(), 0.25f, "REQ-4: friction of the second kind");
        ExpectEqual(PhysicsServer2D.BodyGetParam(slippery, PhysicsServer2D.BodyParameter.Bounce).AsSingle(), 0.5f, "REQ-4: bounce of the second kind");
    }

    // REQ-5
    private async Task TestTagged()
    {
        AddRow(0);
        List<StaticBody2D> walls = AddRow(32);
        walls.Add(AddWall(new Vector2(96, 32)));
        walls.Add(AddWall(new Vector2(128, 32), "wood"));
        var script = new GDScript();
        script.SourceCode = "extends StaticBody2D\n";
        script.Reload();
        walls[0].SetScript(script);
        walls[1].SetMeta("damage", 3);
        walls[2].NodeTags = 1;
        walls[3].TreeExited += () => { };
        walls[4].SetScript(script);
        CollisionChunk2D chunk = AddChunk("wood");
        await Settle();
        string[] names = ["a script", "metadata", "a node tag", "a signal", "a script in a listed group"];
        for (int i = 0; i < walls.Count; i++)
        {
            ExpectEqual(chunk.GetSkipReason(walls[i]), CollisionChunk2D.SkipReason.Tagged, $"REQ-5: reason of a wall with {names[i]}");
            ExpectEqual(Hit(new Vector2(i * 32 + 1, 33)), walls[i], $"REQ-5: own collider of a wall with {names[i]}");
        }
        ExpectEqual(chunk.GetMergedBodies().Count, 3, "REQ-5: the others are merged");
    }

    // REQ-6
    private async Task TestShapes()
    {
        AddRow(0);
        List<StaticBody2D> walls = AddRow(32);
        walls.Add(AddWall(new Vector2(96, 32)));
        walls.Add(AddWall(new Vector2(128, 32)));
        ShapeOf(walls[0]).Shape = new CircleShape2D();
        ShapeOf(walls[1]).Shape = new SegmentShape2D();
        ShapeOf(walls[2]).OneWayCollision = true;
        walls[3].ConstantLinearVelocity = new Vector2(50, 0);
        ShapeOf(walls[4]).Disabled = true;
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(walls[0]), CollisionChunk2D.SkipReason.Shape, "REQ-6: a round shape");
        ExpectEqual(chunk.GetSkipReason(walls[1]), CollisionChunk2D.SkipReason.Shape, "REQ-6: a line");
        ExpectEqual(chunk.GetSkipReason(walls[2]), CollisionChunk2D.SkipReason.OneWay, "REQ-6: a one-way platform");
        ExpectEqual(chunk.GetSkipReason(walls[3]), CollisionChunk2D.SkipReason.SurfaceVelocity, "REQ-6: a conveyor belt");
        ExpectEqual(chunk.GetSkipReason(walls[4]), CollisionChunk2D.SkipReason.Disabled, "REQ-6: a switched-off shape");
        ExpectEqual(chunk.GetSkippedBodies().Count, 5, "REQ-6: all five are in the list");
        ExpectEqual(chunk.GetMergedBodies().Count, 3, "REQ-6: the others are merged");
    }

    // REQ-8
    private async Task TestTwoAreas()
    {
        List<StaticBody2D> row = AddRow(0);
        CollisionChunk2D first = AddChunk();
        CollisionChunk2D second = AddChunk();
        StaticBody2D outside = AddWall(new Vector2(1010, 0));
        await Settle();
        ExpectEqual(first.GetMergedBodies().Count, 3, "REQ-8: the first chunk in the tree has the walls");
        ExpectEqual(second.GetMergedBodies().Count, 0, "REQ-8: the second one has none");
        ExpectEqual(second.GetSkipReason(row[1]), CollisionChunk2D.SkipReason.OtherChunk, "REQ-8: the second one tells why");
        ExpectEqual(Hit(new Vector2(33, 1)), first, "REQ-8: a hit returns the first one");
        ExpectEqual(first.GetSkipReason(outside), CollisionChunk2D.SkipReason.Outside, "REQ-8: the center decides");
        ExpectEqual(Hit(new Vector2(996, 1)), outside, "REQ-8: a wall on the border is not cut");
    }

    // REQ-9
    private async Task TestNeverMissing()
    {
        AddRow(0);
        CollisionChunk2D chunk = AddChunk();
        await NextStep();
        ExpectEqual(Hit(new Vector2(33, 1)), chunk, "REQ-9: merged before the first physics step");
        bool isSolid = true;
        for (int step = 0; step < 10; step++)
        {
            chunk.Enabled = !chunk.Enabled;
            await NextStep();
            isSolid = isSolid && Hit(new Vector2(33, 1)) != null;
        }
        Expect(isSolid, "REQ-9: solid in every step while the chunk is switched");
    }

    // REQ-10
    private async Task TestChanges()
    {
        List<StaticBody2D> row = AddRow(0);
        row.Add(AddWall(new Vector2(96, 0)));
        row.Add(AddWall(new Vector2(128, 0)));
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        row[4].Position = new Vector2(128, 200);
        row[2].QueueFree();
        await Settle();
        ExpectEqual(Hit(new Vector2(129, 1)), null, "REQ-10: nothing is left where the moved wall was");
        ExpectEqual(Hit(new Vector2(129, 201)), row[4], "REQ-10: the moved wall is solid at its new place");
        ExpectEqual(chunk.GetSkipReason(row[4]), CollisionChunk2D.SkipReason.Changed, "REQ-10: reason of the moved wall");
        ExpectEqual(Hit(new Vector2(65, 1)), null, "REQ-10: nothing is left where the freed wall was");
        ExpectEqual(Hit(new Vector2(33, 1)), chunk, "REQ-10: the neighbors stay merged");
    }

    // REQ-12
    private async Task TestNewWall()
    {
        AddRow(0);
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        StaticBody2D wall = AddWall(new Vector2(96, 0));
        await Settle();
        ExpectEqual(Hit(new Vector2(97, 1)), wall, "REQ-12: a new wall works at once");
        ExpectEqual(chunk.GetSkipReason(wall), CollisionChunk2D.SkipReason.Outside, "REQ-12: it is new since the last build");
        chunk.Bake();
        await Settle();
        ExpectEqual(Hit(new Vector2(97, 1)), chunk, "REQ-12: bake() merges it");
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-12: still one shape");
    }

    // REQ-13
    private async Task TestSwitchOff()
    {
        List<StaticBody2D> row = AddRow(0);
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        chunk.Enabled = false;
        await Settle();
        ExpectEqual(Hit(new Vector2(33, 1)), row[1], "REQ-13: switched off, every wall has its own collider");
        ExpectEqual(chunk.GetShapeCount(), 0, "REQ-13: no merged shape is left");
        chunk.Enabled = true;
        await Settle();
        ExpectEqual(Hit(new Vector2(33, 1)), chunk, "REQ-13: switched on again");
        chunk.Free();
        await Settle();
        ExpectEqual(Hit(new Vector2(33, 1)), row[1], "REQ-13: the same with the chunk deleted");
    }

    // REQ-14
    private async Task TestPartsStillWork()
    {
        List<StaticBody2D> row = AddRow(0);
        var picture = new Polygon2D();
        row[0].AddChild(picture);
        var lamp = new RigidBody2D();
        lamp.Position = new Vector2(32, 60);
        _level.AddChild(lamp);
        var joint = new PinJoint2D();
        joint.Position = new Vector2(32, 30);
        joint.DisableCollision = false;
        _level.AddChild(joint);
        joint.NodeA = joint.GetPathTo(row[1]);
        joint.NodeB = joint.GetPathTo(lamp);
        CollisionChunk2D chunk = AddChunk();
        for (int step = 0; step < 30; step++)
        {
            await NextStep();
        }
        ExpectEqual(chunk.GetMergedBodies().Count, 3, "REQ-14: walls with a picture and a joint are merged");
        Expect(picture.IsVisibleInTree(), "REQ-14: the picture is visible");
        Expect(lamp.Position.DistanceTo(new Vector2(32, 60)) < 5.0f, "REQ-14: the joint holds the lamp");
        var geometry = new NavigationMeshSourceGeometryData2D();
        NavigationServer2D.ParseSourceGeometryData(new NavigationPolygon(), geometry, _level);
        ExpectEqual(geometry.GetObstructionOutlines().Count, 3, "REQ-14: the walls count for the navigation");
    }

    // REQ-15
    private async Task TestPainted()
    {
        var wall = new StaticBody2D();
        var painted = new Polygon2D();
        painted.Polygon = [new Vector2(0, 0), new Vector2(64, 0), new Vector2(64, 64), new Vector2(0, 64)];
        wall.AddChild(painted);
        _level.AddChild(wall);
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(Hit(new Vector2(33, 33)), null, "REQ-15: a painted wall is not solid by default");
        chunk.BakePolygons = true;
        chunk.Bake();
        await Settle();
        ExpectEqual(Hit(new Vector2(33, 33)), chunk, "REQ-15: it is solid on request");
    }

    // REQ-16
    private async Task TestOldColliders()
    {
        ExpectEqual(SaveWall(0), Error.Ok, "REQ-16: save the wall scene");
        for (int column = 0; column < 3; column++)
        {
            var wall = ResourceLoader.Load<PackedScene>(WallFile).Instantiate<Node2D>();
            wall.Position = new Vector2(column * 32, 0);
            wall.AddToGroup("wood", true);
            _level.AddChild(wall);
            wall.Owner = _level;
        }
        CollisionChunk2D chunk = AddChunk("wood");
        chunk.Name = "Chunk";
        chunk.Owner = _level;
        await Settle();
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-16: merged before the level is saved");
        var packed = new PackedScene();
        ExpectEqual(packed.Pack(_level), Error.Ok, "REQ-16: pack the running level");
        ExpectEqual(packed.GetState().GetNodeCount(), 5, "REQ-16: the collider of the group is not saved");
        ExpectEqual(ResourceSaver.Save(packed, LevelFile), Error.Ok, "REQ-16: save the level");

        ExpectEqual(SaveWall(200), Error.Ok, "REQ-16: change the wall scene");
        await StartLevel();
        var changed = ResourceLoader.Load<PackedScene>(LevelFile, "", ResourceLoader.CacheMode.IgnoreDeep);
        Node level = changed.Instantiate();
        _level.AddChild(level);
        await Settle();
        ExpectEqual(Hit(new Vector2(33, 1)), null, "REQ-16: no old collider is left");
        var collider = Hit(new Vector2(33, 201)) as Node;
        Expect(collider != null && collider.GetParent() == level.GetNode("Chunk"), "REQ-16: the changed wall is merged at its new place");
        DirAccess.RemoveAbsolute(LevelFile);
        DirAccess.RemoveAbsolute(WallFile);
    }

    private Error SaveWall(float shapeY)
    {
        Node wall = _wallScene.Instantiate();
        ShapeOf(wall).Position = new Vector2(0, shapeY);
        var packed = new PackedScene();
        packed.Pack(wall);
        wall.Free();
        return ResourceSaver.Save(packed, WallFile);
    }

    // REQ-23
    private async Task TestThreads()
    {
        AddRow(0);
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(ProjectSettings.GetSetting("physics/2d/run_on_separate_thread").AsBool(), false, "REQ-23: physics on the main thread");
        ExpectEqual(ProjectSettings.GetSetting("threading/worker_pool/max_threads").AsInt32(), 1, "REQ-23: as few threads as possible");
        ExpectEqual(chunk.GetShapeCount(), 1, "REQ-23: merged on the main thread");
    }

    // REQ-24
    private async Task TestGroups()
    {
        AddRow(0, "wood");
        AddRow(32, "stone");
        AddRow(64);
        CollisionChunk2D chunk = AddChunk("wood", "stone");
        await Settle();
        var wood = Hit(new Vector2(1, 1)) as StaticBody2D;
        var stone = Hit(new Vector2(1, 33)) as StaticBody2D;
        if (!Expect(wood != null && stone != null, "REQ-24: a hit on a group returns a StaticBody2D"))
        {
            return;
        }
        Expect(wood.IsInGroup("wood") && !wood.IsInGroup("stone"), "REQ-24: a hit tells the group wood");
        Expect(stone.IsInGroup("stone") && !stone.IsInGroup("wood"), "REQ-24: a hit tells the group stone");
        ExpectEqual(Hit(new Vector2(65, 1)), wood, "REQ-24: one collider for all walls of a group");
        ExpectEqual(Hit(new Vector2(1, 65)), chunk, "REQ-24: without a group, a hit returns the chunk");
        ExpectEqual(wood.GetParent(), chunk, "REQ-24: the collider is below the chunk");
        ExpectEqual(chunk.GetChildCount(), 0, "REQ-24: but hidden");
        ExpectEqual(GetTree().GetNodesInGroup("wood").Count, 4, "REQ-24: three walls and the collider are in the group");
        ExpectEqual(chunk.GetMergedBodies().Count, 9, "REQ-24: merged walls of all groups");
        ExpectEqual(chunk.GetShapeCount(), 3, "REQ-24: shapes of all groups");
    }

    // REQ-25
    private async Task TestGroupReasons()
    {
        List<StaticBody2D> wood = AddRow(0, "wood");
        wood[2].AddToGroup("stone");
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(wood[0]), CollisionChunk2D.SkipReason.Group, "REQ-25: with an empty list, the group stays single");
        ExpectEqual(Hit(new Vector2(1, 1)), wood[0], "REQ-25: it keeps its own collider");
        chunk.ColliderGroups = new Godot.Collections.Array<StringName> { "wood", "stone" };
        chunk.Bake();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(wood[0]), CollisionChunk2D.SkipReason.None, "REQ-25: a listed group is merged");
        ExpectEqual(chunk.GetSkipReason(wood[2]), CollisionChunk2D.SkipReason.Group, "REQ-25: a wall in two listed groups stays single");
        ExpectEqual(Hit(new Vector2(65, 1)), wood[2], "REQ-25: it keeps its own collider too");
    }

    // REQ-26
    private async Task TestGroupKinds()
    {
        AddRow(0, "wood");
        var ice = new PhysicsMaterial();
        ice.Friction = 0.25f;
        foreach (StaticBody2D wall in AddRow(32, "wood"))
        {
            wall.CollisionLayer = 3;
            wall.PhysicsMaterialOverride = ice;
        }
        AddChunk("wood");
        await Settle();
        var plain = Hit(new Vector2(1, 1)) as StaticBody2D;
        var slippery = Hit(new Vector2(1, 33)) as StaticBody2D;
        if (!Expect(plain != null && slippery != null && plain != slippery, "REQ-26: one collider per kind"))
        {
            return;
        }
        Expect(plain.IsInGroup("wood") && slippery.IsInGroup("wood"), "REQ-26: both tell the group");
        ExpectEqual(plain.CollisionLayer, 1u, "REQ-26: layer of the first kind");
        ExpectEqual(slippery.CollisionLayer, 3u, "REQ-26: layer of the second kind");
        ExpectEqual(slippery.PhysicsMaterialOverride, ice, "REQ-26: material of the second kind");
    }

    // REQ-27
    private async Task TestFreedCollider()
    {
        List<StaticBody2D> wood = AddRow(0, "wood");
        CollisionChunk2D chunk = AddChunk("wood");
        await Settle();
        var collider = Hit(new Vector2(33, 1)) as StaticBody2D;
        if (!Expect(collider != null && collider != wood[1], "REQ-27: the group has a collider"))
        {
            return;
        }
        collider.QueueFree();
        await NextStep();
        ExpectEqual(Hit(new Vector2(33, 1)), wood[1], "REQ-27: the wall is solid again in the next step");
        ExpectEqual(chunk.GetSkipReason(wood[1]), CollisionChunk2D.SkipReason.Changed, "REQ-27: reason of the wall");
    }

    // REQ-31
    private async Task TestExceptions()
    {
        List<StaticBody2D> row = AddRow(0);
        row.Add(AddWall(new Vector2(96, 0)));
        var player = new CharacterBody2D();
        _level.AddChild(player);
        player.AddCollisionExceptionWith(row[3]);
        var lamp = new RigidBody2D();
        lamp.Position = new Vector2(0, 60);
        _level.AddChild(lamp);
        var joint = new PinJoint2D();
        _level.AddChild(joint);
        joint.NodeA = joint.GetPathTo(row[0]);
        joint.NodeB = joint.GetPathTo(lamp);
        CollisionChunk2D chunk = AddChunk();
        await Settle();
        ExpectEqual(chunk.GetSkipReason(row[3]), CollisionChunk2D.SkipReason.Tagged, "REQ-31: a wall the player passes through");
        ExpectEqual(chunk.GetSkipReason(row[0]), CollisionChunk2D.SkipReason.Tagged, "REQ-31: a wall with a joint");
        ExpectEqual(chunk.GetMergedBodies().Count, 2, "REQ-31: the others are merged");
    }
}
