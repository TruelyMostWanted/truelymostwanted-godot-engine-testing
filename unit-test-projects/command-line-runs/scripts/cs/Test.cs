using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.CommandLineRuns;

/// <summary>
/// The list of global classes in a run from the command line, seen from C#.
/// The cases with a second run of the engine are in scripts/gd/Test.gd: they do not depend on the language of the check.
/// </summary>
public partial class Test : FeatureTest
{
    protected override Task RunTests()
    {
        TestClassList();
        return Task.CompletedTask;
    }

    // REQ-10, REQ-14
    private void TestClassList()
    {
        Godot.Collections.Dictionary enemy = null;
        Godot.Collections.Dictionary tank = null;
        foreach (Godot.Collections.Dictionary entry in ProjectSettings.GetGlobalClassList())
        {
            string name = entry["class"].AsString();
            if (name == "Enemy")
                enemy = entry;
            else if (name == "Tank")
                tank = entry;
        }

        if (Expect(enemy != null, "REQ-10: the list holds the GDScript class Enemy"))
        {
            ExpectEqual(enemy["path"].AsString(), "res://units/enemy.gd", "REQ-10: path of Enemy");
            ExpectEqual(enemy["base"].AsString(), "RefCounted", "REQ-10: base of Enemy");
            ExpectEqual(enemy["language"].AsString(), "GDScript", "REQ-10: language of Enemy");
        }
        if (Expect(tank != null, "REQ-14: the list holds the built C# class Tank"))
        {
            ExpectEqual(tank["path"].AsString(), "res://units/Tank.cs", "REQ-14: path of Tank");
            ExpectEqual(tank["base"].AsString(), "RefCounted", "REQ-14: base of Tank");
            ExpectEqual(tank["language"].AsString(), "C#", "REQ-14: language of Tank");
        }
    }
}
