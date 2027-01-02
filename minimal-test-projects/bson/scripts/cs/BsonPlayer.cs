using Godot;

namespace TruelyInteractive.Bson;

/// <summary>The player of a game that saves its own data. Same as scripts/gd/bson_player.gd.</summary>
/// <remarks>No [GlobalClass] here: the project has a GDScript class of this name.</remarks>
public partial class BsonPlayer : RefCounted
{
    [Export] public string Name { get; set; }
    [Export] public int Hp { get; set; }
    [Export] public long Gold { get; set; } // above 32 bits
    [Export] public double Speed { get; set; } // 3.0
    [Export] public Godot.DateTime Born { get; set; } // before 1970
    [Export] public Godot.DateTime LastVisit { get; set; }
    [Export] public Godot.DateTime BannedUntil { get; set; } // empty
    [Export] public byte[] Picture { get; set; }
}
