using Godot;

namespace TruelyInteractive.DatesAndTimes;

/// <summary>Guild event of the guide Dates and Times, steps 1 to 7. Same as scripts/gd/guild_event.gd.</summary>
public partial class GuildEvent : Node
{
    // 1. Give the event a start
    [Export] public Godot.DateTime StartsAt { get; set; } = new Godot.DateTime(year: 2026, month: 12, day: 24, hour: 18, minute: 30, second: 0);

    private int _coins;
    private Label _label;

    // 5. Give a daily reward
    private Godot.DateTime _lastVisit;  // empty on the first visit

    public override async void _Ready()
    {
        _label = GetNode<Label>(path: "Label");
        if (GetTree().CurrentScene != this)
        {
            return;  // The menu of steps 8 to 11 only uses the event.
        }

        var seasonEnd = Godot.DateTime.FromParts(year: 2026, month: 12, day: 31, hour: 23, minute: 0, second: 0, offsetMinutes: Godot.DateTime.Utc);
        GD.Print("Season end: ", seasonEnd);

        // 2. Compare and count down: see _Process()
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        GD.Print("Countdown: ", _label.Text);

        // 3. Show it to the player
        GD.Print(StartsAt);                                                               // 2026-12-24T18:30:00+01:00
        GD.Print(StartsAt.Hour);                                                          // 18
        GD.Print(StartsAt.Weekday == (int)Time.Weekday.Thursday);                         // True
        GD.Print(StartsAt.ToString(format: "dddd, d MMMM yyyy, HH:mm"));                  // Thursday, 24 December 2026, 18:30
        GD.Print(StartsAt.ToString(format: "MMMM d, h:mm tt"));                           // December 24, 6:30 PM
        GD.Print(StartsAt.ToString(format: "HH:mm", offsetMinutes: Godot.DateTime.Utc));  // 17:30

        // 4. Move it or repeat it
        Godot.DateTime moved = StartsAt;
        moved.Hour = 20;                                  // 24 December, 20:30
        moved.ChangeDate(year: 2027, month: 3, day: 31);  // 31 March 2027, 20:30
        StartsAt = moved;
        GD.Print("Moved: ", StartsAt);
        Godot.DateTime next = StartsAt;
        next.AddDays(days: 1);      // tomorrow, 18:30, also when the clocks change
        next.AddMonths(months: 1);  // 31 January becomes 28 or 29 February
        StartsAt = next + Godot.TimeSpan.FromHours(hours: 24);  // exactly 24 hours
        GD.Print("Repeated: ", StartsAt);

        // 5. Give a daily reward
        GiveDailyReward();
        GiveDailyReward();
        GD.Print("Coins: ", _coins);

        // 6. Save it as text
        string text = StartsAt.ToString(offsetMinutes: Godot.DateTime.Utc);  // such as 2026-12-24T17:30:00Z
        StartsAt = Godot.DateTime.Parse(text: text);
        GD.Print(text);

        // 7. Work with Unix time and .NET
        using (var file = FileAccess.Open(path: "user://save.dat", flags: FileAccess.ModeFlags.Write))
        {
            file.StoreString(@string: "saved game");
        }
        var changed = Godot.DateTime.FromUnixTime(unixTime: FileAccess.GetModifiedTime(file: "user://save.dat"));
        System.DateTime netDate = changed;               // UTC
        Godot.DateTime godotDate = System.DateTime.Now;  // the same moment
        GD.Print(netDate.Year);
        GD.Print(godotDate);
        DirAccess.RemoveAbsolute(path: "user://save.dat");

        // 8 to 11: the menu
        AddChild(node: GD.Load<PackedScene>(path: "res://dates-and-times/scenes/event_menu_cs.tscn").Instantiate());
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        GetTree().Quit();
    }

    // 2. Compare and count down
    public override void _Process(double delta)
    {
        Godot.TimeSpan left = StartsAt - Godot.DateTime.Now();
        if (left <= new Godot.TimeSpan())
        {
            return;  // The event has started.
        }
        _label.Text = $"{left.Days} days, {left.ToString(format: "hh:mm:ss")}";
    }

    // 5. Give a daily reward
    public void GiveDailyReward()
    {
        Godot.DateTime today = Godot.DateTime.Now().StartOfDay();
        if (_lastVisit.StartOfDay() < today)
        {
            _coins += 100;
        }
        _lastVisit = Godot.DateTime.Now();
    }
}
