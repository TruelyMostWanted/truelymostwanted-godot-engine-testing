using System;
using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.UnitTests;

/// <summary>
/// One test per way to pass (Passes...) and to fail (Fails...). The failures are wanted.
/// Example.cs runs them and prints what the run says. marked_tests.gd has the same tests in GDScript.
/// </summary>
public partial class MarkedTests : Node
{
    [Signal]
    public delegate void OpenedEventHandler();

    [Signal]
    public delegate void NeverOpenedEventHandler();

    private static ulong _firstId;

    private bool _isReady;
    private int _uses;

    public override void _Ready()
    {
        _isReady = true;
    }

    // --- REQ-1, REQ-2, REQ-3: the mark, the name and the returned value ---

    [Test(name: "True is a pass")]
    private bool PassesTrue()
    {
        return true;
    }

    [Test(name: "OK is a pass")]
    private Error PassesOk()
    {
        return Error.Ok;
    }

    [Test]
    private bool PassesWithoutName()
    {
        return true;
    }

    [Test(name: "A static test needs no object")]
    private static bool PassesStatic()
    {
        return true;
    }

    [Test(name: "False is a failure")]
    private bool FailsFalse()
    {
        return false;
    }

    [Test(name: "An Error is a failure")]
    private Error FailsError()
    {
        return Error.FileCantOpen;
    }

    // --- REQ-4: exceptions ---

    [Test(name: "A broken rule is a failure")]
    private bool FailsException()
    {
        int size = 21;
        if (size != 20)
            throw new Exception($"The bag has {size} items, not 20.");
        return true;
    }

    [Test(name: "An error in a called function is a failure")]
    private bool FailsInCalledFunction()
    {
        CheckSlot(99);
        return true;
    }

    private static void CheckSlot(int slot)
    {
        if (slot >= 20)
            throw new ArgumentException($"Slot {slot} is too high.");
    }

    [Test(name: "A message alone is no failure")]
    private bool PassesPushError()
    {
        GD.PushError("Slot 99 does not exist.");
        return true;
    }

    // --- REQ-5: waiting ---

    [Test(name: "Wait for frames")]
    private async Task<bool> PassesFrames()
    {
        ulong start = Engine.GetProcessFrames();
        for (int i = 0; i < 5; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        return Engine.GetProcessFrames() - start >= 5;
    }

    [Test(name: "Wait for a signal")]
    private async Task<bool> PassesSignal()
    {
        CallDeferred(GodotObject.MethodName.EmitSignal, SignalName.Opened);
        await ToSignal(this, SignalName.Opened);
        return true;
    }

    [Test(name: "Wait for a timer")]
    private async Task<Error> PassesTimer()
    {
        ulong start = Time.GetTicksMsec();
        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        return Time.GetTicksMsec() > start ? Error.Ok : Error.Failed;
    }

    [Test(name: "An error after waiting is a failure")]
    private async Task<bool> FailsAfterWaiting()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_uses != 1)
            throw new Exception("The door is still closed.");
        return true;
    }

    // --- REQ-6: the time limit of project.godot ---

    [Test(name: "Waiting too long is a failure")]
    private async Task<bool> FailsWaitsTooLong()
    {
        await ToSignal(this, SignalName.NeverOpened);
        return true;
    }

    [Test(name: "The next test starts after the time limit")]
    private bool PassesAfterTimeLimit()
    {
        return true;
    }

    // --- REQ-7: every test gets a new object ---

    [Test(name: "The object is in the tree and ready")]
    private bool PassesReady()
    {
        return _isReady && IsInsideTree();
    }

    [Test(name: "A new object, first test")]
    private bool PassesNewObjectFirst()
    {
        _uses++;
        _firstId = GetInstanceId();
        return _uses == 1;
    }

    [Test(name: "A new object, second test")]
    private bool PassesNewObjectSecond()
    {
        _uses++;
        return _uses == 1 && _firstId != 0 && !IsInstanceIdValid(_firstId);
    }
}
