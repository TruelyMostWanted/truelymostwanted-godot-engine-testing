using Godot;

namespace TruelyInteractive.XmlModule;

/// <summary>A resource with a typed property: only a XML file fits.</summary>
public partial class XmlHolder : Resource
{
    [Export] public Xml Config { get; set; }
}
