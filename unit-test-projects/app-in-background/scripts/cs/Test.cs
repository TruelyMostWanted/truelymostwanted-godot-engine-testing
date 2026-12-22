using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AppInBackground;

/// <summary>
/// Full API test of App In Background: the signals and the question of ApplicationServer and the window signals.
/// Same tests as scripts/gd/Test.gd.
/// Without a window no system reports anything: leaving and returning are played with GetTree().Notification().
/// The server outlives a test, so every test ends in focus, not in the background and disconnected.
/// </summary>
public partial class Test : FeatureTest
{
    /// <summary>One entry per signal: its name and the answer of IsApplicationInBackground() while it runs.</summary>
    private readonly List<string> _events = new();

    /// <summary>The four application notifications that reached _Notification().</summary>
    private readonly List<string> _notifications = new();

    private int _windowSignals;

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationPaused || what == NotificationApplicationResumed || what == NotificationApplicationFocusOut || what == NotificationApplicationFocusIn)
        {
            _notifications.Add(what.ToString());
        }
    }

    protected override async Task RunTests()
    {
        await TestStart();
        TestLeaveAndReturn();
        TestFocus();
        TestClickAwayThenLeave();
        TestOldNotifications();
        TestDisconnected();
        await TestWindowSignals();
    }

    private async Task TestStart()
    {
        ConnectRecorders();
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        Expect(!ApplicationServer.IsApplicationInBackground(), "a game starts in the foreground");
        ExpectEqual(TakeEvents(), "", "no signal at the start");
        DisconnectRecorders();
    }

    private void TestLeaveAndReturn()
    {
        ConnectRecorders();
        GetTree().Notification(what: (int)NotificationApplicationPaused);
        ExpectEqual(TakeEvents(), "focus_exited false, background_entered true", "leaving: focus_exited, then background_entered");
        Expect(ApplicationServer.IsApplicationInBackground(), "in the background after leaving");
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        ExpectEqual(TakeEvents(), "background_exited false, focus_entered false", "returning: background_exited, then focus_entered");
        Expect(!ApplicationServer.IsApplicationInBackground(), "in the foreground after returning");
        DisconnectRecorders();
    }

    private void TestFocus()
    {
        ConnectRecorders();
        GetTree().Notification(what: (int)NotificationApplicationFocusOut);
        ExpectEqual(TakeEvents(), "focus_exited false", "losing the focus: only focus_exited");
        Expect(!ApplicationServer.IsApplicationInBackground(), "without focus is not in the background");
        GetTree().Notification(what: (int)NotificationApplicationFocusIn);
        ExpectEqual(TakeEvents(), "focus_entered false", "getting the focus: only focus_entered");
        DisconnectRecorders();
    }

    private void TestClickAwayThenLeave()
    {
        ConnectRecorders();
        GetTree().Notification(what: (int)NotificationApplicationFocusOut);
        GetTree().Notification(what: (int)NotificationApplicationPaused);
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        GetTree().Notification(what: (int)NotificationApplicationFocusIn);
        ExpectEqual(TakeEvents(), "focus_exited false, background_entered true, background_exited false, focus_entered false", "click away, then leave: each signal once");
        DisconnectRecorders();
    }

    private void TestOldNotifications()
    {
        _notifications.Clear();
        GetTree().Notification(what: (int)NotificationApplicationFocusOut);
        ExpectEqual(TakeNotifications(), NotificationApplicationFocusOut.ToString(), "_Notification() gets FOCUS_OUT once");
        GetTree().Notification(what: (int)NotificationApplicationPaused);
        ExpectEqual(TakeNotifications(), NotificationApplicationPaused.ToString(), "_Notification() gets PAUSED once");
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        ExpectEqual(TakeNotifications(), NotificationApplicationResumed.ToString(), "_Notification() gets RESUMED once");
        GetTree().Notification(what: (int)NotificationApplicationFocusIn);
        ExpectEqual(TakeNotifications(), NotificationApplicationFocusIn.ToString(), "_Notification() gets FOCUS_IN once");
    }

    private void TestDisconnected()
    {
        ConnectRecorders();
        GetTree().Notification(what: (int)NotificationApplicationPaused);
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        ExpectEqual(TakeEvents(), "focus_exited false, background_entered true, background_exited false, focus_entered false", "connected: all four signals come");
        DisconnectRecorders();
        GetTree().Notification(what: (int)NotificationApplicationPaused);
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        ExpectEqual(TakeEvents(), "", "disconnected: nothing comes");
    }

    /// <summary>With a real window these signals must come, so the test only runs without one.</summary>
    private async Task TestWindowSignals()
    {
        if (DisplayServer.GetName() != "headless")
        {
            GD.Print("  SKIP  no window signal without a window: this run has a window");
            return;
        }
        var window = GetWindow();
        window.Minimized += OnWindowSignal;
        window.Maximized += OnWindowSignal;
        window.Restored += OnWindowSignal;
        _windowSignals = 0;

        GetTree().Notification(what: (int)NotificationApplicationPaused);
        GetTree().Notification(what: (int)NotificationApplicationResumed);
        Window.ModeEnum modeBefore = window.Mode;
        window.Mode = Window.ModeEnum.Maximized;
        window.Mode = modeBefore;
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        ExpectEqual(_windowSignals, 0, "no window signal without a window");

        window.Minimized -= OnWindowSignal;
        window.Maximized -= OnWindowSignal;
        window.Restored -= OnWindowSignal;
    }

    private void ConnectRecorders()
    {
        _events.Clear();
        ApplicationServer.BackgroundEntered += OnBackgroundEntered;
        ApplicationServer.BackgroundExited += OnBackgroundExited;
        ApplicationServer.FocusEntered += OnFocusEntered;
        ApplicationServer.FocusExited += OnFocusExited;
    }

    private void DisconnectRecorders()
    {
        ApplicationServer.BackgroundEntered -= OnBackgroundEntered;
        ApplicationServer.BackgroundExited -= OnBackgroundExited;
        ApplicationServer.FocusEntered -= OnFocusEntered;
        ApplicationServer.FocusExited -= OnFocusExited;
        _events.Clear();
    }

    private void OnBackgroundEntered() => Record(signalName: "background_entered");

    private void OnBackgroundExited() => Record(signalName: "background_exited");

    private void OnFocusEntered() => Record(signalName: "focus_entered");

    private void OnFocusExited() => Record(signalName: "focus_exited");

    private void OnWindowSignal() => _windowSignals++;

    private void Record(string signalName)
        => _events.Add($"{signalName} {(ApplicationServer.IsApplicationInBackground() ? "true" : "false")}");

    /// <summary>The signals since the last call, in their order.</summary>
    private string TakeEvents()
    {
        string text = string.Join(separator: ", ", values: _events);
        _events.Clear();
        return text;
    }

    /// <summary>The notifications since the last call.</summary>
    private string TakeNotifications()
    {
        string text = string.Join(separator: ", ", values: _notifications);
        _notifications.Clear();
        return text;
    }
}
