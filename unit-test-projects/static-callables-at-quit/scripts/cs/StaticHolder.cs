using Godot;

namespace TruelyInteractive.StaticCallablesAtQuit;

/// <summary>C# statics that stay filled until the game closes.</summary>
public static class StaticHolder
{
    public static Callable Held { get; set; }

    public static Godot.Collections.Array HeldList { get; set; }

    public static Godot.Collections.Array FreedList { get; set; }
}
