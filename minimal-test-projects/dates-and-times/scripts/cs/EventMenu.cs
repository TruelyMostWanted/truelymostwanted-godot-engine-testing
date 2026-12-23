using Godot;

namespace TruelyInteractive.DatesAndTimes;

/// <summary>Menu of the guild event, steps 8 to 11 of the guide Dates and Times. Same as scripts/gd/event_menu.gd.</summary>
public partial class EventMenu : VBoxContainer
{
    private GuildEvent _event;
    private Label _label;

    public override void _Ready()
    {
        // 8. Let the player pick a date
        var guildEvent = GetNode<GuildEvent>(path: "GuildEvent");
        _event = guildEvent;
        _label = GetNode<Label>(path: "Label");
        var picker = GetNode<DateTimePicker>(path: "DateTimePicker");
        picker.MinValue = Godot.DateTime.Now();
        picker.Value = guildEvent.StartsAt;
        picker.ValueChanged += (value) => guildEvent.StartsAt = value;
        picker.FocusFirstField();  // for players with a gamepad
        GD.Print("Picker: ", picker.Value);

        // 9. Save room with a button
        var startButton = GetNode<DateTimePickerButton>(path: "StartButton");
        startButton.TextFormat = "d MMM, HH:mm";  // 24 Dec, 18:30
        startButton.Value = guildEvent.StartsAt;
        startButton.ValueChanged += (value) => guildEvent.StartsAt = value;
        startButton.PopupClosed += SaveGame;  // once, not on every step
        GD.Print("Button: ", startButton.Text);
        startButton.GetPopup().Popup();  // As a click on the button and one outside.
        startButton.GetPopup().Hide();

        // 10. Ask in a dialog
        var dialog = GetNode<DateTimeDialog>(path: "DateTimeDialog");
        dialog.Value = guildEvent.StartsAt;
        dialog.ValueSelected += (value) => guildEvent.StartsAt = value;
        dialog.PopupCentered();
        dialog.GetPicker().Value = new Godot.DateTime(year: 2026, month: 12, day: 31, hour: 20, minute: 0, second: 0);  // As the player.
        dialog.GetOkButton().EmitSignal(signal: BaseButton.SignalName.Pressed);
        GD.Print("Event after OK: ", guildEvent.StartsAt);

        // 11. Ask for a birthday
        var birthdayButton = GetNode<DateTimePickerButton>(path: "BirthdayButton");
        birthdayButton.TimeVisible = false;
        birthdayButton.ClearButtonVisible = true;
        birthdayButton.OffsetMinutes = Godot.DateTime.Utc;
        birthdayButton.PlaceholderText = "Your birthday";
        ShowBirthday(birthday: new Godot.DateTime());
        GD.Print(_label.Text);
        ShowBirthday(birthday: Godot.DateTime.FromParts(year: 2000, month: 12, day: 24, offsetMinutes: Godot.DateTime.Utc));
        GD.Print(_label.Text);
    }

    // 9. Save room with a button
    private void SaveGame()
    {
        GD.Print("Saved: ", _event.StartsAt);
    }

    // 11. Ask for a birthday
    private void ShowBirthday(Godot.DateTime birthday)
    {
        _label.Text = birthday.IsEmpty() ? "Unknown" : birthday.ToString(format: "d MMMM", offsetMinutes: Godot.DateTime.Utc);
    }
}
