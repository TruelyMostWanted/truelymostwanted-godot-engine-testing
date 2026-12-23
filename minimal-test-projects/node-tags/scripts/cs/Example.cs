using Godot;

namespace TruelyInteractive.NodeTags;

/// <summary>
/// Minimal example of Node Tags: a fire tower shoots at flying or burning enemies, but never at a boss. Same as scripts/gd/Example.gd.
/// This node is the tower. Its targets (flying and burning) and the tags of the enemies are picked in the inspector.
/// </summary>
public partial class Example : Node2D
{
    [Export(PropertyHint.LayersNodeTags)] public ulong Targets { get; set; }

    private readonly ulong _hotOrHigh = Node.GetNodeTagMask(names: new[] { "flying", "burning" });

    public override void _Ready()
    {
        // 3. Check one tag.
        foreach (Node enemy in GetChildren())
        {
            if (enemy.HasNodeTag(name: "boss"))
            {
                GD.Print(enemy.Name, ": This one is tough.");
            }
        }

        // 4. Check several tags at once.
        Check(enemy: GetNode("Bat"));

        // 6. Find all targets.
        Shoot();

        // 7. Change a tag in the game: the knight catches fire.
        Node knight = GetNode("Knight");
        knight.SetNodeTag(name: "burning", enabled: true);
        Shoot();
        GD.Print("Flying and burning: ", GetTree().GetNodesWithAllTags(mask: Targets).Count);

        // 8. Save tags in a save game: names, because JSON rounds very large numbers.
        var saved = new Godot.Collections.Dictionary { ["tags"] = Node.GetNodeTagNames(mask: knight.NodeTags) };
        string json = Json.Stringify(data: saved);
        GD.Print(json);
        var data = Json.ParseString(jsonString: json).AsGodotDictionary();
        knight.NodeTags = 0;
        foreach (string tag in data["tags"].AsStringArray())
        {
            knight.SetNodeTag(name: tag, enabled: true);
        }
        GD.Print("Loaded: ", string.Join(separator: ", ", value: Node.GetNodeTagNames(mask: knight.NodeTags)));

        GetTree().Quit();
    }

    private void Check(Node enemy)
    {
        GD.Print(enemy.HasAnyNodeTag(mask: _hotOrHigh));   // flies or burns
        GD.Print(enemy.HasAllNodeTags(mask: _hotOrHigh));  // flies and burns
    }

    private void Shoot()
    {
        foreach (Node enemy in GetTree().GetNodesWithAnyTag(mask: Targets))
        {
            if (!enemy.HasNodeTag(name: "boss"))
            {
                FireAt(enemy: enemy);
            }
        }
    }

    private void FireAt(Node enemy)
    {
        GD.Print("The tower shoots at ", enemy.Name);
    }
}
