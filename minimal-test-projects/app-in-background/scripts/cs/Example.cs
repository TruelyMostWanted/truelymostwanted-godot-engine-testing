using Godot;

namespace TruelyInteractive.AppInBackground;

/// <summary>Example of App in the background: the steps of the wiki guide in one scene. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node2D
{
    private int _level = 3;
    private int _coins = 42;
    private double _leftAt;

    public override void _Ready()
    {
        // Steps 3 and 7 before step 1: the name of the signal is printed before the save.
        ApplicationServer.BackgroundEntered += OnLeft;
        ApplicationServer.BackgroundEntered += Save;
        ApplicationServer.BackgroundExited += OnReturned;
        ApplicationServer.FocusExited += OnFocusLost;
        ApplicationServer.FocusEntered += OnFocusBack;
        GetWindow().Minimized += OnMinimized;
        GetWindow().Maximized += OnMaximized;
        GetWindow().Restored += OnRestored;
        GetNode<Button>(path: "TitleBar/Maximize").Pressed += OnMaximizePressed;
        GetNode<Button>(path: "PauseMenu/Center/Box/Rows/Continue").Pressed += OnContinuePressed;
        GetNode<Button>(path: "PauseMenu/Center/Box/Rows/MainMenu").Pressed += OnMainMenuPressed;
        // Only a desktop game in a window of its own can be maximized.
        GetNode<Control>(path: "TitleBar").Visible = OS.HasFeature(tagName: "pc") && !Engine.IsEmbeddedInEditor();
        GD.Print($"Level {_level} started");
        if (DisplayServer.GetName() == "headless")
        {
            PlayWithoutWindow();
        }
    }

    public override void _ExitTree()
    {
        // The server and the window live longer than this scene.
        ApplicationServer.BackgroundEntered -= OnLeft;
        ApplicationServer.BackgroundEntered -= Save;
        ApplicationServer.BackgroundExited -= OnReturned;
        ApplicationServer.FocusExited -= OnFocusLost;
        ApplicationServer.FocusEntered -= OnFocusBack;
        GetWindow().Minimized -= OnMinimized;
        GetWindow().Maximized -= OnMaximized;
        GetWindow().Restored -= OnRestored;
    }

    // Step 2: closing is not the background, so save here too.
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            Save();
        }
    }

    // Step 1
    private void Save()
    {
        var file = new ConfigFile();
        file.SetValue(section: "player", key: "level", value: _level);
        file.SetValue(section: "player", key: "coins", value: _coins);
        file.Save(path: "user://savegame.cfg");
        GD.Print($"Saved: level {_level}, {_coins} coins");
    }

    // Steps 3, 4 and 7
    // No music here: there is no audio file, so only the bus is muted (step 4) and turned down (step 5).
    private void OnLeft()
    {
        GD.Print("background_entered");
        _leftAt = Time.GetUnixTimeFromSystem();
        GetTree().Paused = true;
        AudioServer.SetBusMute(busIdx: 0, enable: true);
    }

    private void OnReturned()
    {
        GD.Print("background_exited");
        GD.Print($"Away for {(int)(Time.GetUnixTimeFromSystem() - _leftAt)} seconds");
        GetNode<Control>(path: "PauseMenu").Show();
        AudioServer.SetBusMute(busIdx: 0, enable: false);
    }

    // Step 5
    private void OnFocusLost()
    {
        GD.Print("focus_exited");
        AudioServer.SetBusVolumeDb(busIdx: 0, volumeDb: -12.0f);
    }

    private void OnFocusBack()
    {
        GD.Print("focus_entered");
        AudioServer.SetBusVolumeDb(busIdx: 0, volumeDb: 0.0f);
    }

    // Step 6
    private void OnMinimized() => GD.Print("minimized");

    private void OnMaximized()
    {
        GD.Print("maximized");
        GetNode<Button>(path: "TitleBar/Maximize").Text = "Restore";
    }

    private void OnRestored()
    {
        GD.Print("restored");
        GetNode<Button>(path: "TitleBar/Maximize").Text = "Maximize";
    }

    private void OnMaximizePressed()
    {
        var window = GetWindow();
        window.Mode = window.Mode == Window.ModeEnum.Maximized ? Window.ModeEnum.Windowed : Window.ModeEnum.Maximized;
    }

    // Step 8
    private void FriendComesOnline()
    {
        if (!ApplicationServer.IsApplicationInBackground())
        {
            ShowHint(text: "A friend is online");
        }
    }

    private void ShowHint(string text) => GD.Print("Hint: ", text);

    private void OnContinuePressed()
    {
        GetNode<Control>(path: "PauseMenu").Hide();
        GetTree().Paused = false;
        FriendComesOnline();
    }

    private void OnMainMenuPressed() => GD.Print("Main Menu");

    // Without a window nothing happens by itself: play a click away, leaving and returning.
    private void PlayWithoutWindow()
    {
        GetTree().Notification(what: (int)NotificationApplicationFocusOut);
        GetTree().Notification(what: (int)NotificationApplicationFocusIn);
        GetTree().Notification(what: (int)NotificationApplicationPaused);
        FriendComesOnline(); // No hint, nobody would see it.
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        GetNode<Button>(path: "PauseMenu/Center/Box/Rows/Continue").EmitSignal(signal: BaseButton.SignalName.Pressed);
        Notification(what: (int)NotificationWMCloseRequest);
        GetTree().Quit();
    }
}
