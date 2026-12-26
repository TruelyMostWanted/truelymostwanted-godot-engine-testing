using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>10. Give it your look: one carrot message, it counts by itself. Same as scripts/gd/carrot_toast.gd.</summary>
public partial class CarrotToast : PanelContainer
{
    public ToastMessage Toast { get; set; }

    public override void _Ready()
    {
        ToastServer.ToastRepeated += OnToastRepeated;
        ShowCount(count: ToastServer.GetRepeatCount(toast: Toast));
    }

    public override void _ExitTree()
    {
        ToastServer.ToastRepeated -= OnToastRepeated;
    }

    private void OnToastRepeated(ToastMessage toast, long count)
    {
        if (toast == Toast)
        {
            ShowCount(count: count);
        }
    }

    private void ShowCount(long count)
    {
        GetNode<Label>(path: "Text").Text = count < 2 ? Toast.Text : $"{Toast.Text}\n+{count}";
    }
}
