using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using Array = Godot.Collections.Array;
using Dictionary = Godot.Collections.Dictionary;
using Kind = Godot.ApplicationParameter.ParameterKind;

namespace TruelyInteractive.ApplicationParameters;

/// <summary>
/// Full API test of ApplicationParameterServer and ApplicationParameter. Same tests as scripts/gd/Test.gd.
/// The check starts itself once more with its own parameters: the second game ("--child") writes what it finds
/// to user://, this one compares. Then the line of ToCommandLine() starts a third one through the shell.
/// It works with the runner (the scene is a word) and from the editor (--scene, with the Main Run Args of the project).
/// The second game prints two warnings on purpose, for "word" and "empty".
/// </summary>
public partial class Test : FeatureTest
{
    private const string Result = "user://child_cs.txt";
    // Every start has its own end: 900 frames at 30 FPS, and this one stops it after LimitMsec.
    private const ulong LimitMsec = 45000;

    private static readonly string[] UserArguments =
    {
        "--level=2", "--name", "Red Fox", "hero.png", "--lives", "2", "--word=abc", "--volume", "-0.5", "--on=true", "--off", "0",
        "--hardcore", "--twice=1", "--twice=2", "--spaced=  two  words  ", "--equals=a=b=c", "--quotes", "say \"hi\" and 'bye'",
        "--empty=", "--blank", "", "--folder=C:\\old\\", "--bare", "--token=12345", "--signs=a\"b&c|d<e>f^g", "--after=x&y", "--last=x", "save.dat", "--child",
    };

    private static readonly string[] UserNames =
    {
        "level", "name", "", "lives", "word", "volume", "on", "off", "hardcore", "twice", "twice", "spaced", "equals", "quotes",
        "empty", "blank", "folder", "bare", "token", "signs", "after", "last", "", "child",
    };

    private readonly int _early;

    public Test()
    {
        _early = (int)ApplicationParameterServer.GetValue(name: "level", defaultValue: 0);
    }

    protected override async Task RunTests()
    {
        if (ApplicationParameterServer.HasParameter(name: "child", kinds: Kind.Game))
        {
            WriteFindings();
            return;
        }
        TestApi();
        TestOwnStart();
        TestProjectSetting();
        if (OS.HasFeature("web") || OS.HasFeature("android") || OS.HasFeature("ios"))
        {
            GD.Print("  SKIP  this system cannot start the game again: REQ-1 to 14, 20 and 24");
            return;
        }
        await TestSecondStart();
    }

    private void TestApi()
    {
        int[] kinds = { (int)Kind.Game, (int)Kind.Engine, (int)Kind.Editor, (int)Kind.All };
        Expect(kinds.SequenceEqual(new[] { 1, 2, 4, 7 }), "REQ-11: the values of ParameterKind");
        ApplicationParameter empty = new ApplicationParameter();
        Expect(empty.Name == "" && empty.Value == "" && empty.Kind == Kind.Game && !empty.HasValue(), "REQ-15: an own ApplicationParameter is empty");
        Expect(Engine.HasSingleton("ApplicationParameterServer"), "REQ-23: an extension finds the server by its name");
    }

