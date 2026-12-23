using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.StaticCallablesAtQuit;

/// <summary>Quits with filled statics in C# and GDScript. A crash at quit turns the run red. Never empty the statics here.</summary>
public partial class Test : FeatureTest
{
    protected override async Task RunTests()
    {
        TestFillStatics();
        // The quit comes long after the node was freed, and after the fill method disposed its scripts.
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
    }

    private void TestFillStatics()
    {
        // Disposed before the end: a C# reference would keep the script alive and hide the crash.
        using var fillerScript = GD.Load<GDScript>("res://scripts/gd/static_filler.gd");
        // The freed node comes first: filled after the kept one, its functions hide the crash in release 0.3.0.
        var freed = (Node)fillerScript.New();
        freed.Name = "Freed";
        AddChild(freed);
        StaticHolder.FreedList = (Godot.Collections.Array)freed.Call("get_functions");
        freed.Free();
        Expect(!IsInstanceValid(freed) && StaticHolder.FreedList.Count == 7, "the freed filler node is gone, the C# static still holds its functions");

        var filler = (Node)fillerScript.New();
        filler.Name = "Kept";
        AddChild(filler);

        // The Array stays whole: a GDScript lambda read as a C# Callable is lost.
        StaticHolder.HeldList = (Godot.Collections.Array)filler.Call("get_functions");
        ExpectEqual(StaticHolder.HeldList.Count, 7, "C# static array holds the GDScript functions");

        StaticHolder.Held = Callable.From(() => (string)Name);
        ExpectEqual((string)StaticHolder.Held.Call(), "TestCs", "C# static holds a function of its node");

        using var holderScript = GD.Load<GDScript>("res://scripts/gd/static_holder.gd");
        holderScript.Set("csharp_function", Callable.From(() => (string)Name));
        ExpectEqual((string)holderScript.Get("csharp_function").AsCallable().Call(), "TestCs", "GDScript static holds a C# function");
    }
}
