using Godot;

namespace TruelyInteractive.DeviceNotifications;

/// <summary>Example of Device Notifications: steps 2 to 5 of the wiki guide in one farm. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node2D
{
    // Step 2, "Plant"
    public async void PlantCarrots()
    {
        if (!DeviceNotificationServer.IsSchedulingSupported())
            return;

        if (DeviceNotificationServer.GetPermissionState() == DeviceNotificationServer.PermissionState.NotAsked)
        {
            DeviceNotificationServer.RequestPermission();
            await ToSignal(source: DeviceNotificationServer.Singleton, signal: DeviceNotificationServerInstance.SignalName.PermissionAnswered);
        }

        Error error = DeviceNotificationServer.ScheduleNotification(
            id: "farm/carrots",
            title: Tr(message: "Your carrots are ripe"),
            text: Tr(message: "12 plants are waiting."),
            delay: Godot.TimeSpan.FromHours(hours: 4));
        if (error == Error.Unauthorized)
            GetNode<Label>(path: "HUD/Hint").Text = Tr(message: "Switch on messages in the settings of your phone.");
    }

    // Step 3, "Harvest"
    public void Harvest()
    {
        DeviceNotificationServer.CancelNotification(id: "farm/carrots");
    }

    public void StartNewGame()
    {
        DeviceNotificationServer.CancelAllNotifications();
    }

    public void PrintPlanned()
    {
        foreach (string id in DeviceNotificationServer.GetScheduledIds())
            GD.Print(id); // farm/carrots
    }

    // Step 4
    public override void _Ready()
    {
        DeviceNotificationServer.NotificationOpened += OnNotificationOpened;
        // Step 5: the market opens as soon as the player looks at another window.
        GetWindow().FocusExited += OpenMarket;
        if (DisplayServer.GetName() == "headless")
            PlayWithoutWindow();
    }

    public override void _ExitTree()
    {
        DeviceNotificationServer.NotificationOpened -= OnNotificationOpened;
        GetWindow().FocusExited -= OpenMarket;
    }

    private void OnNotificationOpened(string id)
    {
        GetNode<Label>(path: "HUD/Tapped").Text = $"Tapped: {id}";
        if (id == "farm/carrots")
            GetNode<Camera2D>(path: "Camera2D").Position = GetNode<Node2D>(path: "CarrotField").Position;
    }

    // Step 5
    public void OpenMarket()
    {
        if (DeviceNotificationServer.IsSupported() && !GetWindow().HasFocus())
            DeviceNotificationServer.ShowNotification(id: "farm/market", title: "The market opens", text: "Sell your carrots for the next 10 minutes.");
    }

    // Without a window nothing is sent: call every step once.
    private void PlayWithoutWindow()
    {
        GD.Print("Messages are supported: ", DeviceNotificationServer.IsSupported());
        PlantCarrots();
        PrintPlanned();
        OpenMarket();
        Harvest();
        StartNewGame();
        GetTree().Quit();
    }
}
