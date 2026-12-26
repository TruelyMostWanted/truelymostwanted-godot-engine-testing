using System;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ColorTokensTests;

/// <summary>
/// Color tokens (ColorTokens, ColorTokenServer, ColorTokenTheme). Same tests as scripts/gd/Test.gd.
/// Wrong names and files print errors, so they run in a second process (desktop only) and this console stays clean.
/// The shader is checked on its picture: that needs a display and is skipped with --headless.
/// </summary>
public partial class Test : FeatureTest
{
    private const string ErrorsArgument = "--color-token-errors";
    private const string BrokenProject = "user://color_tokens_missing_file_cs";
    private static readonly Color InkLight = new(0.25f, 0.125f, 0.0f);
    private static readonly Color InkDark = new(0.75f, 0.875f, 1.0f);
    private static readonly Color Fixed = new(0.125f, 0.5f, 0.25f);
    private static readonly Color Magenta = new(1.0f, 0.0f, 1.0f);

    private int _signals;
    private int _finished;

    protected override async Task RunTests()
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), ErrorsArgument) >= 0)
        {
            await PrintErrors();
            return;
        }
        AccessibilitySettingsServer.SetColorScheme(AccessibilitySettingsServer.ColorScheme.Default);
        ColorTokenServer.Singleton.TokensChanged += CountSignal;
        await EndFrame();
        TestNotUsed();
        await TestNames();
        await TestEdit();
        await TestMode();
        await TestHighContrast();
        await TestSignal();
        await TestOwnTheme();
        await TestShader();
        TestWrongNames();
        TestMissingFile();
        ExpectEqual(_finished, 10, "every test ran to its end");
        ColorTokenServer.Singleton.TokensChanged -= CountSignal;
        ColorTokenServer.Tokens = null;
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.System;
    }

    private void CountSignal() => _signals++;

    /// <summary>The signal comes at the end of a frame, after ProcessFrame: only the second one is safely behind it.</summary>
    private async Task EndFrame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static ColorTokens CreateTokens()
    {
        ColorTokens tokens = ColorTokens.CreateDefault();
        tokens.SetColor("ink", ColorTokens.Appearance.Light, InkLight);
        tokens.SetColor("ink", ColorTokens.Appearance.Dark, InkDark);
        return tokens;
    }

    private async Task<ColorTokens> UseTokens()
    {
        ColorTokens tokens = CreateTokens();
        ColorTokenServer.Tokens = tokens;
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Light;
        await EndFrame();
        _signals = 0;
        return tokens;
    }

    private static bool HasName(string token) => Array.IndexOf(ColorTokenServer.GetTokenNames(), token) >= 0;

    private void TestNotUsed()
    {
        ExpectEqual(ColorTokenServer.Tokens, null, "REQ-18: a project without a resource has no tokens");
        ExpectEqual(ColorTokenServer.Mode, ColorTokenServer.ModeEnum.System, "REQ-18: the mode is the one of the system");
        ExpectEqual(ThemeDB.GetProjectTheme(), null, "REQ-18: no theme is set for the project");
        var button = new Button();
        AddChild(button);
        ExpectEqual(button.GetThemeColor("font_color"), new Color(0.875f, 0.875f, 0.875f), "REQ-18: a button has the text color of Godot");
        var style = button.GetThemeStylebox("normal") as StyleBoxFlat;
        Expect(style != null && style == ThemeDB.GetDefaultTheme().GetStylebox("normal", "Button"), "REQ-18: a button has the style box of Godot");
        button.Free();
        ExpectEqual(Colors.Red, new Color(1.0f, 0.0f, 0.0f), "REQ-18: the fixed colors stay");
        _finished++;
    }

    private async Task TestNames()
    {
        ExpectEqual(ColorTokenServer.GetTokenNames().Length, 24, "REQ-1: 24 common names without a resource");
        await UseTokens();
        ExpectEqual(ColorTokenServer.GetColor("ink"), InkLight, "REQ-1: an own name gives its color");
        ExpectEqual(ColorTokenServer.GetColor("problem"), new Color(0xc02b2bff), "REQ-1: a common name gives its color");
        Expect(HasName("ink"), "REQ-1: the own name is in the list");
        ExpectEqual(ColorTokenServer.GetColor("inc", Fixed), Fixed, "REQ-16: an unknown name gives the own default");
        _finished++;
    }

    private async Task TestEdit()
    {
        ColorTokens tokens = await UseTokens();
        tokens.SetColor("road", ColorTokens.Appearance.Light, Fixed);
        ExpectEqual(ColorTokenServer.GetColor("road"), Fixed, "REQ-3: a new name has a color at once");
        Expect(tokens.HasColor("road", ColorTokens.Appearance.Light), "REQ-3: the new name has a color for light");
        Expect(!tokens.HasColor("road", ColorTokens.Appearance.Dark), "REQ-3: and none for dark");
        ExpectEqual(tokens.GetColor("road", ColorTokens.Appearance.Dark), Fixed, "REQ-3: dark takes the color for light");
        tokens.RenameToken("road", "path");
        ExpectEqual(ColorTokenServer.GetColor("path"), Fixed, "REQ-3: the color goes with the new name");
        Expect(!tokens.HasToken("road"), "REQ-3: the old name is gone");
        tokens.SetColor("path", ColorTokens.Appearance.Dark, InkDark);
        tokens.ClearColor("path", ColorTokens.Appearance.Light);
        ExpectEqual(ColorTokenServer.GetColor("path"), InkDark, "REQ-3: without its color for light the name takes the one for dark");
        tokens.RemoveToken("path");
        Expect(!HasName("path"), "REQ-3: a removed name is not in the list");
        tokens.SetColor("text", ColorTokens.Appearance.Light, Fixed);
        tokens.RemoveToken("text");
        ExpectEqual(ColorTokenServer.GetColor("text"), ColorTokens.CreateDefault().Light["text"], "REQ-3: a removed common name has its default color again");
        _finished++;
    }

    private async Task TestMode()
    {
        await UseTokens();
        var button = new Button { Theme = new ColorTokenTheme() };
        AddChild(button);
        await EndFrame();
        ExpectEqual(button.GetThemeColor("font_color"), ColorTokenServer.GetColor("text"), "REQ-5: a button has the color of the text");
        Expect(!ColorTokenServer.IsDark(), "REQ-5: light is not dark");

        // What a drawing and a button show at the end of the frame of the signal, before it is drawn.
        ulong signalFrame = 0;
        ulong seenFrame = 1;
        Color drawing = Magenta;
        Color text = Magenta;
        void Look()
        {
            seenFrame = Engine.GetProcessFrames();
            drawing = ColorTokenServer.GetColor("ink");
            text = button.GetThemeColor("font_color");
        }
        void OnChanged()
        {
            signalFrame = Engine.GetProcessFrames();
            Callable.From(Look).CallDeferred();
        }
        ColorTokenServer.Singleton.TokensChanged += OnChanged;
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Dark;
        Expect(ColorTokenServer.IsDark(), "REQ-5: dark at once");
        ExpectEqual(ColorTokenServer.GetAppearance(), ColorTokens.Appearance.Dark, "REQ-5: the look is dark");
        ExpectEqual(ColorTokenServer.GetColor("ink"), InkDark, "REQ-5: the color is the one for dark at once");
        Color textColor = ColorTokenServer.GetColor("text");
        await EndFrame();
        ColorTokenServer.Singleton.TokensChanged -= OnChanged;
        ExpectEqual(seenFrame, signalFrame, "REQ-5: drawing and menu change in the same frame");
        ExpectEqual(drawing, InkDark, "REQ-5: the drawing is dark");
        ExpectEqual(text, textColor, "REQ-5: the button is dark");

        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.System;
        bool isDark = !DisplayServer.IsDarkModeSupported() || DisplayServer.IsDarkMode();
        ExpectEqual(ColorTokenServer.IsDark(), isDark, "REQ-5: as the system, or dark if it does not tell");
        button.Free();
        _finished++;
    }

    private async Task TestHighContrast()
    {
        ColorTokens tokens = await UseTokens();
        var surface = new Color(0.125f, 0.125f, 0.0f);
        tokens.SetColor("surface", ColorTokens.Appearance.HighContrastDark, surface);
        var button = new Button { Theme = new ColorTokenTheme() };
        AddChild(button);
        AccessibilitySettingsServer.SetColorScheme(AccessibilitySettingsServer.ColorScheme.HighContrastDark);
        await EndFrame();
        ExpectEqual(ColorTokenServer.GetAppearance(), ColorTokens.Appearance.HighContrastDark, "REQ-7: the look is high contrast");
        ExpectEqual(ColorTokenServer.Mode, ColorTokenServer.ModeEnum.Light, "REQ-7: the mode is kept, but does not count");
        ExpectEqual(ColorTokenServer.GetColor("text"), Colors.White, "REQ-7: the text is white");
        ExpectEqual(button.GetThemeColor("font_color"), Colors.White, "REQ-7: the text of a button too");
        ExpectEqual(ColorTokenServer.GetColor("surface"), surface, "REQ-7: a color of the project counts");
        foreach (string role in new[] { "text", "surface", "accent", "border", "focus", "problem" })
        {
            ExpectEqual(ColorTokenServer.GetColor(role), AccessibilitySettingsServer.GetSchemeColor(role), $"REQ-7: {role} is the same for drawings and menus");
        }
        AccessibilitySettingsServer.SetColorScheme(AccessibilitySettingsServer.ColorScheme.Default);
        await EndFrame();
        ExpectEqual(ColorTokenServer.GetAppearance(), ColorTokens.Appearance.Light, "REQ-7: without the scheme the mode counts again");
        button.Free();
        _finished++;
    }

    private async Task TestSignal()
    {
        ColorTokens tokens = await UseTokens();
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Dark;
        tokens.SetColor("ink", ColorTokens.Appearance.Dark, Fixed);
        tokens.SetColor("road", ColorTokens.Appearance.Dark, Fixed);
        ExpectEqual(_signals, 0, "REQ-8: no signal before the end of the frame");
        await EndFrame();
        ExpectEqual(_signals, 1, "REQ-8: one signal for three changes");
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Light;
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Dark;
        await EndFrame();
        ExpectEqual(_signals, 1, "REQ-8: no signal if the colors are the same as before");
        _finished++;
    }

    private async Task TestOwnTheme()
    {
        await UseTokens();
        var box = new StyleBoxFlat { BgColor = Fixed };
        var source = new Theme();
        source.SetColor("font_color", "Label", Fixed);
        source.SetStylebox("normal", "Button", box);
        source.SetTypeVariation("DangerButton", "Button");
        var theme = new ColorTokenTheme { Source = source };
        theme.SetColorLink("DangerButton/styles/normal:bg_color", "problem");
        theme.SetColorLink("Label/colors/font_shadow_color", "ink");
        await EndFrame();
        ExpectEqual(theme.GetColor("font_color", "Label"), Fixed, "REQ-10: a color of my theme stays");
        ExpectEqual((theme.GetStylebox("normal", "Button") as StyleBoxFlat)?.BgColor, Fixed, "REQ-10: a style box of my theme stays");
        ExpectEqual(theme.GetColor("font_shadow_color", "Label"), InkLight, "REQ-10: a linked color follows its name");
        ExpectEqual((theme.GetStylebox("normal", "DangerButton") as StyleBoxFlat)?.BgColor, ColorTokenServer.GetColor("problem"), "REQ-10: a linked style box too");
        ExpectEqual(theme.GetColorLink("Label/colors/font_shadow_color").ToString(), "ink", "REQ-10: the link can be read");
        ExpectEqual(theme.GetColorLink("Label/colors/font_color").ToString(), "", "REQ-10: a color of my theme has no link");
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Dark;
        await EndFrame();
        ExpectEqual(theme.GetColor("font_color", "Label"), Fixed, "REQ-10: my color stays in dark");
        ExpectEqual(theme.GetColor("font_shadow_color", "Label"), InkDark, "REQ-10: the linked color is dark");
        ExpectEqual(box.BgColor, Fixed, "REQ-10: my style box is not changed");
        theme.ClearColorLink("Label/colors/font_shadow_color");
        theme.BuiltInLinks = false;
        await EndFrame();
        ExpectEqual(theme.ColorLinks.Count, 1, "REQ-10: a link can be removed");
        ExpectEqual(theme.GetColorLink("LineEdit/colors/font_color").ToString(), "", "REQ-10: the links of the engine can be off");
        _finished++;
    }

    private async Task TestShader()
    {
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("  SKIP  REQ-12: the shader (needs a display)");
            _finished++;
            return;
        }
        await UseTokens();
        var shader = new Shader { Code = "shader_type canvas_item;\nglobal uniform vec4 token_ink : source_color;\nvoid fragment() {\n\tCOLOR = token_ink;\n}\n" };
        var river = new ColorRect { Size = new Vector2(16, 16), Material = new ShaderMaterial { Shader = shader } };
        var viewport = new SubViewport { Size = new Vector2I(16, 16), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        viewport.AddChild(river);
        AddChild(viewport);
        ExpectNear(await GetPixel(viewport), InkLight, "REQ-12: the shader has the color for light");
        ColorTokenServer.Mode = ColorTokenServer.ModeEnum.Dark;
        ExpectNear(await GetPixel(viewport), InkDark, "REQ-12: the shader has the color for dark");
        viewport.Free();
        _finished++;
    }

    private async Task<Color> GetPixel(SubViewport viewport)
    {
        await EndFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return viewport.GetTexture().GetImage().GetPixel(8, 8);
    }

    /// <summary>A picture has 8 bits per channel.</summary>
    private void ExpectNear(Color actual, Color expected, string message)
    {
        bool isNear = Mathf.Abs(actual.R - expected.R) < 0.01f && Mathf.Abs(actual.G - expected.G) < 0.01f && Mathf.Abs(actual.B - expected.B) < 0.01f;
        Expect(isNear, $"{message} (expected {expected}, got {actual})");
    }

    /// <summary>Runs in the second process: the results stand in lines with PROBE, the messages of the engine between them.</summary>
    private async Task PrintErrors()
    {
        ColorTokens tokens = await UseTokens();
        GD.Print($"PROBE unknown {ColorTokenServer.GetColor("inc") == Magenta}");
        GD.Print($"PROBE again {ColorTokenServer.GetColor("inc") == Magenta}");
        tokens.SetColor("1 ink", ColorTokens.Appearance.Light, Fixed);
        GD.Print($"PROBE refused {!tokens.HasToken("1 ink")}");
        var theme = new ColorTokenTheme();
        theme.SetColorLink("Label/font_color", "ink");
        GD.Print($"PROBE no link {theme.ColorLinks.Count == 0}");
        theme.SetColorLink("DangerButon/styles/normal:bg_color", "problem");
        theme.SetColorLink("Label/colors/font_color", "ink");
        await EndFrame();
        GD.Print($"PROBE goes on {theme.GetColor("font_color", "Label") == InkLight}");
    }

    private void TestWrongNames()
    {
        if (!OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  REQ-16, REQ-17: wrong names (needs a desktop platform to start a second process)");
            _finished++;
            return;
        }
        string text = Execute(["--headless", "--path", ProjectSettings.GlobalizePath("res://"), SceneFilePath, "--", ErrorsArgument]);
        Expect(text.Contains("PROBE unknown True"), "REQ-16: an unknown name gives magenta");
        Expect(text.Contains("PROBE again True"), "REQ-16: also the second time");
        ExpectEqual(text.Split("no token \"inc\"").Length - 1, 1, "REQ-16: one warning for two calls");
        Expect(text.Contains("PROBE refused True"), "REQ-17: a name that is not allowed is not added");
        Expect(text.Contains("The color token name \"1 ink\" is not allowed"), "REQ-17: the error names it");
        Expect(text.Contains("PROBE no link True"), "REQ-17: a wrong path is no link");
        Expect(text.Contains("\"Label/font_color\" is no path of a color"), "REQ-17: the error names the path");
        Expect(text.Contains("no style box for the link \"DangerButon/styles/normal:bg_color\""), "REQ-17: the error names the link to nothing");
        Expect(text.Contains("PROBE goes on True"), "REQ-17: the other links work");
        _finished++;
    }

    private void TestMissingFile()
    {
        if (!OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  REQ-17: a missing file (needs a desktop platform to start a second process)");
            _finished++;
            return;
        }
        string folder = ProjectSettings.GlobalizePath(BrokenProject);
        DirAccess.MakeDirRecursiveAbsolute(folder);
        Write(folder.PathJoin("project.godot"), "config_version=5\n\n[application]\n\nconfig/name=\"color-tokens\"\n\n[gui]\n\ncolors/tokens=\"res://theme/color_tokens.tres\"\n");
        Write(folder.PathJoin("probe.gd"), "extends SceneTree\n\n\nfunc _init() -> void:\n\tprint(\"PROBE names %d\" % ColorTokenServer.get_token_names().size())\n\tquit()\n");
        string text = Execute(["--headless", "--path", folder, "--script", "res://probe.gd"]);
        ExpectEqual(text.Split("cannot load \"res://theme/color_tokens.tres\"").Length - 1, 1, "REQ-17: one error names the missing file");
        Expect(text.Contains("PROBE names 24"), "REQ-17: the game goes on with the common names");
        RemoveFolder(folder);
        _finished++;
    }

    private string Execute(string[] arguments)
    {
        var output = new Godot.Collections.Array();
        int code = OS.Execute(OS.GetExecutablePath(), arguments, output, readStderr: true);
        ExpectEqual(code, 0, "the second process ends without a failure");
        return string.Join("", output);
    }

    private static void Write(string path, string text)
    {
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreString(text);
    }

    private static void RemoveFolder(string folder)
    {
        using DirAccess dir = DirAccess.Open(folder);
        dir.IncludeHidden = true;
        foreach (string file in dir.GetFiles())
        {
            dir.Remove(file);
        }
        foreach (string subFolder in dir.GetDirectories())
        {
            RemoveFolder(folder.PathJoin(subFolder));
        }
        DirAccess.RemoveAbsolute(folder);
    }
}
