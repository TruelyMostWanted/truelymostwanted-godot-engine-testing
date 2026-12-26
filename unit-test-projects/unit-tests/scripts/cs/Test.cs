using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.UnitTests;

/// <summary>
/// The tests marked with [Test] in MarkedTests.cs: starts the engine a second time with --run-tests and compares exit code and text.
/// The failures of these runs are wanted. Their text is shown only when a check fails.
/// The cases that do not depend on the language are in scripts/gd/Test.gd.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Script = "res://scripts/cs/MarkedTests.cs";
    private const string SecondFile = "res://scripts/cs/MarkedTests.More.cs";

    // The names in the run. A test without a name shows its method.
    private static readonly string[] _passes =
    {
        "True is a pass",
        "OK is a pass",
        "PassesWithoutName",
        "A static test needs no object",
        "A message alone is no failure",
        "Wait for frames",
        "Wait for a signal",
        "Wait for a timer",
        "The next test starts after the time limit",
        "The object is in the tree and ready",
        "A new object, first test",
        "A new object, second test",
    };

    // Name, text, and the code in the line that the run has to show. One more failure is in the second file.
    private static readonly (string Name, string Text, string Code)[] _fails =
    {
        ("False is a failure", "Returned false.", "bool FailsFalse("),
        ("An Error is a failure", "Returned ERR_FILE_CANT_OPEN.", "Error FailsError("),
        ("A broken rule is a failure", "The bag has 21 items, not 20.", "throw new Exception($\"The bag"),
        ("An error in a called function is a failure", "Slot 99 is too high.", "throw new ArgumentException("),
        ("An error after waiting is a failure", "The door is still closed.", "throw new Exception(\"The door"),
        ("Waiting too long is a failure", "Waited longer than 1.5 seconds.", "> FailsWaitsTooLong("),
    };

    protected override Task RunTests()
    {
        TestAttributeName();
        if (!OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  second runs (they need a desktop platform to start a second process)");
            return Task.CompletedTask;
        }
        TestResults();
        TestFilters();
        return Task.CompletedTask;
    }

    // REQ-2, class page TestAttribute
    private void TestAttributeName()
    {
        ExpectEqual(new TestAttribute().Name, "", "REQ-2: no name is an empty text");
        ExpectEqual(new TestAttribute(name: null).Name, "", "REQ-2: null is an empty text");
        ExpectEqual(new TestAttribute(name: "Armor").Name, "Armor", "REQ-2: the name is kept");
    }

    // REQ-1 to REQ-7
    private void TestResults()
    {
        (int code, string text) = Start("MarkedTests.cs");
        ExpectEqual(code, 1, "REQ-19: exit code 1 if a test fails");
        ExpectText(text, $"\n{Script}\n", "REQ-1: the run finds the C# script");
        ExpectText(text, $"\n{_fails.Length + 1} failed, {_passes.Length} passed in ", "REQ-1: the run finds all tests of the script");
        foreach (string name in _passes)
            ExpectText(text, $"\n  PASS  {name}\n", $"passes: {name}");
        foreach ((string name, string message, string source) in _fails)
            ExpectText(text, $"\n  FAIL  {name}\n        {message}\n        at: {Script}:{LineOf(source)}\n", $"fails with text and line: {name}");
        ExpectText(text, $"\n  FAIL  A second file is a failure\n        Returned false.\n        at: {SecondFile}:{LineOf("bool FailsInSecondFile(", SecondFile)}\n", "REQ-15: a test in the second file of a class shows that file and its line");
        ExpectText(text, "\n  PASS  A message alone is no failure\n        Slot 99 does not exist.\n", "REQ-4: GD.PushError() is shown below the test");
    }

    // REQ-18, REQ-19
    private void TestFilters()
    {
        (int code, string text) = Start("MarkedTests.cs::Passes");
        ExpectEqual(code, 0, "REQ-19: exit code 0 if all chosen tests pass");
        ExpectText(text, $"\n{_passes.Length} passed in ", "REQ-18: the filter runs only the chosen tests");

        (code, text) = Start("MarkedTests.cs::Fails");
        ExpectEqual(code, 1, "REQ-19: exit code 1 if all chosen tests fail");
        ExpectText(text, $"\n{_fails.Length + 1} failed in ", "REQ-18: the filter runs only the chosen failures");
    }

    /// <summary>Exit code and text of a second run of this engine, without colors and without the time of each test.</summary>
    private static (int Code, string Text) Start(string filter)
    {
        string[] arguments = { "--headless", "--path", ProjectSettings.GlobalizePath("res://"), "--run-tests", "--test-filter", filter };
        Godot.Collections.Array output = new();
        int code = OS.Execute(OS.GetExecutablePath(), arguments, output, readStderr: true);
        List<string> parts = new();
        foreach (Variant part in output)
            parts.Add(part.AsString());
        string text = string.Concat(parts).Replace("\r\n", "\n");
        text = Regex.Replace(text, @"\x1b\[[0-9;]*m", "");
        return (code, Regex.Replace(text, @" \((\d+ ms|\d+\.\d+ s)\)(?=\n)", ""));
    }

    private void ExpectText(string text, string part, string message)
    {
        if (Expect(text.Contains(part, StringComparison.Ordinal), message))
            return;
        GD.Print($"      missing: {part.Trim()}");
        foreach (string line in text.Split('\n'))
            GD.Print($"      | {line}");
    }

    /// <summary>The number of the first line with this code, 0 without one.</summary>
    private static int LineOf(string code, string file = Script)
    {
        string[] lines = FileAccess.GetFileAsString(file).Split('\n');
        return Array.FindIndex(lines, line => line.Contains(code, StringComparison.Ordinal)) + 1;
    }
}
