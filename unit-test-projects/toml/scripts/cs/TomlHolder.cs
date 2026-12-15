using Godot;

namespace TruelyInteractive.TomlModule;

/// <summary>A resource with a typed property: only a TOML file fits.</summary>
public partial class TomlHolder : Resource
{
    [Export] public Toml Config { get; set; }
}
