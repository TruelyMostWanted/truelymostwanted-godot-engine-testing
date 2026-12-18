using Godot;

namespace TruelyInteractive.CsvModule;

/// <summary>A resource with a typed property: only a CSV file fits.</summary>
public partial class CsvHolder : Resource
{
    [Export] public Csv Config { get; set; }
}
