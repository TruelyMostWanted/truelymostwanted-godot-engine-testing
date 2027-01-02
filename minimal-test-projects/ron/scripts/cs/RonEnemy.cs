using Godot;

namespace TruelyInteractive.RonFormat;

/// <summary>The struct Enemy of the Rust program. It has no property for the field `id`: the file keeps it all the same.</summary>
/// <remarks>No [GlobalClass] here: the project has a GDScript class of this name.</remarks>
public partial class RonEnemy : RefCounted
{
    public enum StateKind { Up, MoveLeft }
    public enum Element { Fire, Ice }

    [Export] public string Name { get; set; }
    [Export] public int Hp { get; set; }
    [Export] public float Speed { get; set; }
    [Export] public StateKind State { get; set; } // Up
    [Export] public Variant Attack { get; set; } // Fire(5) or Ice(...): a Variant takes every form.
    [Export] public int Armor { get; set; } // Some(3)
    [Export] public Variant Pet { get; set; } // Some("Wolf") or None
    [Export] public Variant Rank { get; set; } // 'A'
    [Export] public Vector2I Position { get; set; } // (4, 2)
    [Export] public Godot.Collections.Array<Element> WeakTo { get; set; } // [Ice, Fire]
    [Export] public Godot.Collections.Dictionary<int, string> Loot { get; set; } // {10: "Coin"}
}