    private void TestOwnStart()
    {
        string[] listed = ApplicationParameterServer.ToArguments(kinds: Kind.All).Select(word => word.Trim()).ToArray();
        foreach (string word in OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()))
        {
            Expect(listed.Contains(word.Trim()), $"REQ-25: a word of the system is in the list: {word}");
        }
    }

    private void TestProjectSetting()
    {
        string typed = (string)ProjectSettings.GetSetting("editor/run/main_run_args", "");
        ExpectEqual(typed, "--level 3 --name \"Old Fox\"", "REQ-21: the old Main Run Args are unchanged");
        // The editor opened this project before, at the latest for the import. An export has no such file.
        if (FileAccess.FileExists("res://project.godot"))
        {
            string text = FileAccess.GetFileAsString("res://project.godot");
            Expect(text.Contains("run/main_run_args=\"--level 3 --name \\\"Old Fox\\\"\""), "REQ-21: the editor left the text in project.godot as it was");
        }
        if (ApplicationParameterServer.HasParameter(name: "editor-pid", kinds: Kind.Editor))
        {
            int level = (int)ApplicationParameterServer.GetValue(name: "level", defaultValue: 0);
            string name = (string)ApplicationParameterServer.GetValue(name: "name");
            Expect(level == 3 && name == "Old Fox", "REQ-20, 21: the old Main Run Args arrive from the editor");
        }
    }

    private async Task TestSecondStart()
    {
        var sent = new System.Collections.Generic.List<string>
        {
            "--editor-pid", OS.GetProcessId().ToString(), "--verbose", "--max-fps", "30", "--quit-after", "900", "--remote-fs-password", "s3cret",
        };
        var own = ApplicationParameterServer.ToArguments().ToList();
        int scene = own.FindIndex(word => word == "--scene" || word.EndsWith(".tscn"));
        // An unknown switch in front of the scene: the scene of the engine is not its value (REQ-10).
        own.Insert(System.Math.Max(scene, 0), "--custom");
        sent.AddRange(own);
        if (!sent.Contains("--"))
        {
            sent.Add("--");
        }
        sent.AddRange(UserArguments);

        Dictionary found = await Start("", sent.ToArray());
        if (!Expect(found.Count > 0, "REQ-12: the second start writes what it finds"))
        {
            return;
        }

        var names = new System.Collections.Generic.List<string> { "editor-pid", "verbose", "max-fps", "quit-after", "remote-fs-password" };
        var gameNames = new System.Collections.Generic.List<string>();
        var ownParameters = ApplicationParameterServer.GetParameters(kinds: Kind.Game | Kind.Engine).ToList();
        int custom = System.Math.Max(ownParameters.FindIndex(IsScene), 0);
        for (int i = 0; i < ownParameters.Count; i++)
        {
            if (i == custom)
            {
                names.Add("custom");
                gameNames.Add("custom");
            }
            names.Add(ownParameters[i].Name);
            if (ownParameters[i].Kind == Kind.Game)
            {
                gameNames.Add(ownParameters[i].Name);
            }
        }
        names.AddRange(UserNames);
        gameNames.AddRange(UserNames);
        string[] files = ApplicationParameterServer.GetValues(name: "", kinds: Kind.Game).Concat(new[] { "hero.png", "save.dat" }).ToArray();

        Same(found, "names", names.ToArray(), "REQ-1: every parameter, in its order");
        Same(found, "has", new Array { true, true, true, false, false }, "REQ-2: asked with and without dashes, the case counts");
        Same(found, "read", new Array { "Red Fox", 5, "", true }, "REQ-3: the value, else my default");
        Same(found, "forms", new Array { 2, 2 }, "REQ-4: --level=2 and --lives 2 give the same");
        Same(found, "kept", new Array { "  two  words  ", "a=b=c", "say \"hi\" and 'bye'", "", "", "C:\\old\\", "d", true, false }, "REQ-5: spaces, =, quotes and empty values stay");
        Same(found, "typed", new Array { -0.5, true, false, true, 7, 5, 5, true }, "REQ-6: the type of the default, else the default");
        Same(found, "twice", new Array { "2", new[] { "1", "2" }, System.Array.Empty<string>() }, "REQ-7: the last value counts, all can be read");
        Same(found, "short", new Array { true, true, "verbose" }, "REQ-8: the short and the long name are the same");
        Same(found, "files", files, "REQ-9: the words without a name, in order");
        Same(found, "engine", new Array { "none", false, (int)Kind.Engine, 30 }, "REQ-10: what the engine uses is no value of the game");
        Same(found, "game_names", gameNames.ToArray(), "REQ-11: the filter for the game");
        Same(found, "editor_names", new[] { "editor-pid" }, "REQ-11: the filter for the editor");
        Same(found, "filtered", new Array { true, false, 1, System.Array.Empty<string>(), false, 0, true, 0, "" }, "REQ-11: the filters of every method");
        Same(found, "arguments", sent.Skip(2).ToArray(), "REQ-12, 20: the started game gets exactly the same parameters");
        Same(found, "editor", new Array { true, false, true, false }, "REQ-14: the editor connection is left out unless asked for");
        Same(found, "read_only", true, "REQ-15: a script changes, adds and removes nothing");
        Same(found, "printed", "<ApplicationParameter#ID>", "REQ-16: ToString() shows the class and its ID, not the value");
        Same(found, "hidden", new Array { true, false, true, false }, "REQ-16: values can be hidden, the password always is");
        Same(found, "early", 2, "REQ-17: ready in the constructor of the first script, without a window");
        Same(found, "by_name", 2, "REQ-23: the call by name, as from C++");
        Same(found, "os_user", UserArguments.Select(word => word.Trim()).ToArray(), "REQ-24: OS.GetCmdlineUserArgs() as before");
        Same(found, "os_engine", new Array { true, true, false }, "REQ-24: OS.GetCmdlineArgs() as before");

        await TestCommandLine(found);
    }

    // REQ-13: the line, typed into the shell of the system, gives the same parameters (without the editor connection).
    private async Task TestCommandLine(Dictionary found)
    {
        bool isWindows = OS.GetName() == "Windows";
        string program = OS.GetExecutablePath();
        program = isWindows ? $"\"{program}\"" : $"'{program.Replace("'", "'\\''")}'";
        // The password is hidden in the line, a person types it back.
        string line = ((string)found["line"]).Replace("--remote-fs-password ***", "--remote-fs-password x");
        string path = isWindows ? "user://start_cs.bat" : "user://start_cs.sh";
        using (FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
        {
            file.StoreString(isWindows ? $"@echo off\r\n{program} {line}\r\n" : $"{program} {line}\n");
        }
        string global = ProjectSettings.GlobalizePath(path);
        Dictionary again = isWindows
            ? await Start("cmd.exe", new[] { "/c", global.Replace("/", "\\") })
            : await Start("/bin/sh", new[] { global });
        DirAccess.RemoveAbsolute(path);

        Array expected = found["parameters"].AsGodotArray().Duplicate(deep: true);
        expected.RemoveAt(0);
        foreach (Variant entry in expected)
        {
            Array values = entry.AsGodotArray();
            if ((string)values[0] == "remote-fs-password")
            {
                values[1] = "x";
            }
        }
        Same(again, "parameters", expected, "REQ-13: the line of text does the same");
    }

    // Starts a second game, with OS.CreateInstance() if there is no program, and returns what it wrote.
    private async Task<Dictionary> Start(string program, string[] arguments)
    {
        DirAccess.RemoveAbsolute(Result);
        int pid = program == "" ? OS.CreateInstance(arguments) : OS.CreateProcess(program, arguments);
        if (!Expect(pid > 0, "the second game starts"))
        {
            return new Dictionary();
        }
        ulong end = Time.GetTicksMsec() + LimitMsec;
        while (OS.IsProcessRunning(pid) && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        }
        if (OS.IsProcessRunning(pid))
        {
            OS.Kill(pid);
            Expect(false, "the second game ends in time");
        }
        if (!FileAccess.FileExists(Result))
        {
            return new Dictionary();
        }
        Dictionary found = GD.StrToVar(FileAccess.GetFileAsString(Result)).AsGodotDictionary();
        DirAccess.RemoveAbsolute(Result);
        return found;
    }

    // Compares as text: the type counts too.
    private void Same(Dictionary found, string key, Variant expected, string message)
    {
        string actual = found.ContainsKey(key) ? GD.VarToStr(found[key]) : "nothing";
        ExpectEqual(actual, GD.VarToStr(expected), message);
    }

    // The second game: only finds and writes, the first one compares.
    private void WriteFindings()
    {
        string line = ApplicationParameterServer.ToCommandLine();
        string hidden = ApplicationParameterServer.ToCommandLine(hiddenNames: new[] { "name" });
        string[] engineArguments = OS.GetCmdlineArgs();
        var found = new Dictionary
        {
            ["early"] = _early,
            ["names"] = Names(ApplicationParameterServer.GetParameters()),
            ["game_names"] = Names(ApplicationParameterServer.GetParameters(kinds: Kind.Game)),
            ["editor_names"] = Names(ApplicationParameterServer.GetParameters(kinds: Kind.Editor)),
            ["parameters"] = Entries(),
            ["has"] = new Array
            {
                ApplicationParameterServer.HasParameter("level"), ApplicationParameterServer.HasParameter("--level"),
                ApplicationParameterServer.HasParameter("-level"), ApplicationParameterServer.HasParameter("Level"),
                ApplicationParameterServer.HasParameter("missing"),
            },
            ["read"] = new Array
            {
                ApplicationParameterServer.GetValue("name", "Player"), ApplicationParameterServer.GetValue("missing", 5),
                ApplicationParameterServer.GetValue("missing"), ApplicationParameterServer.GetParameter("missing") == null,
            },
            ["forms"] = new Array { ApplicationParameterServer.GetValue("level", 1), ApplicationParameterServer.GetValue("lives", 1) },
            ["kept"] = new Array
            {
                ApplicationParameterServer.GetValue("spaced"), ApplicationParameterServer.GetValue("equals"),
                ApplicationParameterServer.GetValue("quotes"), ApplicationParameterServer.GetValue("empty", "d"),
                ApplicationParameterServer.GetValue("blank", "d"), ApplicationParameterServer.GetValue("folder"),
                ApplicationParameterServer.GetValue("bare", "d"),
                ApplicationParameterServer.GetParameter("empty").HasValue(), ApplicationParameterServer.GetParameter("bare").HasValue(),
            },
            // "word" and "empty" warn on purpose.
            ["typed"] = new Array
            {
                ApplicationParameterServer.GetValue("volume", 0.0), ApplicationParameterServer.GetValue("on", false),
                ApplicationParameterServer.GetValue("off", true), ApplicationParameterServer.GetValue("hardcore", false),
                ApplicationParameterServer.GetValue("word", 7), ApplicationParameterServer.GetValue("empty", 5),
                ApplicationParameterServer.GetValue("bare", 5), ApplicationParameterServer.GetValue("bare", false),
            },
            ["twice"] = new Array
            {
                ApplicationParameterServer.GetValue("twice"), ApplicationParameterServer.GetValues("twice"),
                ApplicationParameterServer.GetValues("bare"),
            },
            ["short"] = new Array
            {
                ApplicationParameterServer.HasParameter("v"), ApplicationParameterServer.HasParameter("verbose"),
                ApplicationParameterServer.GetParameter("v").Name,
            },
            ["files"] = ApplicationParameterServer.GetValues("", Kind.Game),
            ["engine"] = new Array
            {
                ApplicationParameterServer.GetValue("custom", "none"), ApplicationParameterServer.HasParameter("max-fps", Kind.Game),
                (int)ApplicationParameterServer.GetParameter("max-fps").Kind, ApplicationParameterServer.GetValue("max-fps", 0),
            },
            ["filtered"] = new Array
            {
                ApplicationParameterServer.GetParameter("level", Kind.Game) != null,
                ApplicationParameterServer.HasParameter("level", Kind.Engine),
                ApplicationParameterServer.GetValue("level", 1, Kind.Engine),
                ApplicationParameterServer.GetValues("twice", Kind.Engine),
                ApplicationParameterServer.HasParameter("level", (Kind)0),
                ApplicationParameterServer.GetParameters((Kind)0).Count,
                ApplicationParameterServer.GetParameters(Kind.Engine).All(parameter => parameter.Kind == Kind.Engine),
                ApplicationParameterServer.ToArguments((Kind)0).Length,
                ApplicationParameterServer.ToCommandLine((Kind)0),
            },
            ["arguments"] = ApplicationParameterServer.ToArguments(),
            ["line"] = line,
            ["editor"] = new Array
            {
                ApplicationParameterServer.ToArguments(Kind.All).Contains("--editor-pid"),
                ApplicationParameterServer.ToArguments().Contains("--editor-pid"),
                ApplicationParameterServer.ToCommandLine(Kind.All).Contains("--editor-pid"),
                line.Contains("--editor-pid"),
            },
            ["printed"] = Printed(ApplicationParameterServer.GetParameter("token")),
            ["hidden"] = new Array { hidden.Contains("***"), hidden.Contains("Red Fox"), line.Contains("--remote-fs-password ***"), line.Contains("s3cret") },
            ["read_only"] = IsReadOnly(),
            ["by_name"] = Engine.GetSingleton("ApplicationParameterServer").Call("get_value", "level", 1),
            ["os_user"] = OS.GetCmdlineUserArgs(),
            ["os_engine"] = new Array { engineArguments.Contains("--custom"), engineArguments.Any(word => word.EndsWith(".tscn")), engineArguments.Contains("--level=2") },
        };
        using FileAccess file = FileAccess.Open(Result, FileAccess.ModeFlags.Write);
        file.StoreString(GD.VarToStr(found));
    }

    private static bool IsScene(ApplicationParameter parameter)
        => parameter.Kind == Kind.Engine && (parameter.Name == "scene" || (parameter.Name == "" && parameter.Value.EndsWith(".tscn")));

    private static string[] Names(Godot.Collections.Array<ApplicationParameter> parameters)
        => parameters.Select(parameter => parameter.Name).ToArray();

    // ToString() of C# always gives class and ID. The ID is different in every start, everything else stays in the text.
    private static string Printed(ApplicationParameter parameter)
        => parameter.ToString().Replace($"#{(long)parameter.GetInstanceId()}>", "#ID>");

    private static Array Entries()
    {
        var entries = new Array();
        foreach (ApplicationParameter parameter in ApplicationParameterServer.GetParameters())
        {
            entries.Add(new Array { parameter.Name, parameter.Value, (int)parameter.Kind, parameter.HasValue() });
        }
        return entries;
    }

    private static bool IsReadOnly()
    {
        string before = GD.VarToStr(Entries());
        ApplicationParameter parameter = ApplicationParameterServer.GetParameter("level");
        parameter.Set("name", "other");
        parameter.Set("value", "9");
        parameter.Set("kind", (int)Kind.All);
        ApplicationParameterServer.GetParameters().Clear();
        return GD.VarToStr(Entries()) == before;
    }
}
