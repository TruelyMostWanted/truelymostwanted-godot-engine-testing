using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.MissingExportFiles;

/// <summary>
/// The warning for project files missing from an export (#948): packs the small game in game/, starts it as a second run
/// and compares its output. Makes the same reads through C# too. Same tests as scripts/gd/Test.gd.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Pack = "user://missing_export_files_game_cs.pck";
    private const string ExtraPack = "user://missing_export_files_extra_cs.pck";
    private const string GameScript = "res://game/read_files.gd";
    private const string Project = "config_version=5\n[application]\nconfig/name=\"missing-export-files-game\"\n";
    private const string Password = "secret";

    /// <summary>The calls that were silent and what they give back, as before (REQ-8). 7 is Error.FileNotFound.</summary>
    private static readonly Dictionary<string, string> FileResults = new()
    {
        ["open"] = "null, 7",
        ["open_encrypted"] = "null, 7",
        ["open_encrypted_with_pass"] = "null, 7",
        ["open_compressed"] = "null, 7",
        ["get_file_as_string"] = "0, 7",
        ["get_file_as_bytes"] = "0, 7",
        ["get_md5"] = "",
        ["get_sha256"] = "",
        ["load"] = "7",
        ["load_encrypted"] = "7",
        ["load_encrypted_pass"] = "7",
    };

    /// <summary>31 is Error.InvalidParameter.</summary>
    private static readonly Dictionary<string, string> OtherResults = new()
    {
        ["spelling"] = "null, 7",
        ["converted"] = "null, 7",
        ["folder"] = "null, 31",
        ["credits"] = "null, 7",
        ["file_exists"] = "false",
        ["dir_exists"] = "false",
        ["user"] = "null, 7",
        ["write"] = "null",
    };

    private const string SpellingText = "'res://docs/Intro.txt' does not exist, but 'res://docs/intro.txt' does. Upper and lower case must match in an export.";
    private const string ConvertedText = "'res://icon.png' was converted for the export, its original is not included. Use load(), or choose \"Keep File (exported as is)\" in the Import dock.";
    private const string FolderText = "The folder 'res://data' is not in this exported project or a loaded pack. Check the filters in Project > Export > Resources.";

    /// <summary>One part of each text, to count every warning of the feature.</summary>
    private static readonly string[] TextParts = ["in this exported project or a loaded pack.", "was converted for the export", "must match in an export."];

    protected override Task RunTests()
    {
        if (!OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  needs a desktop platform to start a second process");
            return Task.CompletedTask;
        }
        WritePack(Pack, withGame: true);
        WritePack(ExtraPack, withGame: false);
        TestPackedGame();
        TestNoReads();
        TestRunFromProject();
        TestReadsInCSharp();
        DirAccess.RemoveAbsolute(Pack);
        DirAccess.RemoveAbsolute(ExtraPack);
        return Task.CompletedTask;
    }

    private static string GetFileText(string path)
        => $"'{path}' is not in this exported project or a loaded pack. Add it to the filters for non-resource files in Project > Export > Resources, for example \"*.txt\".";

    /// <summary>Leaves out credits.txt and the folder data, and has only the converted copy of icon.png.</summary>
    private void WritePack(string path, bool withGame)
    {
        using var packer = new PckPacker();
        ExpectEqual(packer.PckStart(path), Error.Ok, $"{path} is created");
        if (withGame)
        {
            packer.AddFileFromBuffer("project.godot", Project.ToUtf8Buffer());
            packer.AddFile("game/read_files.gd", GameScript);
        }
        packer.AddFile("docs/intro.txt", "res://game/docs/intro.txt");
        packer.AddFileFromBuffer("icon.png.import", "[remap]\n".ToUtf8Buffer());
        ExpectEqual(packer.Flush(), Error.Ok, $"{path} is written");
    }

    private string RunGame(string option, string source, string mode)
    {
        string[] args = ["--headless", option, ProjectSettings.GlobalizePath(source), "-s", GameScript, "--", mode];
        var output = new Godot.Collections.Array();
        int code = OS.Execute(OS.GetExecutablePath(), args, output, true);
        ExpectEqual(code, 0, $"the second run ({mode.GetFile()}) ends without an error code");
        return (string)output[0];
    }

    private static Dictionary<string, string> GetResults(string output)
    {
        var results = new Dictionary<string, string>();
        foreach (string line in output.Split('\n'))
        {
            if (!line.StartsWith("RESULTS ", StringComparison.Ordinal))
            {
                continue;
            }
            foreach (var (name, result) in Json.ParseString(line["RESULTS ".Length..]).AsGodotDictionary<string, string>())
            {
                results[name] = result;
            }
        }
        return results;
    }

    private static int Count(string output, string text)
        => output.Split(text).Length - 1;

    private static int CountWarnings(string output)
    {
        int count = 0;
        foreach (string part in TextParts)
        {
            count += Count(output, part);
        }
        return count;
    }

    private void TestResults(Dictionary<string, string> results, string run)
    {
        foreach (var (name, expected) in FileResults)
        {
            ExpectEqual(results.GetValueOrDefault(name), expected, $"REQ-8 {run}: result of {name}");
        }
        foreach (var (name, expected) in OtherResults)
        {
            ExpectEqual(results.GetValueOrDefault(name), expected, $"REQ-8 {run}: result of {name}");
        }
    }

    private void TestPackedGame()
    {
        string output = RunGame("--main-pack", Pack, "reads");
        var results = GetResults(output);
        TestResults(results, "packed game");
        ExpectEqual(results.GetValueOrDefault("intro"), "Welcome to the game.", "a file of the pack is read");

        foreach (string name in FileResults.Keys)
        {
            ExpectEqual(Count(output, GetFileText($"res://missing/{name}.txt")), 1, $"REQ-1, REQ-5: {name} warns once");
        }
        ExpectEqual(Count(output, GetFileText("res://credits.txt")), 1, "credits.txt read 100 times warns once");
        ExpectEqual(Count(output, FolderText), 1, "REQ-6: a missing folder warns once");
        ExpectEqual(Count(output, SpellingText), 1, "another spelling warns once");
        ExpectEqual(Count(output, ConvertedText), 1, "a converted copy warns once");

        ExpectEqual(Count(output, "'res://quiet"), 0, "REQ-9: file_exists(), dir_exists_absolute() and writing stay quiet");
        ExpectEqual(Count(output, "'user://"), 0, "REQ-10: a missing user:// file stays quiet");
        ExpectEqual(CountWarnings(output), FileResults.Count + 4, "no other path warns");
    }

    private void TestNoReads()
    {
        string output = RunGame("--main-pack", Pack, "none");
        ExpectEqual(CountWarnings(output), 0, "REQ-12: the start of a game without reads stays quiet");
    }

    private void TestRunFromProject()
    {
        string output = RunGame("--path", "res://", "reads");
        TestResults(GetResults(output), "project");
        ExpectEqual(CountWarnings(output), 0, "REQ-11: a run from the project folder stays quiet");

        output = RunGame("--path", "res://", ProjectSettings.GlobalizePath(ExtraPack));
        Expect(output.Contains("PACK true"), "the extra pack is loaded");
        var results = GetResults(output);
        TestResults(results, "extra pack");
        ExpectEqual(results.GetValueOrDefault("intro"), "Welcome to the game.", "a file of the extra pack is read");
        ExpectEqual(CountWarnings(output), 0, "REQ-11: a run from the project folder with an extra pack stays quiet");
    }

    /// <summary>
    /// REQ-14: every read gives back in C# what it gives back in GDScript. This run has no main pack, so it prints nothing:
    /// the warning from C# needs a real export.
    /// </summary>
    private void TestReadsInCSharp()
    {
        byte[] key = new byte[32];
        using var config = new ConfigFile();
        var results = new Dictionary<string, string>
        {
            ["open"] = Opened(FileAccess.Open(GetMissingPath("open"), FileAccess.ModeFlags.Read)),
            ["open_encrypted"] = Opened(FileAccess.OpenEncrypted(GetMissingPath("open_encrypted"), FileAccess.ModeFlags.Read, key)),
            ["open_encrypted_with_pass"] = Opened(FileAccess.OpenEncryptedWithPass(GetMissingPath("open_encrypted_with_pass"), FileAccess.ModeFlags.Read, Password)),
            ["open_compressed"] = Opened(FileAccess.OpenCompressed(GetMissingPath("open_compressed"), FileAccess.ModeFlags.Read)),
            ["get_file_as_string"] = $"{FileAccess.GetFileAsString(GetMissingPath("get_file_as_string")).Length}, {(int)FileAccess.GetOpenError()}",
            ["get_file_as_bytes"] = $"{FileAccess.GetFileAsBytes(GetMissingPath("get_file_as_bytes")).Length}, {(int)FileAccess.GetOpenError()}",
            ["get_md5"] = FileAccess.GetMd5(GetMissingPath("get_md5")),
            ["get_sha256"] = FileAccess.GetSha256(GetMissingPath("get_sha256")),
            ["load"] = $"{(int)config.Load(GetMissingPath("load"))}",
            ["load_encrypted"] = $"{(int)config.LoadEncrypted(GetMissingPath("load_encrypted"), key)}",
            ["load_encrypted_pass"] = $"{(int)config.LoadEncryptedPass(GetMissingPath("load_encrypted_pass"), Password)}",
            ["spelling"] = Opened(FileAccess.Open("res://docs/Intro.txt", FileAccess.ModeFlags.Read)),
            ["converted"] = Opened(FileAccess.Open("res://icon.png", FileAccess.ModeFlags.Read)),
            ["folder"] = $"{(DirAccess.Open("res://data") == null ? "null" : "folder")}, {(int)DirAccess.GetOpenError()}",
            ["credits"] = Opened(FileAccess.Open("res://credits.txt", FileAccess.ModeFlags.Read)),
            ["file_exists"] = FileAccess.FileExists("res://quiet/file_exists.txt") ? "true" : "false",
            ["dir_exists"] = DirAccess.DirExistsAbsolute("res://quiet") ? "true" : "false",
            ["user"] = Opened(FileAccess.Open("user://quiet/save.dat", FileAccess.ModeFlags.Read)),
            ["write"] = FileAccess.Open("res://quiet/write.txt", FileAccess.ModeFlags.Write) == null ? "null" : "file",
        };
        TestResults(results, "C#");
    }

    private static string GetMissingPath(string name)
        => $"res://missing/{name}.txt";

    /// <summary>What a script sees: the value and the error code.</summary>
    private static string Opened(FileAccess file)
        => $"{(file == null ? "null" : "file")}, {(int)FileAccess.GetOpenError()}";
}
