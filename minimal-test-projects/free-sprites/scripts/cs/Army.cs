using Godot;

namespace TruelyInteractive.FreeSprites;

/// <summary>
/// The army of the wiki guide. Same as scripts/gd/Army.gd.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Sprites
/// </summary>
public partial class Army : SpriteLayer
{
    private int[] _soldiers;
    private Vector2[] _positions = new Vector2[500];

    // 6. Let an army walk
    public override void _Ready()
    {
        for (int i = 0; i < _positions.Length; i++)
        {
            _positions[i] = new Vector2(x: i % 25 * 20, y: i / 25 * 24);
        }
        _soldiers = PlacedSprites.AddSprites(positions: _positions, entry: SpriteSet.FindEntry(name: "soldier"));
        foreach (int soldier in _soldiers)
        {
            PlacedSprites.SetSpriteAnimation(sprite: soldier, animation: "walk", startTime: -GD.Randf());
        }
    }

    public void Poison(int index)
    {
        SetSpriteAnimationSpeed(sprite: _soldiers[index], speed: 0.5);
    }

    public override void _Process(double delta)
    {
        for (int i = 0; i < _positions.Length; i++)
        {
            double speed = PlacedSprites.GetSpriteAnimationSpeed(sprite: _soldiers[i]);
            _positions[i].X += (float)(40.0 * delta * speed);
        }
        PlacedSprites.SetSpritePositions(sprites: _soldiers, positions: _positions);
    }

    // 7. Click on a soldier
    public override void _EnterTree()
    {
        AnimationFinished += OnAnimationFinished;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true })
        {
            int soldier = GetSpriteAt(position: GetLocalMousePosition());
            if (soldier != -1)
            {
                PlacedSprites.SetSpriteModulate(sprite: soldier, modulate: Colors.Orange);
                PlaySprite(sprite: soldier, animation: "attack");
            }
        }
    }

    private void OnAnimationFinished(long soldier)
    {
        PlacedSprites.SetSpriteModulate(sprite: (int)soldier, modulate: Colors.White);
        PlaySprite(sprite: (int)soldier, animation: "walk");
    }

    // 9. Save the army
    public Godot.Collections.Dictionary SaveArmy()
    {
        return new Godot.Collections.Dictionary { { "sprites", PlacedSprites.SpriteData }, { "time", AnimationTime } };
    }

    public void LoadArmy(Godot.Collections.Dictionary data)
    {
        PlacedSprites.SpriteData = data["sprites"].AsByteArray();
        AnimationTime = data["time"].AsDouble();
        _soldiers = PlacedSprites.GetSpriteIds();
        _positions = new Vector2[_soldiers.Length];
        for (int i = 0; i < _soldiers.Length; i++)
        {
            _positions[i] = PlacedSprites.GetSpritePosition(sprite: _soldiers[i]);
        }
    }
}
