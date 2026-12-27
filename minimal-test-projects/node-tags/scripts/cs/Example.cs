using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.NodeTags;

/// <summary>
/// Minimal example of Node Tags: a fire tower shoots at flying or burning enemies, but never at a boss. Same as scripts/gd/Example.gd.
/// This node is the tower. Its targets (flying and burning) and the tags of the enemies are picked in the inspector.
/// In a window it shows the game in three pictures, again and again. Without a window it prints and quits.
/// </summary>
public partial class Example : Node2D
{
    // How long one picture stays.
    private const double Seconds = 3.0;

    [Export(PropertyHint.LayersNodeTags)] public ulong Targets { get; set; }

    private readonly ulong _hotOrHigh = Node.GetNodeTagMask(names: new[] { "flying", "burning" });
    private readonly List<Node2D> _shots = new();
    private readonly FontVariation _bold = new();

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

        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
        else
        {
            Play();
        }
    }

    // The three pictures of the game. The third one has no targets chosen.
    private async void Play()
    {
        ulong chosen = Targets;
        while (true)
        {
            await Picture(picked: chosen, burning: false);
            await Picture(picked: chosen, burning: true);
            await Picture(picked: 0, burning: false);
        }
    }

    private SignalAwaiter Picture(ulong picked, bool burning)
    {
        Targets = picked;
        GetNode("Knight").SetNodeTag(name: "burning", enabled: burning);
        _shots.Clear();
        Shoot();
        QueueRedraw();
        return ToSignal(source: GetTree().CreateTimer(timeSec: Seconds), signal: SceneTreeTimer.SignalName.Timeout);
    }

    public override void _Draw()
    {
        _bold.BaseFont = ThemeDB.FallbackFont;
        _bold.VariationEmbolden = 0.6f;
        var orb = new Vector2(480, 492);
        DrawRect(rect: new Rect2(-2000, -2000, 5000, 5000), color: new Color("4a5d45"));
        DrawRect(rect: new Rect2(-2000, 92, 5000, 300), color: new Color("6f624e"));
        foreach (Node child in GetChildren())
        {
            var enemy = (Node2D)child;
            Vector2 at = enemy.Position;
            float radius = enemy.HasNodeTag(name: "boss") ? 60 : 40;
            if (enemy.HasNodeTag(name: "flying"))
            {
                foreach (int side in new[] { -1, 1 })
                {
                    DrawColoredPolygon(points: new[] { at + new Vector2(side * (radius + 40), -36), at + new Vector2(side * (radius + 32), 12), at + new Vector2(side * (radius - 2), 0) }, color: enemy.SelfModulate);
                }
            }
            DrawCircle(position: at, radius: radius, color: enemy.SelfModulate, antialiased: true);
            DrawCircle(position: at + new Vector2(-12, -6), radius: 6, color: new Color("111111"), antialiased: true);
            DrawCircle(position: at + new Vector2(12, -6), radius: 6, color: new Color("111111"), antialiased: true);
            if (_shots.Contains(enemy))
            {
                for (int i = 0; i < 16; i++)
                {
                    DrawArc(center: at, radius: radius + 15, startAngle: Mathf.Tau * i / 16, endAngle: Mathf.Tau * (i + 0.55f) / 16, pointCount: 6, color: new Color("ffb13d"), width: 7, antialiased: true);
                }
            }
            if (enemy.HasNodeTag(name: "burning"))
            {
                Vector2[] flame = { new(-18, -32), new(-18, -58), new(-5, -81), new(-2, -63), new(16, -49), new(17, -32) };
                DrawColoredPolygon(points: new Transform2D(rotation: 0, origin: at) * flame, color: new Color("ff8a3c"));
            }
            Write(text: enemy.Name, x: at.X, y: at.Y + radius + 48, size: 30, color: Colors.White, font: _bold);
            Write(text: string.Join(separator: ", ", value: Node.GetNodeTagNames(mask: enemy.NodeTags)), x: at.X, y: at.Y + radius + 82, size: 25, color: new Color("e0e6dc"));
        }
        foreach (Node2D enemy in _shots)
        {
            DrawLine(from: orb, to: new Vector2(Mathf.Lerp(from: enemy.Position.X, to: orb.X, weight: 0.125f), 362), color: new Color("db8d3e"), width: 8, antialiased: true);
        }
        DrawRect(rect: new Rect2(432, 528, 96, 68), color: new Color("7c7468"));
        DrawRect(rect: new Rect2(416, 500, 128, 32), color: new Color("968c7d"));
        DrawCircle(position: orb, radius: 22, color: new Color("ff8a3c"), antialiased: true);
        Write(text: Name, x: orb.X, y: 636, size: 30, color: Colors.White, font: _bold);
    }

    private void Write(string text, float x, float y, int size, Color color, Font font = null)
    {
        DrawString(font: font ?? ThemeDB.FallbackFont, pos: new Vector2(x - 150, y), text: text, alignment: HorizontalAlignment.Center, width: 300, fontSize: size, modulate: color);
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
        _shots.Add((Node2D)enemy);
    }
}
