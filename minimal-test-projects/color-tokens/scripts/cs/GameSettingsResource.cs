using Godot;

namespace TruelyInteractive.ColorTokens;

/// <summary>Not a global class: the example of the settings servers has one of this name already.</summary>
public partial class GameSettingsResource : Settings
{
    [Export(hint: PropertyHint.Enum, hintString: "System,Light,Dark,High contrast")]
    public int Look { get; set; }
}
