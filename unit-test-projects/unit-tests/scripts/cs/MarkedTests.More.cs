using Godot;

namespace TruelyInteractive.UnitTests;

// The second file of the class. A failure in here has to show this file, not MarkedTests.cs (REQ-15).
public partial class MarkedTests
{
    [Test(name: "A second file is a failure")]
    private bool FailsInSecondFile()
    {
        return false;
    }
}
