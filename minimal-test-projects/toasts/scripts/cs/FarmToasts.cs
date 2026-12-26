using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>10. Give it your look: the carrot scene for information, the usual look for the rest. Same as scripts/gd/farm_toasts.gd.</summary>
public partial class FarmToasts : ToastView
{
    private static readonly PackedScene CarrotScene = GD.Load<PackedScene>(path: "res://toasts/ui/carrot_toast_cs.tscn");

    public override Control _CreateToastControl(ToastMessage toast)
    {
        if (toast.Kind != ToastMessage.KindEnum.Info)
        {
            return null;  // the usual look
        }
        var control = CarrotScene.Instantiate<CarrotToast>();
        control.Toast = toast;
        return control;
    }
}
