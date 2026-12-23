using Godot;

namespace TruelyInteractive.ApplicationParameters;

/// <summary>Minimal example of Application Parameters: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        // 1. Read your own parameters
        int level = (int)ApplicationParameterServer.GetValue(name: "level", defaultValue: 1);
        string player = (string)ApplicationParameterServer.GetValue(name: "name", defaultValue: "Player");
        bool hardcore = (bool)ApplicationParameterServer.GetValue(name: "hardcore", defaultValue: false);
        GD.Print($"{player} starts in level {level}, hardcore: {hardcore}");

        // 2. Ask for a parameter of the engine
        if (ApplicationParameterServer.HasParameter(name: "headless"))
            StartServer();

        // 3. Open files that were dropped on the game
        foreach (string path in ApplicationParameterServer.GetValues(name: "", kinds: ApplicationParameter.ParameterKind.Game))
        {
            GD.Print($"Open {path}");
        }

        // 4. Write the start line into a bug report
        GD.Print(ApplicationParameterServer.ToCommandLine(hiddenNames: new string[] { "name" }));

        // 5. Start the game again
        // Only on request ("-- --restart") and only once, otherwise the game would never end.
        if (ApplicationParameterServer.HasParameter(name: "restart") && !OS.HasEnvironment("APPLICATION_PARAMETERS_RESTARTED"))
        {
            OS.SetEnvironment("APPLICATION_PARAMETERS_RESTARTED", "1");
            OS.SetRestartOnExit(restart: true, arguments: ApplicationParameterServer.ToArguments());
        }
        GetTree().Quit();

        // 6. Set the parameters in the editor
        // Open Debug, "Customize Run Instances...", and write these rows:
        //   Main Run Args:                        --level=2
        //   Launch Arguments of the second row:   --name "Red Fox" --max-fps 30    (with "Enable Multiple Instances")
        // Click the second row: the lower part shows what this game will get. Then press Play.
    }

    private void StartServer()
    {
        GD.Print("No window: start the server");
    }
}
