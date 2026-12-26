using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.CollisionChunks3d;

/// <summary>
/// Example of Collision Chunks 3D: the dungeon of the wiki guide, its snippets in order. Same as scripts/gd/Example.gd.
/// With a window it stays open and shows the merged boxes.
/// </summary>
public partial class Example : Node3D
{
    /// <summary>The same as "Visible Collision Shapes" in the Debug menu. It has to be on before the walls enter the tree.</summary>
    public override void _EnterTree()
    {
        GetTree().DebugCollisionsHint = true;
    }

    public override async void _Ready()
    {
        var chunk = GetNode<CollisionChunk3D>(path: "CollisionChunk3D");

        // 3. See what stayed single.
        await ToSignal(source: chunk, signal: CollisionChunk3D.SignalName.Baked);
        PrintNumbers(title: "start");
        foreach (StaticBody3D body in chunk.GetSkippedBodies())
        {
            GD.Print($"{body.Name} stays single: {(int)chunk.GetSkipReason(body: body)}");
        }

        // 4. Merge walls by group. The scene has the list already, this is the way with a script.
        MergeFloors();
        await ToSignal(source: chunk, signal: CollisionChunk3D.SignalName.Baked);

        // 5. Find out what was hit.
        await WaitForPhysics(stepCount: 2);
        foreach (string name in new[] { "Plate1", "Plank1", "Block1", "Door" })
        {
            GD.Print($"{name}: {GetHitText(at: GetNode<Node3D>(path: $"Walls/{name}").Position)}");
        }
        PaintWood(color: Colors.SandyBrown);

        // 6. Break, move and add walls. The ball flies through the hole.
        GetNode(path: "Walls/Block9").QueueFree();
        await ToSignal(source: chunk, signal: CollisionChunk3D.SignalName.Baked);
        PrintNumbers(title: "a block broke");
        var ball = GetNode<RigidBody3D>(path: "Ball");
        ball.Freeze = false;
        ball.LinearVelocity = new Vector3(x: 0, y: 2, z: -12);
        await WaitForPhysics(stepCount: 40);
        GD.Print($"the ball flew through the hole: {(ball.Position.Z < -3.0f ? "true" : "false")}");
        BuildWall(at: new Vector3(x: 0.5f, y: 0.5f, z: -1.5f));
        BuildWall(at: new Vector3(x: 1.5f, y: 0.5f, z: -1.5f));
        await ToSignal(source: chunk, signal: CollisionChunk3D.SignalName.Baked);
        PrintNumbers(title: "two new walls");

        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
    }

    public void MergeFloors()
    {
        var chunk = GetNode<CollisionChunk3D>(path: "CollisionChunk3D");
        chunk.ColliderGroups = new Godot.Collections.Array<StringName> { "wood", "stone" };
        chunk.Bake();
    }

    public string GetHitText(Vector3 at)
    {
        var query = new PhysicsPointQueryParameters3D { Position = at };
        var hits = GetWorld3D().DirectSpaceState.IntersectPoint(parameters: query, maxResults: 1);
        if (hits.Count == 0)
            return "nothing";
        var collider = hits[0]["collider"].As<Node>();
        if (collider.IsInGroup(group: "wood"))
            return "a step on wood";
        if (collider.IsInGroup(group: "stone"))
            return "a step on stone";
        if (collider.IsInGroup(group: "doors"))
            return "a door";
        return collider is CollisionChunk3D ? "a wall without a group" : "something else";
    }

    public void PaintWood(Color color)
    {
        foreach (Node wall in GetTree().GetNodesInGroup(group: "wood"))
        {
            if (wall.GetParent() is CollisionChunk3D)
                continue; // The collider of the group.
            wall.GetNode<GeometryInstance3D>(path: "Mesh").SetInstanceShaderParameter(name: "tint", value: color);
        }
    }

    public void BuildWall(Vector3 at)
    {
        var wall = GD.Load<PackedScene>(path: "res://collision-chunks-3d/resources/wall.tscn").Instantiate<StaticBody3D>();
        wall.Position = at;
        GetNode(path: "Walls").AddChild(node: wall);
        GetNode<CollisionChunk3D>(path: "CollisionChunk3D").Bake();
    }

    private void PrintNumbers(string title)
    {
        var chunk = GetNode<CollisionChunk3D>(path: "CollisionChunk3D");
        GD.Print($"{title}: {chunk.GetMergedBodies().Count} walls, {chunk.GetShapeCount()} shapes");
    }

    private async Task WaitForPhysics(int stepCount)
    {
        for (int step = 0; step < stepCount; step++)
        {
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.PhysicsFrame);
        }
    }
}
