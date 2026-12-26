using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.CollisionChunks;

/// <summary>Minimal example of Collision Chunks: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node2D
{
    public override async void _Ready()
    {
        var chunk = GetNode<CollisionChunk2D>(path: "CollisionChunk2D");

        // 2. See what stayed single. The door is in a group that is not listed.
        await ToSignal(source: chunk, signal: CollisionChunk2D.SignalName.Baked);
        PrintNumbers(title: "start");
        foreach (StaticBody2D body in chunk.GetSkippedBodies())
        {
            GD.Print($"{body.Name} stays single: {(int)chunk.GetSkipReason(body: body)}");
        }

        // 4. Merge walls by group. The scene has the list already, this is the way with a script.
        MergeFloors();
        await ToSignal(source: chunk, signal: CollisionChunk2D.SignalName.Baked);

        // 5. Find out what was hit.
        await WaitForPhysics();
        foreach (string name in new[] { "Wall2", "Plank2", "Stone2", "Door" })
        {
            GD.Print($"{name}: {GetHitText(at: GetNode<Node2D>(path: $"Walls/{name}").Position)}");
        }
        PaintWood(color: Colors.SandyBrown);

        // 6. Break, move and add walls.
        GetNode(path: "Walls/Plank2").QueueFree();
        await ToSignal(source: chunk, signal: CollisionChunk2D.SignalName.Baked);
        PrintNumbers(title: "a plank broke");
        BuildWall(at: new Vector2(x: 96, y: 608));
        await ToSignal(source: chunk, signal: CollisionChunk2D.SignalName.Baked);
        PrintNumbers(title: "a new wall");

        GetTree().Quit();
    }

    public void MergeFloors()
    {
        var chunk = GetNode<CollisionChunk2D>(path: "CollisionChunk2D");
        chunk.ColliderGroups = new Godot.Collections.Array<StringName> { "wood", "stone" };
        chunk.Bake();
    }

    public string GetHitText(Vector2 at)
    {
        var query = new PhysicsPointQueryParameters2D { Position = at };
        var hits = GetWorld2D().DirectSpaceState.IntersectPoint(parameters: query, maxResults: 1);
        if (hits.Count == 0)
            return "nothing";
        var collider = hits[0]["collider"].As<Node>();
        if (collider.IsInGroup(group: "wood"))
            return "a step on wood";
        if (collider.IsInGroup(group: "stone"))
            return "a step on stone";
        if (collider.IsInGroup(group: "doors"))
            return "a door";
        return collider is CollisionChunk2D ? "a wall without a group" : "something else";
    }

    public void PaintWood(Color color)
    {
        foreach (Node wall in GetTree().GetNodesInGroup(group: "wood"))
        {
            if (wall.GetParent() is CollisionChunk2D)
                continue; // The collider of the group.
            ((CanvasItem)wall).Modulate = color;
        }
    }

    public void BuildWall(Vector2 at)
    {
        var wall = GD.Load<PackedScene>(path: "res://collision-chunks/wall.tscn").Instantiate<StaticBody2D>();
        wall.Position = at;
        GetNode(path: "Walls").AddChild(node: wall);
        GetNode<CollisionChunk2D>(path: "CollisionChunk2D").Bake();
    }

    private void PrintNumbers(string title)
    {
        var chunk = GetNode<CollisionChunk2D>(path: "CollisionChunk2D");
        GD.Print($"{title}: {chunk.GetMergedBodies().Count} walls, {chunk.GetShapeCount()} shapes");
    }

    /// <summary>A query sees the new shapes after the next physics step.</summary>
    private async Task WaitForPhysics()
    {
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.PhysicsFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.PhysicsFrame);
    }
}
