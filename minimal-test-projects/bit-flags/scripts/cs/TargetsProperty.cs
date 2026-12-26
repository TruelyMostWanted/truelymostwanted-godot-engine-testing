#if TOOLS
using Godot;

namespace TruelyInteractive.BitFlags;

/// <summary>Step 10 of the guide: a row for the inspector. An EditorInspectorPlugin adds it with AddPropertyEditor().
/// Same as scripts/gd/targets_property.gd.</summary>
[Tool]
public partial class TargetsProperty : EditorProperty
{
    private readonly BitmaskEdit _edit = new();

    public TargetsProperty()
    {
        _edit.NamesSetting = "game/targets";
        _edit.NamesVisible = true;
        _edit.UnnamedBitsVisible = false;
        _edit.Columns = 2;
        _edit.ValueChanged += (value) => EmitChanged(property: GetEditedProperty(), value: value);
        AddChild(node: _edit);
        AddFocusable(control: _edit);
    }

    public override void _UpdateProperty()
    {
        _edit.Value = GetEditedObject().Get(property: GetEditedProperty()).AsInt64();
    }
}
#endif
