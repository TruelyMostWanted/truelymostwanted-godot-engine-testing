using Godot;

namespace TruelyInteractive.Toasts;

/// <summary>
/// The farm of the guide Toasts, steps 2 to 9, 11 and 12. Same as scripts/gd/farm.gd.
/// The buttons of the scene call these methods, see the signals in the Node dock.
/// </summary>
public partial class Farm : Node2D
{
    // 3. Say more
    [Export] public Texture2D FriendIcon { get; set; }

    // 4. Let important messages through
    private ToastMessage _lost;

    // 5. Change a message while it shows
    private ToastMessage _progress;

    // 8. Play a sound, keep a list
    private readonly System.Collections.Generic.List<ToastMessage> _oldMessages = new();

    /// <summary>For the button of the example.</summary>
    public System.Collections.Generic.IReadOnlyList<ToastMessage> OldMessages => _oldMessages;

    public override void _Ready()
    {
        // 8. Play a sound, keep a list
        ToastServer.ToastShown += OnToastShown;
        ToastServer.ToastClosed += OnToastClosed;
        // 11. Let the player decide
        GetNode<CheckButton>(path: "HUD/SpeakToasts").Toggled += on => AccessibilitySettingsServer.SetSpeakToasts(enabled: on);
        GetNode<CheckButton>(path: "HUD/SlowToasts").Toggled += on => ToastServer.DefaultDuration = Godot.TimeSpan.FromSeconds(seconds: on ? 8 : 4);
    }

    public override void _ExitTree()
    {
        ToastServer.ToastShown -= OnToastShown;
        ToastServer.ToastClosed -= OnToastClosed;
    }

    // 2. Send a message
    public void Save()
    {
        ToastServer.PushText(text: "Game saved", kind: ToastMessage.KindEnum.Success);
    }

    public void Harvest()
    {
        ToastServer.PushText(text: "Carrot harvested");
    }

    // 3. Say more
    public void Greet(string friendName)
    {
        var toast = new ToastMessage
        {
            Text = $"{friendName} is online",
            Icon = FriendIcon,
            Color = Colors.Orchid,
            Duration = Godot.TimeSpan.FromSeconds(seconds: 6),
        };
        ToastServer.PushToast(toast: toast);
    }

    public void WarnStorage()
    {
        ToastServer.PushToast(toast: GD.Load<ToastMessage>(path: "res://toasts/resources/storage_full.tres"));
    }

    // 4. Let important messages through
    private void OnConnectionLost()
    {
        _lost = new ToastMessage
        {
            Title = "Connection lost",
            Text = "Trying again...",
            Kind = ToastMessage.KindEnum.Error,
            Priority = ToastMessage.PriorityEnum.High,
            Persistent = true,
        };
        ToastServer.PushToast(toast: _lost);
    }

    private void OnConnectionBack()
    {
        ToastServer.CloseToast(toast: _lost);
    }

    // 5. Change a message while it shows
    private void OnDownloadStarted()
    {
        _progress = ToastServer.PushText(text: "Loading the map");
        _progress.Persistent = true;
    }

    private void OnDownloadProgress(int percent)
    {
        _progress.Text = $"Loading the map, {percent} %";
    }

    private void OnDownloadFinished()
    {
        _progress.Text = "The map is ready";
        _progress.Kind = ToastMessage.KindEnum.Success;
        _progress.Persistent = false;
    }

    // 6. Hold messages in a cutscene
    public async void PlayCutscene()
    {
        var player = GetNode<AnimationPlayer>(path: "AnimationPlayer");
        ToastServer.Paused = true;
        player.Play(name: "intro");
        await ToSignal(source: player, signal: AnimationPlayer.SignalName.AnimationFinished);
        ToastServer.Paused = false;
    }

    // 7. Choose what a click does
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(action: "close_messages"))
        {
            ToastServer.CloseAllToasts();
        }
    }

    // 8. Play a sound, keep a list
    private void OnToastShown(ToastMessage toast)
    {
        if (toast.Kind == ToastMessage.KindEnum.Error)
        {
            GetNode<AudioStreamPlayer>(path: "ErrorSound").Play();
        }
    }

    private void OnToastClosed(ToastMessage toast, ToastServer.CloseReason reason)
    {
        _oldMessages.Add(item: toast);
    }

    // 12. Send from a thread
    private void LoadLevel()  // runs in a thread
    {
        var level = GD.Load<PackedScene>(path: "res://toasts/levels/winter.tscn");
        ToastServer.PushText(text: "The winter level is ready", kind: ToastMessage.KindEnum.Success);
    }
}
