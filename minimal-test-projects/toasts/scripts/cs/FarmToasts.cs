using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>10. Give it your look: the carrot scene for information, the usual look for the rest. Same as scripts/gd/farm_toasts.gd.</summary>
public partial class FarmToasts : ToastView
{
    private static readonly PackedScene CarrotToast = GD.Load<PackedScene>(path: "res://toasts/ui/carrot_toast.tscn");

    public override Control _CreateToastControl(ToastMessage toast)
    {
        if (toast.Kind != ToastMessage.KindEnum.Info)
        {
            return null;  // the usual look
        }
        var control = CarrotToast.Instantiate<Control>();
        control.GetNode<Label>(path: "Text").Text = toast.Text;
        return control;
    }
}
