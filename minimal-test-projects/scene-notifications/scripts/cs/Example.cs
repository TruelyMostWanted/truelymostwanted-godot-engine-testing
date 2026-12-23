using Godot;

namespace TruelyInteractive.SceneNotifications;

/// <summary>Minimal example of Scene Notifications: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    // 1. Name your notifications: each name stands here once.
    public static class VillageNotifications
    {
        public static readonly int Day = SceneNotificationServer.RegisterNotification(name: "village/day");
        public static readonly int Night = SceneNotificationServer.RegisterNotification(name: "village/night");
    }

    // Stands for the autoload of the guide.
    public static class World
    {
        public static bool IsNight;
    }

    // 2. React in the lamp.
    public partial class Lamp : PointLight2D
    {
        // 6. Build a lamp at night: it asks for the state.
        public override void _Ready()
        {
            Enabled = World.IsNight;
        }

        public override void _Notification(int what)
        {
            if (what == VillageNotifications.Night)
                Enabled = true;
            else if (what == VillageNotifications.Day)
                Enabled = false;
        }
    }

    public partial class Bakery : StaticBody2D
    {
        public bool IsOpen = true;

        public override void _Notification(int what)
        {
            if (what == VillageNotifications.Night)
                IsOpen = false;
            else if (what == VillageNotifications.Day)
                IsOpen = true;
        }
    }

    public override async void _Ready()
    {
        // The village of the guide.
        var market = new Node2D { Name = "Market" };
        AddChild(market);
        var lamp = new Lamp { Name = "Lamp1" };
        market.AddChild(lamp);
        var bakery = new Bakery { Name = "Bakery" };
        bakery.AddToGroup("shops");
        market.AddChild(bakery);
        var music = new AudioStreamPlayer { Name = "NightMusic" };
        AddChild(music);
        GD.Print("Day: lamp on ", lamp.Enabled, ", bakery open ", bakery.IsOpen);

        // 3. Tell everyone.
        Sunset();
        GD.Print("Night: lamp on ", lamp.Enabled, ", bakery open ", bakery.IsOpen);

        // 4. Tell only some of them.
        GD.Print("Subtree: ", SceneNotificationServer.SendToSubtree(root: market, notification: VillageNotifications.Night));
        GD.Print("Group: ", SceneNotificationServer.SendToGroup(group: "shops", notification: VillageNotifications.Night));
        // The guide tells the class "Animal"; this village has no animals, an engine class works as well.
        GD.Print("Type: ", SceneNotificationServer.SendToType(type: "PointLight2D", notification: VillageNotifications.Night));

        // 5. Spread it over several frames. The guide tells 100 nodes per frame, this small village one.
        SceneNotificationServer.SendToAll(notification: VillageNotifications.Day);
        SceneNotificationServer.NotificationSent += OnNotificationSent;
        SceneNotificationServer.SendToAll(notification: VillageNotifications.Night, nodesPerFrame: 1);
        GD.Print("First frame: lamp on ", lamp.Enabled, ", bakery open ", bakery.IsOpen);
        await ToSignal(SceneNotificationServer.Singleton, SceneNotificationServer.SignalName.NotificationSent);
        GD.Print("All told: lamp on ", lamp.Enabled, ", bakery open ", bakery.IsOpen);

        // 6. Build a lamp at night.
        World.IsNight = true;
        var newLamp = new Lamp();
        market.AddChild(newLamp);
        GD.Print("New lamp on: ", newLamp.Enabled);

        // 7. Save it or send it to other players.
        StringName text = SceneNotificationServer.GetNotificationName(notification: VillageNotifications.Night);
        int number = SceneNotificationServer.RegisterNotification(name: text);
        GD.Print(text, " is the same number: ", number == VillageNotifications.Night);
        GetTree().Quit();
    }

    public override void _ExitTree()
    {
        SceneNotificationServer.NotificationSent -= OnNotificationSent;
    }

    private void Sunset()
    {
        int told = SceneNotificationServer.SendToAll(notification: VillageNotifications.Night);
        GD.Print(told, " nodes know that it is night");
    }

    private void OnNotificationSent(long notification, long nodeCount)
    {
        if (notification == VillageNotifications.Night)
        {
            GetNode<AudioStreamPlayer>(path: "NightMusic").Play();
            GD.Print("Night music starts, ", nodeCount, " nodes were told");
        }
    }
}
