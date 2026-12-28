using Godot;

namespace TruelyInteractive.UnitTests;

/// <summary>
/// Example of Unit-Tests: runs the tests of MarkedTests.cs as a build server does. Some of them fail on purpose.
/// In the editor: Debugger > Tests > Run All.
/// </summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        string project = ProjectSettings.GlobalizePath("res://");
        string[] arguments = { "--headless", "--path", project, "--run-tests", "--test-filter", "MarkedTests.cs" };
        Godot.Collections.Array output = new();
        int code = OS.Execute(path: OS.GetExecutablePath(), arguments: arguments, output: output);
        foreach (Variant part in output)
        {
            GD.Print(part.AsString());
        }
        GD.Print("Exit code: ", code);
        GetTree().Quit();
    }
}
