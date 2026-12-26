using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.Toasts;

/// <summary>
/// Checks of the toasts, one function per requirement of #1242 with the proof "project", then every public name.
/// Same tests as scripts/gd/Test.gd. Each "ERROR" and "WARNING" in the console belongs to a line "expected": the last check counts them.
/// </summary>
public partial class Test : FeatureTest
{
    private const string HudPath = "user://toasts_test_hud_cs.tscn";
    private const string SavePath = "user://toasts_test_achievements_cs.cfg";
    private const ulong LimitMsec = 5000;

    private readonly List<string> _events = new(); // Such as "shown saved", "repeated saved 2", "closed saved Script".
    private readonly LogCounter _log = new();
    private ToastView _view;
    private bool _onlyMainThread = true;
    private int _expectedErrors;

    public partial class LogCounter : Logger
    {
        private int _errors;
        private int _viewWarnings;

        public int Errors => _errors;
        public int ViewWarnings => _viewWarnings;

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            if (errorType != (int)ErrorType.Warning)
            {
                System.Threading.Interlocked.Increment(ref _errors);
            }
            else if ((code + rationale).Contains("ToastView"))
            {
                System.Threading.Interlocked.Increment(ref _viewWarnings);
            }
        }
    }

    /// <summary>The own look of REQ-17: a plain label for information, the usual look for the rest.</summary>
    public partial class OwnView : ToastView
    {
        public override Control _CreateToastControl(ToastMessage toast)
            => toast.Kind == ToastMessage.KindEnum.Info ? new Label { Text = $"own: {toast.Text}" } : null;
    }

    protected override async Task RunTests()
    {
        GetWindow().Size = new Vector2I(1152, 648); // Headless it has 64 x 64 pixels, room for one toast only (REQ-16).
        OS.AddLogger(_log);
        ToastServer.ToastShown += OnToastShown;
        ToastServer.ToastRepeated += OnToastRepeated;
        ToastServer.ToastClosed += OnToastClosed;
        TestDefaults();
        await TestOneLine();
        await TestMessage();
        await TestPlaces();
        await TestPriority();
        await TestRepeat();
        await TestLimit();
        await TestTime();
        await TestPersistent();
        await TestChange();
        await TestCloseAndHold();
        await TestSceneChange();
        await TestPausedGame();
        await TestLook();
        await TestAchievements();
        await TestThread();
        await TestErrors();
        await TestMissingView();
        Expect(_onlyMainThread, "REQ-23: every signal came on the main thread");
        ToastServer.ToastShown -= OnToastShown;
        ToastServer.ToastRepeated -= OnToastRepeated;
        ToastServer.ToastClosed -= OnToastClosed;
        ExpectEqual(_log.Errors, _expectedErrors, "no other error in the console");
        OS.RemoveLogger(_log);
    }

    private void OnToastShown(ToastMessage toast)
    {
        _onlyMainThread = _onlyMainThread && OS.GetThreadCallerId() == OS.GetMainThreadId();
        _events.Add($"shown {toast.Text}");
    }

    private void OnToastRepeated(ToastMessage toast, long count)
        => _events.Add($"repeated {toast.Text} {count}");

    private void OnToastClosed(ToastMessage toast, ToastServer.CloseReason reason)
        => _events.Add($"closed {toast.Text} {reason}");

    // An empty queue with the start values and a view of its own.
    private async Task Start(int places = 3, ToastView view = null)
    {
        FreeView();
        ToastServer.CloseAllToasts();
        ToastServer.Paused = false;
        ToastServer.DefaultDuration = TimeSpan.FromSeconds(4);
        ToastServer.MaxWaitingCount = 20;
        _view = view ?? new ToastView();
        _view.MaxVisibleCount = places;
        AddChild(_view);
        await Frames();
        _events.Clear();
    }

    private void FreeView()
    {
        _view?.Free();
        _view = null;
    }

    private SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    // The server works at the end of a frame, so after two frames its signals are here in both languages.
    private async Task Frames()
    {
        await Frame();
        await Frame();
    }

    private async Task Wait(double seconds)
        => await ToSignal(GetTree().CreateTimer(seconds, processAlways: true, processInPhysics: false, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);

    private async Task<bool> WaitFor(string name)
    {
        ulong end = Time.GetTicksMsec() + LimitMsec;
        while (!_events.Contains(name) && Time.GetTicksMsec() < end)
        {
            await Frame();
        }
        return _events.Contains(name);
    }

    private static ToastMessage Send(string text, ToastMessage.PriorityEnum priority = ToastMessage.PriorityEnum.Normal, double seconds = 0.0)
        => ToastServer.PushToast(new ToastMessage { Text = text, Priority = priority, Duration = TimeSpan.FromSeconds(seconds) });

    private static string Names(IEnumerable<ToastMessage> toasts) => string.Join(", ", toasts.Select(toast => toast.Text));

    private void ExpectQueue(string shown, string waiting, string message)
        => ExpectEqual((Names(ToastServer.GetShownToasts()), Names(ToastServer.GetWaitingToasts())), (shown, waiting), message);

    private static IEnumerable<T> VisibleControls<T>(Node node) where T : Control
    {
        foreach (Node child in node.GetChildren(includeInternal: true))
        {
            if (child is T control && control.IsVisibleInTree())
            {
                yield return control;
            }
            foreach (T inner in VisibleControls<T>(child))
            {
                yield return inner;
            }
        }
    }

    private static List<string> VisibleLabels(Node node) => VisibleControls<Label>(node).Select(label => label.Text).ToList();

    private static TextureRect VisibleIcon(Node node) => VisibleControls<TextureRect>(node).FirstOrDefault();

    private void ExpectEvents(string expected, string message) => ExpectEqual(string.Join(", ", _events), expected, message);

    private void ExpectError(System.Action action, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _log.Errors;
        action();
        ExpectEqual(_log.Errors, before + 1, $"REQ-24: {message} gives one error");
        _expectedErrors++;
    }

    private void TestDefaults()
    {
        ExpectEqual(ToastServer.DefaultDuration, TimeSpan.FromSeconds(4), "default_duration is 4 s");
        ExpectEqual(ToastServer.MaxWaitingCount, 20, "max_waiting_count is 20");
        Expect(!ToastServer.Paused, "paused is off");
        ExpectEqual(ProjectSettings.GetSetting("gui/toasts/default_duration").As<TimeSpan>(), TimeSpan.FromSeconds(4), "project setting of the duration");
        ExpectEqual(ProjectSettings.GetSetting("gui/toasts/max_waiting_count").AsInt32(), 20, "project setting of the limit");
        ExpectEqual(((int)ToastServer.CloseReason.Expired, (int)ToastServer.CloseReason.Player, (int)ToastServer.CloseReason.Script, (int)ToastServer.CloseReason.Dropped, (int)ToastServer.CloseReason.Max), (0, 1, 2, 3, 4), "enum CloseReason");

        var toast = new ToastMessage();
        ExpectEqual((toast.Title, toast.Text, toast.Color), ("", "", new Color(0, 0, 0, 0)), "an empty toast");
        ExpectEqual(toast.Icon, null, "a toast has no icon of its own at first");
        ExpectEqual((toast.Kind, toast.Priority, toast.Persistent, toast.Duration), (ToastMessage.KindEnum.Info, ToastMessage.PriorityEnum.Normal, false, TimeSpan.FromSeconds(0)), "start values of a toast");
        ExpectEqual(((int)ToastMessage.KindEnum.Info, (int)ToastMessage.KindEnum.Success, (int)ToastMessage.KindEnum.Warning, (int)ToastMessage.KindEnum.Error, (int)ToastMessage.KindEnum.Max), (0, 1, 2, 3, 4), "enum Kind");
        ExpectEqual(((int)ToastMessage.PriorityEnum.Low, (int)ToastMessage.PriorityEnum.Normal, (int)ToastMessage.PriorityEnum.High, (int)ToastMessage.PriorityEnum.Max), (0, 1, 2, 3), "enum Priority");

        var view = new ToastView();
        ExpectEqual((view.MaxVisibleCount, view.Closable), (3, true), "start values of a view");
        ExpectEqual((view.HorizontalAlignment, view.VerticalAlignment), (HorizontalAlignment.Right, VerticalAlignment.Top), "a view starts at the top right");
        ExpectEqual((view.AnchorRight, view.AnchorBottom), (1.0f, 1.0f), "a view fills its parent");
        ExpectEqual((view.ProcessMode, view.MouseFilter), (ProcessModeEnum.Always, Control.MouseFilterEnum.Ignore), "a view works in a paused game and lets clicks through");
        view.Closable = false;
        view.HorizontalAlignment = HorizontalAlignment.Center;
        view.VerticalAlignment = VerticalAlignment.Bottom;
        ExpectEqual((view.Closable, view.HorizontalAlignment, view.VerticalAlignment), (false, HorizontalAlignment.Center, VerticalAlignment.Bottom), "properties of a view");
        view.Free();
    }

    private async Task TestOneLine()
    {
        await Start();
        ToastMessage toast = ToastServer.PushText("Rain tomorrow");
        ExpectEqual((toast.Text, toast.Kind), ("Rain tomorrow", ToastMessage.KindEnum.Info), "REQ-1: push_text() returns the toast");
        ExpectEqual(ToastServer.GetRepeatCount(toast), 1, "REQ-1: it was sent once");
        await Frames();
        ExpectQueue("Rain tomorrow", "", "REQ-1: it has a place");
        Expect(VisibleLabels(_view).Contains("Rain tomorrow"), "REQ-1: the text is on the screen");
        ExpectEvents("shown Rain tomorrow", "REQ-19: toast_shown comes once");
        ExpectEqual(ToastServer.PushText("Game saved", ToastMessage.KindEnum.Success).Kind, ToastMessage.KindEnum.Success, "REQ-1: push_text() with a kind");
    }

    private async Task TestMessage()
    {
        await Start();
        var file = GD.Load<ToastMessage>("res://resources/storage_full.tres");
        ExpectEqual((file.Title, file.Text, file.Kind, file.Duration), ("Storage almost full", "Only 8 of 100 places are free.", ToastMessage.KindEnum.Warning, TimeSpan.FromSeconds(6)), "REQ-2: a toast as a file");
        ExpectEqual(ToastServer.PushToast(file), file, "REQ-2: push_toast() returns the same object");
        await Frames();
        List<string> labels = VisibleLabels(_view);
        Expect(labels.Contains(file.Title) && labels.Contains(file.Text), "REQ-2: title and text are on the screen");

        await Start();
        var toast = new ToastMessage { Text = "Mia is online", Color = Colors.Orchid };
        ToastServer.PushToast(toast);
        await Frames();
        ExpectEqual(VisibleIcon(_view)?.SelfModulate, Colors.Orchid, "REQ-2: the icon of the kind takes the color");
        toast.Icon = new PlaceholderTexture2D();
        await Frames();
        ExpectEqual(VisibleIcon(_view)?.Texture, toast.Icon, "REQ-2: an own icon");
        ExpectEqual(VisibleIcon(_view)?.SelfModulate, Colors.White, "REQ-2: an own icon keeps its colors");

        await Start();
        Send("short", seconds: 0.2);
        Send("long");
        Expect(await WaitFor("closed short Expired"), "REQ-2: a lifetime of its own");
        ExpectQueue("long", "", "REQ-2: the other one stays for the default time");
    }

    private async Task TestPlaces()
    {
        await Start(2);
        ToastMessage first = Send("a");
        Send("b");
        Send("c");
        Send("d");
        await Frames();
        ExpectQueue("a, b", "c, d", "REQ-4: two places, the others wait in order");
        ToastServer.CloseToast(first);
        await Frames();
        ExpectQueue("b, c", "d", "REQ-4: the next one takes the free place");
        _view.MaxVisibleCount = 1;
        await Frames();
        ExpectQueue("c", "b, d", "REQ-4: with fewer places the oldest goes back to the queue");
    }

    private async Task TestPriority()
    {
        await Start(1);
        Send("low", ToastMessage.PriorityEnum.Low);
        ToastMessage normal = Send("normal");
        Send("high", ToastMessage.PriorityEnum.High);
        await Frames();
        ExpectQueue("high", "normal, low", "REQ-5: the more important one comes first");
        normal.Priority = ToastMessage.PriorityEnum.Low;
        ExpectQueue("high", "low, normal", "REQ-5: a new priority changes the place in the queue");

        await Start(1);
        Send("harvest", ToastMessage.PriorityEnum.Low, 1.5);
        await Frames();
        await Wait(1.0);
        ToastMessage lost = Send("lost", ToastMessage.PriorityEnum.High);
        await Frames();
        ExpectQueue("lost", "harvest", "REQ-5: the less important one makes room");
        ToastServer.CloseToast(lost);
        await Frames();
        ulong from = Time.GetTicksMsec();
        ExpectQueue("harvest", "", "REQ-5: it comes back");
        ExpectEqual(_events.Count(name => name == "shown harvest"), 2, "REQ-19: toast_shown comes again when it returns");
        Expect(await WaitFor("closed harvest Expired"), "REQ-5: it goes after its time");
        Expect(Time.GetTicksMsec() - from < 1200, "REQ-5: it stays only for the rest of its 1.5 s");
    }

    private async Task TestRepeat()
    {
        await Start(1);
        ToastMessage carrot = ToastServer.PushText("carrot");
        ExpectEqual(ToastServer.PushText("carrot"), carrot, "REQ-6: an equal text returns the first toast");
        ToastServer.PushToast(carrot);
        ExpectEqual(ToastServer.GetRepeatCount(carrot), 3, "REQ-6: the same object counts too");
        ToastMessage melon = ToastServer.PushText("melon");
        ToastServer.PushText("melon");
        await Frames();
        Expect(VisibleLabels(_view).Contains("x3"), "REQ-6: the counter is on the screen");
        ExpectQueue("carrot", "melon", "REQ-6: each one is in the queue once");
        ExpectEqual(ToastServer.GetRepeatCount(melon), 2, "REQ-6: it counts while it waits");
        ExpectEqual((_events.Count(name => name == "repeated carrot 3"), _events.Count(name => name == "repeated carrot 2")), (1, 0), "REQ-19: several in one frame give one toast_repeated");
        ExpectEqual(ToastServer.PushText("carrot", ToastMessage.KindEnum.Success) == carrot, false, "REQ-6: another kind is another toast");

        await Start();
        ToastMessage again = Send("again", seconds: 1.0);
        await Frames();
        await Wait(0.7);
        ToastServer.PushToast(again);
        await Wait(0.7);
        ExpectQueue("again", "", "REQ-6: its time started again");
    }

    private async Task TestLimit()
    {
        await Start(1);
        ToastServer.MaxWaitingCount = 2;
        Send("shown");
        Send("old low", ToastMessage.PriorityEnum.Low);
        Send("new low", ToastMessage.PriorityEnum.Low);
        Send("normal");
        await Frames();
        ExpectQueue("shown", "normal, new low", "REQ-7: two may wait");
        Expect(_events.Contains("closed old low Dropped"), "REQ-7: the oldest of the least important ones is dropped");
        ToastServer.MaxWaitingCount = 1;
        ExpectQueue("shown", "normal", "REQ-7: a smaller limit drops at once");
        await Frames();
        Expect(_events.Contains("closed new low Dropped"), "REQ-19: toast_closed says why, also if it never was on the screen");
    }

    private async Task TestTime()
    {
        await Start();
        Send("hidden", seconds: 0.2);
        _view.Hide();
        await Wait(0.5);
        Expect(!_events.Contains("closed hidden Expired"), "REQ-8: no time runs while the view is hidden");
        _view.Show();
        Expect(await WaitFor("closed hidden Expired"), "REQ-8: it goes on when the view is back");

        await Start();
        Send("loading", seconds: 0.4);
        await Frames();
        OS.DelayMsec(600);
        await Frames();
        ExpectQueue("loading", "", "REQ-8: a long frame does not swallow a toast");
    }

    private async Task TestPersistent()
    {
        await Start();
        var toast = new ToastMessage { Text = "lost", Duration = TimeSpan.FromSeconds(0.2), Persistent = true };
        ToastServer.PushToast(toast);
        await Wait(0.6);
        ExpectQueue("lost", "", "REQ-9: it stays longer than its duration");
        Expect(ToastServer.CloseToast(toast), "REQ-9: close_toast() finds it");
        Expect(!ToastServer.CloseToast(toast), "REQ-9: the second time it is gone");
        await Frames();
        ExpectEvents("shown lost, closed lost Script", "REQ-19: shown, then closed by the script");
    }

    private async Task TestChange()
    {
        await Start();
        ToastMessage toast = ToastServer.PushText("map 0 %");
        toast.Persistent = true;
        await Frames();
        toast.Text = "map 50 %";
        await Frames();
        List<string> labels = VisibleLabels(_view);
        Expect(labels.Contains("map 50 %") && !labels.Contains("map 0 %"), "REQ-10: the new text is on the screen");
        ExpectEvents("shown map 0 %", "REQ-10: it did not appear again");
        toast.Text = "map ready";
        toast.Duration = TimeSpan.FromSeconds(0.2);
        toast.Persistent = false;
        Expect(await WaitFor("closed map ready Expired"), "REQ-10: without persistent it goes after its time");
    }

    private async Task TestCloseAndHold()
    {
        await Start(1);
        ToastMessage first = Send("first");
        Send("second");
        Send("third");
        await Frames();
        ToastServer.CloseToast(first);
        await Frames();
        ExpectQueue("second", "third", "REQ-11: a script closes one");
        ToastServer.CloseAllToasts();
        ExpectQueue("", "", "REQ-11: a script closes all");
        await Frames();
        Expect(_events.Contains("closed second Script") && _events.Contains("closed third Script"), "REQ-19: each one says that a script closed it");

        await Start();
        Send("before", seconds: 0.4);
        await Frames();
        ToastServer.Paused = true;
        Send("during");
        await Wait(0.8);
        Expect(!VisibleLabels(_view).Contains("before"), "REQ-11: nothing is on the screen in a cutscene");
        ExpectQueue("before", "during", "REQ-11: no time runs, sending works");
        ToastServer.Paused = false;
        await Frames();
        ExpectQueue("before, during", "", "REQ-11: afterwards all are there");
        Expect(VisibleLabels(_view).Contains("before"), "REQ-11: and back on the screen");
    }

    private async Task TestSceneChange()
    {
        await Start();
        FreeView();
        var hud = new CanvasLayer();
        var toasts = new ToastView { Name = "Toasts" };
        hud.AddChild(toasts);
        toasts.Owner = hud;
        var scene = new PackedScene();
        scene.Pack(hud);
        hud.Free();
        ExpectEqual(ResourceSaver.Save(scene, HudPath), Error.Ok, "REQ-14: a scene with its own view");

        SceneTree tree = GetTree();
        tree.CurrentScene = null; // Otherwise the change frees this test.
        tree.ChangeSceneToFile(HudPath);
        await ToSignal(tree, SceneTree.SignalName.SceneChanged);
        Send("saved");
        await Frames();
        ulong oldScene = tree.CurrentScene.GetInstanceId();
        tree.ChangeSceneToFile(HudPath);
        await ToSignal(tree, SceneTree.SignalName.SceneChanged);
        await Frames();
        Expect(tree.CurrentScene.GetInstanceId() != oldScene, "REQ-14: the scene changed");
        ExpectQueue("saved", "", "REQ-14: the toast is still there");
        Expect(VisibleLabels(tree.CurrentScene).Contains("saved"), "REQ-14: the view of the new scene shows it");
        Expect(!_events.Contains("closed saved Script") && !_events.Contains("closed saved Expired"), "REQ-14: it was never closed");
        tree.CurrentScene.Free();
        tree.CurrentScene = this;
        DirAccess.RemoveAbsolute(HudPath);
    }

    private async Task TestPausedGame()
    {
        await Start();
        GetTree().Paused = true;
        Engine.TimeScale = 0.0;
        Send("saved", seconds: 0.2);
        Expect(await WaitFor("closed saved Expired"), "REQ-15: it comes and goes in a paused game with a time scale of 0");
        Expect(_events.Contains("shown saved"), "REQ-15: it was on the screen");
        GetTree().Paused = false;
        Engine.TimeScale = 100.0;
        Send("fast", seconds: 1.0);
        await Wait(0.4);
        Engine.TimeScale = 1.0;
        ExpectQueue("fast", "", "REQ-15: a fast game does not shorten it");
    }

    private async Task TestLook()
    {
        await Start();
        _view.AddThemeColorOverride("success_color", Colors.Red);
        ToastServer.PushText("saved", ToastMessage.KindEnum.Success);
        await Frames();
        ExpectEqual(VisibleIcon(_view)?.SelfModulate, Colors.Red, "REQ-17: the look follows the theme");

        await Start();
        ToastServer.PushText("saved", ToastMessage.KindEnum.Success).Color = Colors.Magenta;
        await Frames();
        ExpectEqual(VisibleIcon(_view)?.SelfModulate, Colors.Magenta, "REQ-3: a color of its own");
        AccessibilitySettingsServer.SetColorScheme(AccessibilitySettingsServer.ColorScheme.HighContrastDark);
        await Frames();
        ExpectEqual(VisibleIcon(_view)?.SelfModulate, AccessibilitySettingsServer.GetActiveColorScheme().OkColor, "REQ-22: high contrast wins over it");
        AccessibilitySettingsServer.SetColorScheme(AccessibilitySettingsServer.ColorScheme.Default);

        await Start(3, new OwnView());
        ToastServer.PushText("carrot");
        ToastServer.PushText("saved", ToastMessage.KindEnum.Success);
        await Frames();
        List<string> labels = VisibleLabels(_view);
        Expect(labels.Contains("own: carrot"), "REQ-17: a control of my own");
        Expect(labels.Contains("saved"), "REQ-17: null takes the usual look");
    }

    private async Task TestAchievements()
    {
        await Start();
        AchievementsServer.SavePath = SavePath;
        var achievement = new Achievement { Id = "green_thumb", DisplayName = "Green Thumb", Description = "Harvest 100 plants" };
        AchievementsServer.AddAchievements(new Achievements { Id = "toasts", Entries = new Godot.Collections.Array<Achievement> { achievement } });
        var popup = new AchievementPopup { Duration = 6.0 };
        AddChild(popup);
        Expect(!popup.ShowAsToast, "REQ-20: show_as_toast is off");
        popup.ShowAchievement("toasts/green_thumb");
        await Frames();
        ExpectEqual(popup.GetCurrentAchievement().ToString(), "toasts/green_thumb", "REQ-20: the popup works as before");
        ExpectQueue("", "", "REQ-20: and sends no toast");
        popup.ShowAsToast = true;
        await Frames();
        Expect(!popup.Visible, "REQ-20: with show_as_toast the popup hides");
        ExpectQueue("Harvest 100 plants", "", "REQ-20: its achievement moves to the queue");

        ToastServer.CloseAllToasts();
        await Frames();
        AchievementsServer.Unlock("toasts/green_thumb");
        await Frames();
        var shown = ToastServer.GetShownToasts();
        if (ExpectEqual(shown.Count, 1, "REQ-20: an unlocked achievement is a toast"))
        {
            ToastMessage toast = shown[0];
            ExpectEqual((toast.Title, toast.Text, toast.Kind, toast.Duration), ("Green Thumb", "Harvest 100 plants", ToastMessage.KindEnum.Success, TimeSpan.FromSeconds(6)), "REQ-20: name, description, kind and time");
        }
        ExpectEqual((popup.Visible, popup.GetCurrentAchievement().ToString(), popup.GetQueuedCount()), (false, "", 0), "REQ-20: the popup has nothing to show");
        popup.Free();
        AchievementsServer.UnloadAchievements("toasts");
        AchievementsServer.SavePath = "";
        AchievementsServer.Load(); // The player file again, so quitting saves nothing of the test.
        DirAccess.RemoveAbsolute(SavePath);
    }

    private async Task TestThread()
    {
        await Start();
        if (OS.HasFeature("nothreads"))
        {
            Callable.From(() => { ToastServer.PushText("level ready"); }).CallDeferred();
        }
        else
        {
            var thread = new System.Threading.Thread(() => ToastServer.PushText("level ready"));
            thread.Start();
            thread.Join();
        }
        await Frames();
        ExpectQueue("level ready", "", "REQ-23: a loading thread sends a toast");
    }

    private async Task TestErrors()
    {
        await Start();
        ExpectError(() => ExpectEqual(ToastServer.PushText(""), null, "REQ-24: no toast without a text"), "an empty text");
        ExpectError(() => ExpectEqual(ToastServer.PushToast(new ToastMessage()), null, "REQ-24: no toast without text and title"), "an empty toast");
        ExpectError(() => ExpectEqual(ToastServer.PushToast(null), null, "REQ-24: null is no toast"), "null");
        ExpectError(() => ToastServer.PushText("text", (ToastMessage.KindEnum)99), "an unknown kind");
        var toast = new ToastMessage();
        ExpectError(() => toast.Duration = TimeSpan.FromSeconds(-1), "a negative duration");
        ExpectEqual(toast.Duration, TimeSpan.FromSeconds(0), "REQ-24: the duration did not change");
        ExpectError(() => ToastServer.DefaultDuration = TimeSpan.FromSeconds(0), "a default duration of 0");
        ExpectEqual(ToastServer.DefaultDuration, TimeSpan.FromSeconds(4), "REQ-24: the default duration did not change");
        ExpectError(() => ToastServer.MaxWaitingCount = -1, "a negative limit");
        ExpectEqual(ToastServer.MaxWaitingCount, 20, "REQ-24: the limit did not change");
        ExpectError(() => _view.MaxVisibleCount = 0, "a view without a place");
        ExpectEqual(_view.MaxVisibleCount, 3, "REQ-24: the number of places did not change");
        ExpectEqual((ToastServer.CloseToast(null), ToastServer.GetRepeatCount(null)), (false, 0), "null in the queue is no error");
        ExpectQueue("", "", "REQ-24: nothing wrong is in the queue");
        ToastServer.PushText("fine");
        await Frames();
        ExpectQueue("fine", "", "REQ-24: the game goes on");
    }

    private async Task TestMissingView()
    {
        await Start();
        FreeView();
        GD.Print("  expected warning: no visible ToastView");
        Send("nobody sees me");
        await Wait(2.0);
        ExpectEqual(_log.ViewWarnings, 0, "REQ-24: no warning in the first seconds");
        ulong end = Time.GetTicksMsec() + LimitMsec;
        while (_log.ViewWarnings == 0 && Time.GetTicksMsec() < end)
        {
            await Frame();
        }
        await Wait(0.5);
        ExpectEqual(_log.ViewWarnings, 1, "REQ-24: one warning that a ToastView is missing");
        ExpectQueue("", "nobody sees me", "REQ-24: the toast waits");
        ToastServer.CloseAllToasts();
        await Frames();
    }
}
