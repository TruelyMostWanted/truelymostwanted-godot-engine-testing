using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.TweenTransitions;

/// <summary>Checks of Tween Transitions. Same tests as scripts/gd/Test.gd. The error checks print engine errors on
/// purpose. A scene change only replaces a child of the root that the test made, so the runner is never freed.</summary>
public partial class Test : FeatureTest
{
    private const string Garden = "res://resources/garden.tscn";
    private const string Missing = "res://resources/missing.tscn";
    private const string Broken = "user://broken_garden.tscn";

    protected override async Task RunTests()
    {
        await NextFrame();
        await TestStepOrder();
        await TestSceneChange();
        await TestScreenNeverStays();
        await TestErrors();
        await TestSecondTransition();
        await TestPauseMenu();
        await TestRefusedFromPauseMenu();
        await TestReducedMotion();
    }

    private async Task NextFrame() => await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitUntil(System.Func<bool> condition, ulong timeoutMsec = 8000)
    {
        ulong start = Time.GetTicksMsec();
        while (!condition())
        {
            if (Time.GetTicksMsec() - start > timeoutMsec)
            {
                return false;
            }

            await NextFrame();
        }

        return true;
    }

    // A step after the transition runs at the earliest one frame after the screen is gone.
    private async Task WaitFrames(int count = 3)
    {
        for (int i = 0; i < count; i++)
        {
            await NextFrame();
        }
    }

    private TransitionScreen FindScreen()
    {
        foreach (Node child in GetTree().Root.GetChildren())
        {
            if (child is TransitionScreen screen && !screen.IsQueuedForDeletion())
            {
                return screen;
            }
        }

        return null;
    }

    private bool ScreenGone() => FindScreen() == null;

    private bool IsFadingOut() => FindScreen()?.GetState() == TransitionScreen.State.FadingOut;

    // A child of the root that stands for the scene of the game.
    private Node EnterOldScene()
    {
        var old = new Node { Name = "House" };
        GetTree().Root.AddChild(node: old);
        GetTree().CurrentScene = old;
        return old;
    }

    private async Task LeaveOldScene()
    {
        Node current = GetTree().CurrentScene;
        GetTree().CurrentScene = this;
        if (current != null && current != this)
        {
            current.QueueFree();
        }

        await NextFrame();
    }

    private async Task TestStepOrder()
    {
        var order = new List<string>();
        Node scene = GetTree().CurrentScene;
        Tween tween = GetTree().CreateTween();
        tween.TweenCallback(callback: Callable.From(action: () => order.Add("before")));
        TransitionScreenTweener step = tween.TweenTransitionScreen();
        step.SetCoveredCallback(callback: Callable.From(action: () => order.Add("covered")));
        tween.TweenCallback(callback: Callable.From(action: () =>
        {
            TransitionScreen screen = FindScreen();
            order.Add(screen == null || screen.GetFade() == 0.0f ? "after" : "after while covered");
        }));
        Expect(await WaitUntil(() => order.Count >= 3), "REQ-1: the tween runs a step before and after the transition");
        ExpectEqual(string.Join(",", order), "before,covered,after", "REQ-1, REQ-2: order of the steps, the next one after the picture is back");
        ExpectEqual(step.GetError(), Error.Ok, "REQ-11: no error after a good run");
        Expect(GetTree().CurrentScene == scene, "REQ-4: without a path the scene stays");
        Expect(await WaitUntil(ScreenGone), "the screen is gone");
    }

    private async Task TestSceneChange()
    {
        Node old = EnterOldScene();
        ulong oldId = old.GetInstanceId();
        bool oldInDark = false;
        bool after = false;
        ulong time = 0;
        var slow = new TransitionScreen { MinDuration = 1.0 };
        var slowScreen = new PackedScene();
        slowScreen.Pack(path: slow);
        slow.Free();
        ulong start = Time.GetTicksMsec();
        Tween tween = GetTree().CreateTween();
        TransitionScreenTweener step = tween.TweenTransitionScreen(path: Garden, transitionScene: slowScreen);
        step.SetCoveredCallback(callback: Callable.From(action: () =>
            oldInDark = GodotObject.IsInstanceIdValid(id: oldId) && GetTree().CurrentScene.GetInstanceId() == oldId));
        tween.TweenCallback(callback: Callable.From(action: () =>
        {
            after = true;
            time = Time.GetTicksMsec() - start;
        }));
        Expect(await WaitUntil(() => after), "REQ-2, REQ-22: the next step starts after the change");
        Expect(time >= 1000, $"REQ-2: the next step waits as long as the screen takes ({time} ms)");
        Expect(oldInDark, "REQ-3: the old scene is still there while the picture is dark");
        Expect(!GodotObject.IsInstanceIdValid(id: oldId), "REQ-3: the old scene is left");
        ExpectEqual(GetTree().CurrentScene.Name.ToString(), "Garden", "REQ-3: the next scene is the current one");
        ExpectEqual(step.GetError(), Error.Ok, "REQ-11: no error after a scene change");
        await LeaveOldScene();
    }

