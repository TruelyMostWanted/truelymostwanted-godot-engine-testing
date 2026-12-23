using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.MissingExportFiles;

/// <summary>
/// The reads of read_files.gd in C#, with the same paths, results and modes (REQ-14). C# needs its assembly, which a pack
/// written by the test does not have, so the warnings are counted in a real export, started with <c>-- reads</c>. The export
/// templates ignore <c>-s</c>: <c>application/run/main_loop_type</c> names a global class that inherits this one.
/// </summary>
public partial class ReadFiles : SceneTree
{
    private const string Password = "secret";

    public override void _Initialize()
    {
        string mode = OS.GetCmdlineUserArgs()[0];
        if (mode == "load")
        {
            GD.Print($"LOADED {ToText(ResourceLoader.Load("res://missing_resource.tres") != null)}");
        }
        else if (mode != "none")
        {
            if (mode != "reads")
            {
                GD.Print($"PACK {ToText(ProjectSettings.LoadResourcePack(mode))}");
            }
            var results = new Godot.Collections.Dictionary<string, string>(Read());
            GD.Print($"RESULTS {Json.Stringify(results)}");
        }
        Quit();
    }

    /// <summary>Makes every read once and gives back what a script sees.</summary>
    public static Dictionary<string, string> Read()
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
            ["intro"] = FileAccess.GetFileAsString("res://docs/intro.txt").Trim(),
            ["spelling"] = Opened(FileAccess.Open("res://docs/Intro.txt", FileAccess.ModeFlags.Read)),
            ["converted"] = Opened(FileAccess.Open("res://icon.png", FileAccess.ModeFlags.Read)),
            ["folder"] = $"{(DirAccess.Open("res://data") == null ? "null" : "folder")}, {(int)DirAccess.GetOpenError()}",
            ["file_exists"] = ToText(FileAccess.FileExists("res://quiet/file_exists.txt")),
            ["dir_exists"] = ToText(DirAccess.DirExistsAbsolute("res://quiet")),
            ["user"] = Opened(FileAccess.Open("user://quiet/save.dat", FileAccess.ModeFlags.Read)),
            ["write"] = FileAccess.Open("res://quiet/write.txt", FileAccess.ModeFlags.Write) == null ? "null" : "file",
        };
        for (int i = 0; i < 100; i++)
        {
            results["credits"] = Opened(FileAccess.Open("res://credits.txt", FileAccess.ModeFlags.Read));
        }
        return results;
    }

    private static string GetMissingPath(string name)
        => $"res://missing/{name}.txt";

    /// <summary>A bool as GDScript prints it.</summary>
    private static string ToText(bool value)
        => value ? "true" : "false";

    /// <summary>What a script sees: the value and the error code.</summary>
    private static string Opened(FileAccess file)
        => $"{(file == null ? "null" : "file")}, {(int)FileAccess.GetOpenError()}";
}
