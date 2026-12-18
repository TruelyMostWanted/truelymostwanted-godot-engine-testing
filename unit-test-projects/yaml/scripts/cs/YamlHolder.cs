using Godot;

namespace TruelyInteractive.YamlModule;

/// <summary>A resource with a typed property: only a YAML file fits.</summary>
public partial class YamlHolder : Resource
{
    [Export] public Yaml Config { get; set; }
}
