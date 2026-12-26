using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.FreeSprites;

/// <summary>
/// The forest of the wiki guide: 5,000 trees, an army that walks and a player between them. Same as scripts/gd/World.gd.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Sprites
/// </summary>
public partial class World : Node2D
{
    // Only for this example: one key for each step of the guide.
    private static readonly Dictionary<string, Key> Actions = new()
    {
        ["forest_left"] = Key.A,
        ["forest_right"] = Key.D,
        ["forest_up"] = Key.W,
        ["forest_down"] = Key.S,
        ["forest_hide_fog"] = Key.F,
        ["forest_show_start_area"] = Key.G,
        ["forest_poison"] = Key.P,
        ["forest_save"] = Key.K,
        ["forest_load"] = Key.L,
    };

    private Godot.Collections.Dictionary _savedArmy = new();

    // 5. Place in code
    public override void _Ready()
    {
        AddActions();

        var trees = GetNode<SpriteLayer>(path: "Trees");
        int oak = trees.SpriteSet.FindEntry(name: "oak");
        var positions = new Vector2[5000];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = new Vector2(x: GD.Randf() * 4000.0f, y: GD.Randf() * 4000.0f).Round();
        }
        trees.PlacedSprites.AddSprites(positions: positions, entry: oak);

        GD.Print("Trees and stones: ", trees.PlacedSprites.GetSpriteCount());
        GD.Print("Soldiers: ", GetNode<Army>("Army").PlacedSprites.GetSpriteCount());
        if (DisplayServer.GetName() == "headless")
        {
            RunWithoutWindow();
        }
    }

    // 8. Turn a part of the map off
    public void HideFog(Vector2 positionInFog)
    {
        var trees = GetNode<SpriteLayer>(path: "Trees");
        trees.SetQuadrantEnabled(quadrant: trees.GetQuadrantAt(position: positionInFog), enabled: false);
    }

    public void ShowStartArea()
    {
        GetNode<SpriteLayer>(path: "Trees").SetQuadrantsEnabled(quadrants: new Rect2I(x: 0, y: 0, width: 4, height: 4), enabled: true);
    }

    // Only for this example, from here on.
    public override void _PhysicsProcess(double delta)
    {
        var player = GetNode<CharacterBody2D>("Player");
        player.Velocity = Input.GetVector("forest_left", "forest_right", "forest_up", "forest_down") * 120.0f;
        player.MoveAndSlide();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        var army = GetNode<Army>("Army");
        if (@event.IsActionPressed("forest_hide_fog"))
        {
            HideFog(GetNode<CharacterBody2D>("Player").Position);
        }
        else if (@event.IsActionPressed("forest_show_start_area"))
        {
            ShowStartArea();
        }
        else if (@event.IsActionPressed("forest_poison"))
        {
            army.Poison(0);
        }
        else if (@event.IsActionPressed("forest_save"))
        {
            _savedArmy = army.SaveArmy();
        }
        else if (@event.IsActionPressed("forest_load") && _savedArmy.Count > 0)
        {
            army.LoadArmy(_savedArmy);
        }
    }

    private static void AddActions()
    {
        foreach (KeyValuePair<string, Key> action in Actions)
        {
            var key = new InputEventKey();
            key.PhysicalKeycode = action.Value;
            InputMap.AddAction(action.Key);
            InputMap.ActionAddEvent(action.Key, key);
        }
        GD.Print("WASD: walk, F: hide the trees around the player, G: show the start area, P: poison the first soldier");
        GD.Print("K: save the army, L: load it, click: a soldier attacks");
    }

    private async void RunWithoutWindow()
    {
        var trees = GetNode<SpriteLayer>("Trees");
        var army = GetNode<Army>("Army");
        HideFog(GetNode<CharacterBody2D>("Player").Position);
        GD.Print("Quadrants that are off: ", trees.DisabledQuadrants);
        ShowStartArea();
        GD.Print("Quadrants that are off: ", trees.DisabledQuadrants);
        army.Poison(0);
        _savedArmy = army.SaveArmy();
        for (int i = 0; i < 60; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        army.LoadArmy(_savedArmy);
        GD.Print("Soldiers after loading: ", army.PlacedSprites.GetSpriteCount());
        GetTree().Quit();
    }
}