    private async Task TestScreenNeverStays()
    {
        int covered = 0;
        int after = 0;
        Callable onCovered = Callable.From(action: () => { covered++; });
        Callable onAfter = Callable.From(action: () => { after++; });

        Tween killed = GetTree().CreateTween();
        killed.TweenTransitionScreen().SetCoveredCallback(callback: onCovered);
        killed.TweenCallback(callback: onAfter);
        Expect(await WaitUntil(() => FindScreen() != null), "a screen starts");
        killed.Kill();
        Expect(await WaitUntil(ScreenGone), "REQ-7: the picture comes back if the tween is killed");
        ExpectEqual(covered, 1, "REQ-7: the covered callback of a killed tween still runs");
        await WaitFrames();
        ExpectEqual(after, 0, "REQ-7: the later steps of a killed tween do not run");

        Tween paused = GetTree().CreateTween();
        paused.TweenTransitionScreen().SetCoveredCallback(callback: Callable.From(action: () => { }));
        paused.TweenCallback(callback: onAfter);
        await WaitUntil(() => FindScreen() != null);
        GetTree().Paused = true;
        Expect(await WaitUntil(ScreenGone), "REQ-7: the picture comes back if the game is paused");
        await WaitFrames();
        ExpectEqual(after, 0, "REQ-7: the tween waits while the game is paused");
        GetTree().Paused = false;
        Expect(await WaitUntil(() => after == 1), "REQ-7: the tween goes on after the pause");

        var door = new Node();
        AddChild(node: door);
        Tween bound = door.CreateTween();
        bound.TweenTransitionScreen().SetCoveredCallback(callback: Callable.From(action: () => { }));
        bound.TweenCallback(callback: onAfter);
        await WaitUntil(() => FindScreen() != null);
        door.QueueFree();
        Expect(await WaitUntil(ScreenGone), "REQ-7: the picture comes back if the node of the tween is gone");
        await WaitFrames();
        ExpectEqual(after, 1, "REQ-7: the later steps of a freed node do not run");
    }

    // Runs one transition to `path` and returns the error that the next step sees, or null if it never ran.
    private async Task<Error?> ErrorOf(string path)
    {
        Error? error = null;
        Tween tween = GetTree().CreateTween();
        TransitionScreenTweener step = tween.TweenTransitionScreen(path: path);
        tween.TweenCallback(callback: Callable.From(action: () => { error = step.GetError(); }));
        await WaitUntil(() => error != null);
        await WaitUntil(ScreenGone);
        return error;
    }

    private async Task TestErrors()
    {
        Node old = EnterOldScene();
        Error? missing = await ErrorOf(Missing);
        Expect(missing == Error.CantOpen, $"REQ-9, REQ-11: a wrong path is reported to the next step (got {missing})");
        Expect(GetTree().CurrentScene == old, "REQ-9: the scene stays with a wrong path");

        using (FileAccess file = FileAccess.Open(path: Broken, flags: FileAccess.ModeFlags.Write))
        {
            file.StoreString("this is no scene");
        }

        Error? broken = await ErrorOf(Broken);
        Expect(broken != null && broken != Error.Ok, $"REQ-10, REQ-11: a scene that cannot be loaded is reported to the next step (got {broken})");
        Expect(GetTree().CurrentScene == old, "REQ-10: the old scene stays");
        Expect(ScreenGone(), "REQ-10: the picture comes back");
        DirAccess.RemoveAbsolute(path: Broken);
        await LeaveOldScene();
    }

