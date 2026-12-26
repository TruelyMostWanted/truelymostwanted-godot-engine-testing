using Godot;

namespace TruelyInteractive.BitFlags;

/// <summary>Step 3 of the guide: the tower keeps the number and checks an enemy. Same as scripts/gd/tower.gd.</summary>
public partial class Tower : Node2D
{
    [Export(hint: PropertyHint.Flags, hintString: "Walkers,Flyers,Swimmers,Bosses")]
    public long Targets { get; set; } = 5;

    public bool CanAttack(int kind)
    {
        return (Targets & (1L << (kind - 1))) != 0;
    }
}
