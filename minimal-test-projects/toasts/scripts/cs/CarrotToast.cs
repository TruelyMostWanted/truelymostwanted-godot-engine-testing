using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>10. Give it your look: one carrot message, it counts by itself. Same as scripts/gd/carrot_toast.gd.</summary>
public partial class CarrotToast : PanelContainer
{
    public ToastMessage Toast { get; set; }

    private Callable _changed;

    public override void _Ready()
    {
        ToastServer.ToastRepeated += OnToastRepeated;
        _changed = Callable.From(OnToastChanged);
        Toast.Connect(signal: Resource.SignalName.Changed, callable: _changed, flags: (uint)ConnectFlags.Deferred);  // A thread may change the text.
        OnToastChanged();
    }

    public override void _ExitTree()
    {
        ToastServer.ToastRepeated -= OnToastRepeated;
        Toast.Disconnect(signal: Resource.SignalName.Changed, callable: _changed);
    }

    private void OnToastChanged()
    {
        ShowCount(count: ToastServer.GetRepeatCount(toast: Toast));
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