    private async Task TestSecondTransition()
    {
        Error? first = null;
        Error? second = null;
        Tween firstTween = GetTree().CreateTween();
        TransitionScreenTweener firstStep = firstTween.TweenTransitionScreen();
        firstStep.SetCoveredCallback(callback: Callable.From(action: () => { }));
        firstTween.TweenCallback(callback: Callable.From(action: () => { first = firstStep.GetError(); }));
        await WaitUntil(() => FindScreen() != null);
        Tween secondTween = GetTree().CreateTween();
        TransitionScreenTweener secondStep = secondTween.TweenTransitionScreen();
        secondTween.TweenCallback(callback: Callable.From(action: () => { second = secondStep.GetError(); }));
        Expect(await WaitUntil(() => first != null && second != null), "both tweens go on");
        Expect(second == Error.Busy, $"REQ-12: a second transition is refused (got {second})");
        Expect(first == Error.Ok, $"REQ-12: the first one is not disturbed (got {first})");
        await WaitUntil(ScreenGone);
    }

    private async Task TestPauseMenu()
    {
        bool after = false;
        GetTree().Paused = true;
        Tween tween = GetTree().CreateTween();
        tween.SetPauseMode(mode: Tween.TweenPauseMode.Process);
        tween.TweenTransitionScreen().SetCoveredCallback(callback: Callable.From(action: () => { GetTree().Paused = false; }));
        tween.TweenCallback(callback: Callable.From(action: () => { after = true; }));
        Expect(await WaitUntil(() => after), "REQ-16: a transition starts from a pause menu");
        Expect(!GetTree().Paused, "REQ-16: the covered callback ends the pause");
        GetTree().Paused = false;
        await WaitUntil(ScreenGone);
    }

    // Quit to the title while the picture of another transition comes back.
    private async Task TestRefusedFromPauseMenu()
    {
        bool covered = false;
        Error? error = null;
        var slow = new TransitionScreen { FadeOutDuration = 1.0 };
        var slowScreen = new PackedScene();
        slowScreen.Pack(path: slow);
        slow.Free();
        GetTree().CreateTween().TweenTransitionScreen(path: "", transitionScene: slowScreen).SetCoveredCallback(callback: Callable.From(action: () => { }));
        Expect(await WaitUntil(IsFadingOut), "the picture of the first transition comes back");
        GetTree().Paused = true;
        Tween tween = GetTree().CreateTween();
        tween.SetPauseMode(mode: Tween.TweenPauseMode.Process);
        TransitionScreenTweener step = tween.TweenTransitionScreen();
        step.SetCoveredCallback(callback: Callable.From(action: () =>
        {
            covered = true;
            GetTree().Paused = false;
        }));
        tween.TweenCallback(callback: Callable.From(action: () =>
        {
            error = step.GetError();
            if (error != Error.Ok)
            {
                GetTree().Paused = false;
            }
        }));
        Expect(await WaitUntil(() => error != null), "REQ-12, REQ-16: the tween goes on after a refused step, also in the pause");
        Expect(error == Error.Busy, $"REQ-12, REQ-16: the refused step reports why (got {error})");
        Expect(!covered, "REQ-12: the covered callback of a refused step does not run");
        Expect(!GetTree().Paused, "REQ-16: get_error() lets the game end the pause");
        GetTree().Paused = false;
        await WaitUntil(ScreenGone);
    }

    private async Task TestReducedMotion()
    {
        var own = new TransitionScreen { Name = "Wipe" };
        var wipe = new PackedScene();
        wipe.Pack(path: own);
        own.Free();
        bool before = AccessibilitySettingsServer.IsReducingMotion();
        foreach (bool reduced in new[] { false, true })
        {
            AccessibilitySettingsServer.SetReduceMotion(enabled: reduced);
            PackedScene screen = AccessibilitySettingsServer.IsReducingMotion() ? null : wipe;
            GetTree().CreateTween().TweenTransitionScreen(path: "", transitionScene: screen).SetCoveredCallback(callback: Callable.From(action: () => { }));
            await WaitUntil(() => FindScreen() != null);
            bool isWipe = FindScreen() != null && FindScreen().Name.ToString() == "Wipe";
            ExpectEqual(isWipe, !reduced, $"REQ-17: the own screen, or the fade with reduced motion {reduced}");
            await WaitUntil(ScreenGone);
        }

        AccessibilitySettingsServer.SetReduceMotion(enabled: before);
    }
}
