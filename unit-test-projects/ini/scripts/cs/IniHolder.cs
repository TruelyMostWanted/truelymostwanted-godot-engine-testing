using Godot;

namespace TruelyInteractive.IniModule;

/// <summary>A resource with a typed property: only a INI file fits.</summary>
public partial class IniHolder : Resource
{
    [Export] public Ini Config { get; set; }
}
