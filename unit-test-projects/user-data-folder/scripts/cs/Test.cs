using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.UserDataFolder;

/// <summary>
/// Starts the engine again with --user-dir and checks folder, output and exit code. Same tests as scripts/gd/Test.gd.
/// Started with the user argument "count", it runs the start counter of the guide in C# instead.
/// </summary>
public partial class Test : FeatureTest
{
    private string _temp = "";
    private string _project = "";
    private string _name = "";
    private int _code;

    protected override async Task RunTests()
    {
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "count") >= 0)
        {
            CountStart();
            return;
        }
        if (!OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  (needs a desktop platform to start a second process)");
            return;
        }
        CreateGame();
        TestOwnFolder();
        TestRelativePath();
        TestSettingsOverride();
        TestLogFile();
        TestQuiet();
        TestWithoutWindow();
        TestErrors();
        TestNoWriteAccess();
        TestProjectList();
        TestHelp();
        await TestStartAgain();
        TestCSharp();
        TestNormalFolder();
        await CleanUp();
    }

    private static void CountStart()
    {
        int count = 0;
        if (FileAccess.FileExists("user://save.txt"))
        {
            count = FileAccess.GetFileAsString("user://save.txt").ToInt();
        }
        count++;
        Write("user://save.txt", count.ToString());
        GD.Print($"Start number {count} in {OS.GetUserDataDir()}");
    }

    // The game is the one of Test.gd: GAME_FILES.
    private void CreateGame()
    {
        _name = $"user_data_folder_cs_{OS.GetProcessId()}";
        _temp = OS.GetTempDir().PathJoin(_name);
        _project = _temp.PathJoin("game");
        DirAccess.MakeDirRecursiveAbsolute(_project);
        var files = GD.Load<GDScript>("res://scripts/gd/Test.gd").GetScriptConstantMap()["GAME_FILES"].AsGodotDictionary();
        foreach (Variant fileName in files.Keys)
        {
            Write(_project.PathJoin(fileName.AsString()), files[fileName].AsString().Replace("NAME", _name));
        }
    }

    // REQ-1, REQ-3, REQ-4, REQ-5, REQ-8, REQ-10
    private void TestOwnFolder()
    {
        string dir = _temp.PathJoin("a/b");
        string output = Start("--user-dir", dir);
        ExpectEqual(_code, 0, "own folder: exit code");
        Expect(output.Contains($"user:// folder: {dir}\n"), "own folder: the output names it");
        Expect(output.Contains($"Start number 1 in {dir}\n"), "own folder: created with the folder above it, the script gets its path");
        ExpectEqual(FileAccess.GetFileAsString(dir.PathJoin("save.txt")), "1", "own folder: the save game is in it");
        Expect(FileAccess.FileExists(dir.PathJoin("logs/godot.log")), "own folder: the log is in it");
        Expect(output.Contains("In the arguments: false\n"), "own folder: GetCmdlineArgs() does not contain the parameter");

        Write(dir.PathJoin("other.txt"), "stays");
        output = Start("--user-dir", _temp.PathJoin("first"), "--user-dir", dir + "/");
        Expect(output.Contains($"Start number 2 in {dir}\n"), "own folder: given twice the last one counts, the save game is still there");
        ExpectEqual(FileAccess.GetFileAsString(dir.PathJoin("other.txt")), "stays", "own folder: other files stay");
        Expect(!DirAccess.DirExistsAbsolute(_temp.PathJoin("first")), "own folder: the first of two is not created");
    }

    // REQ-6
    private void TestRelativePath()
    {
        string output = Start("--user-dir", "run 1/");
        Expect(output.Contains($"user:// folder: {_project.PathJoin("run 1")}\n"), "relative path: starts in the project folder");
        Expect(FileAccess.FileExists(_project.PathJoin("run 1/save.txt")), "relative path: the save game is there");
    }

    // REQ-1: the engine itself reads from user:// while it loads the project.
    private void TestSettingsOverride()
    {
        string dir = _temp.PathJoin("settings");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        Write(dir.PathJoin("settings.cfg"), "config_version=5\n\n[application]\n\nconfig/description=\"from the chosen folder\"\n");
        Expect(Start("--user-dir", dir).Contains("Description from the chosen folder\n"), "settings override: read from the chosen folder");
    }

    private void TestLogFile()
    {
        string dir = _temp.PathJoin("log_file");
        string logFile = _temp.PathJoin("own.log");
        Start("--user-dir", dir, "--log-file", logFile);
        Expect(FileAccess.FileExists(logFile), "--log-file: still decides where the log goes");
        Expect(!DirAccess.DirExistsAbsolute(dir.PathJoin("logs")), "--log-file: no log in the chosen folder");
    }

    private void TestQuiet()
    {
        string dir = _temp.PathJoin("quiet");
        Expect(!Start("--quiet", "--user-dir", dir).Contains("user:// folder:"), "--quiet: hides the line");
        Expect(FileAccess.FileExists(dir.PathJoin("save.txt")), "--quiet: the folder is used");
    }

    // REQ-13
    private void TestWithoutWindow()
    {
        string dir = _temp.PathJoin("script");
        Expect(Start("--user-dir", dir, "--script", "res://tool.gd").Contains($"Tool in {dir}\n"), "--script: uses the folder");
        dir = _temp.PathJoin("import");
        Expect(Start("--import", "--user-dir", dir).Contains($"user:// folder: {dir}\n"), "--import: uses the folder");
        ExpectEqual(_code, 0, "--import: exit code");
    }

    // REQ-7
    private void TestErrors()
    {
        ExpectError("Missing folder after --user-dir.", "--user-dir");
        ExpectError("Missing folder after --user-dir.", "--user-dir", "--verbose");
        ExpectError("Missing folder after --user-dir.", "--user-dir", "");
        string file = _temp.PathJoin("notes.txt");
        Write(file, "notes");
        ExpectError($"Can't use {file} as the user:// folder: it is a file.", "--user-dir", file);
        ExpectError($"Can't use {file}/sub as the user:// folder: it cannot be created.", "--user-dir", file.PathJoin("sub"));
        ExpectEqual(FileAccess.GetFileAsString(file), "notes", "error: the file is unchanged");
        ExpectError("Can't use user://test as the user:// folder: not a path of the system.", "--user-dir", "user://test");
        ExpectError("Can't use res://test as the user:// folder: not a path of the system.", "--user-dir", "res://test");
        Expect(!DirAccess.DirExistsAbsolute(_project.PathJoin("test")), "error: nothing is created");
    }

    // REQ-7
    private void TestNoWriteAccess()
    {
        string dir = _temp.PathJoin("locked");
        DirAccess.MakeDirRecursiveAbsolute(dir);
        bool windows = OS.GetName() == "Windows";
        if (windows)
        {
            OS.Execute("icacls", [dir.Replace("/", "\\"), "/deny", "*S-1-1-0:(WD)"]);
        }
        else
        {
            OS.Execute("chmod", ["555", dir]);
        }
        ExpectError($"Can't use {dir} as the user:// folder: no write access.", "--user-dir", dir);
        if (windows)
        {
            OS.Execute("icacls", [dir.Replace("/", "\\"), "/remove:d", "*S-1-1-0"]);
        }
        else
        {
            OS.Execute("chmod", ["755", dir]);
        }
    }

    // REQ-18
    private void TestProjectList()
    {
        string dir = _temp.PathJoin("project_list");
        ExpectError("--user-dir needs a project. Add --path <folder>.", "--project-manager", "--user-dir", dir);
        string empty = _temp.PathJoin("empty");
        DirAccess.MakeDirRecursiveAbsolute(empty);
        // The last --path counts: a folder without a project opens the project list.
        ExpectError("--user-dir needs a project. Add --path <folder>.", "--path", empty, "--user-dir", dir);
        Expect(!DirAccess.DirExistsAbsolute(dir), "project list: the folder is not created");
    }

    private void TestHelp()
    {
        string output = Start("--help");
        Expect(output.Contains("--user-dir "), "--help: names the parameter");
        Expect(output.Contains("Use this folder for user:// instead of the one of the project settings."), "--help: explains it");
    }

    // REQ-14
    private async Task TestStartAgain()
    {
        foreach (string method in new[] { "set_restart_on_exit", "create_instance" })
        {
            string dir = _temp.PathJoin(method);
            Start("--user-dir", dir, "--", method, "--headless", "--path", _project);
            Expect(await WaitForSave(dir, "2"), $"{method}(): the second start uses the same folder");
        }
        string first = _temp.PathJoin("player_1");
        string second = _temp.PathJoin("player_2");
        Start("--user-dir", first, "--", "create_instance", "--headless", "--path", _project, "--user-dir", second);
        Expect(await WaitForSave(second, "1"), "create_instance(): another folder in the arguments wins");
        ExpectEqual(FileAccess.GetFileAsString(first.PathJoin("save.txt")), "1", "create_instance(): the first folder is left alone");
    }

    // REQ-16
    private void TestCSharp()
    {
        string dir = _temp.PathJoin("csharp");
        for (int count = 1; count <= 2; count++)
        {
            string output = Start("--path", ProjectSettings.GlobalizePath("res://"), "--user-dir", dir, "res://scenes/test_cs.tscn", "--", "count");
            Expect(output.Contains($"Start number {count} in {dir}\n"), $"C#: start number {count}");
        }
    }

    // REQ-2, REQ-9. Must be the last one: it is the only start without the parameter.
    private void TestNormalFolder()
    {
        string normal = OS.GetDataDir().PathJoin(_name);
        string unnamed = OS.GetUserDataDir().GetBaseDir().PathJoin(_name);
        Expect(!DirAccess.DirExistsAbsolute(normal), "normal folder: not created by any start with the parameter");
        Expect(!DirAccess.DirExistsAbsolute(unnamed), "normal folder: nothing under the name of the project either");
        string output = Start();
        ExpectEqual(_code, 0, "without the parameter: exit code");
        Expect(!output.Contains("user:// folder:"), "without the parameter: no line in the output");
        Expect(output.Contains("Description from the project\n"), "without the parameter: the settings of the project");
        ExpectEqual(FileAccess.GetFileAsString(normal.PathJoin("save.txt")), "1", "without the parameter: the project settings decide");
    }

    private async Task CleanUp()
    {
        // A game that was started last may still close its log.
        await ToSignal(GetTree().CreateTimer(2.0), SceneTreeTimer.SignalName.Timeout);
        Remove(_temp);
        Remove(OS.GetDataDir().PathJoin(_name));
        Expect(!DirAccess.DirExistsAbsolute(_temp), "clean up: the temporary folder is gone");
    }

    private string Start(params string[] args)
    {
        var output = new Godot.Collections.Array();
        _code = OS.Execute(OS.GetExecutablePath(), ["--headless", "--path", _project, .. args], output, true);
        return output[0].AsString().Replace("\r", "");
    }

    private void ExpectError(string message, params string[] args)
    {
        string output = Start(args);
        Expect(output.Contains($"Error: {message}\n"), $"error: {message}");
        Expect(_code == 1 && !output.Contains("Start number"), $"error: exit code 1, the game does not start (got {_code})");
    }

    private async Task<bool> WaitForSave(string dir, string expected)
    {
        string path = dir.PathJoin("save.txt");
        for (int i = 0; i < 200; i++)
        {
            if (FileAccess.FileExists(path) && FileAccess.GetFileAsString(path) == expected)
            {
                return true;
            }
            await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        }
        return false;
    }

    private static void Write(string path, string text)
    {
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    private static void Remove(string path)
    {
        using DirAccess dir = DirAccess.Open(path);
        dir.IncludeHidden = true;
        foreach (string fileName in dir.GetFiles())
        {
            dir.Remove(fileName);
        }
        foreach (string dirName in dir.GetDirectories())
        {
            Remove(path.PathJoin(dirName));
        }
        DirAccess.RemoveAbsolute(path);
    }
}
