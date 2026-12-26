using Godot;

namespace TruelyInteractive.SetCachedMethods;

/// <summary>The slot of the class page of TextureRect: an icon that is in memory shows at once, else the placeholder.</summary>
public partial class InventorySlot : Control
{
    [Export] public Texture2D Placeholder { get; set; }

    public void ShowItem(string iconPath)
    {
        var icon = GetNode<TextureRect>(path: "Icon");
        if (!icon.SetCachedTexture(path: iconPath))
        {
            icon.Texture = Placeholder;
        }
    }
}
