using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ScreenshotOverlays;

/// <summary>Test of Screenshot Overlays, one method per requirement of the engine issue #1424 that a project can prove. Same tests as scripts/gd/Test.gd.
/// Headless there is nothing to capture: the checks that need a window print "skipped, no window". The console shows the errors of the wrong input.</summary>
public partial class Test : FeatureTest
{
    private const string Folder = "user://screenshot-overlays-test";
    private const string Settings = "display/screenshots/overlay/";
    private const string DefaultText = "{project} {version}\n{engine}\n{cpu}\n{gpu}\n{ram}\n{year}-{month}-{day} {hour}:{minute}:{second}";
    private const int Margin = 8;
    private const int FontSize = 16;

    private static readonly Vector2I PictureSize = new(1280, 720);
    private static readonly Color PictureColor = new(0.5f, 0.6f, 0.7f);
    private static readonly Rect2I NoRect = new();

    private readonly bool _hasWindow = DisplayServer.GetName() != "headless";
    private readonly MessageCounter _messages = new();
    private readonly HashSet<string> _saved = [];
    private readonly PackedScene _overlayBox = GD.Load<PackedScene>(path: "res://resources/overlay_box.tscn");
    private readonly PackedScene _overlayWrongRoot = GD.Load<PackedScene>(path: "res://resources/overlay_wrong_root.tscn");
    private Vector2 _playerPosition = new(3, 4);
    private double _firstSceneTime;

    public partial class MessageCounter : Logger
    {
        private int _count;

        public int Count => _count;

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            System.Threading.Interlocked.Increment(ref _count);
        }
    }

    protected override async Task RunTests()
    {
        OS.AddLogger(logger: _messages);
        ProjectSettings.SetSetting("display/screenshots/folder", Folder);
        ScreenshotServer.ScreenshotSaved += OnScreenshotSaved;
        TestSwitchAndSettings();
        if (_hasWindow)
        {
            MeasureFirstScene();
        }
        TestDefaultLines();
        TestPlaceholders();
        TestGameLines();
        TestMethodLines();
        TestGoneObject();
        TestCornersAndScale();
        TestOneLine();
        TestOwnPicture();
        TestTextForScript();
        TestWrongInput();
        TestWrongScene();
        if (_hasWindow)
        {
            await TestSavedPictures();
            await TestViewportAndScreen();
            await TestTinyPicture();
            TestSceneCoversPicture();
            TestSceneValues();
            await TestSceneInSavedPicture();
            TestDeliveredBox();
        }
        else
        {
            foreach (string requirement in new[] { "REQ-1, 8, 17: saved pictures", "REQ-19: formats, viewports, screens", "REQ-20: tiny picture", "REQ-25, 29: scene", "REQ-26: values in a scene", "REQ-27: saved scene", "REQ-30: delivered box" })
            {
                GD.Print("  skipped, no window: ", requirement);
            }
        }
        Measure();
        Reset();
        ScreenshotServer.ScreenshotSaved -= OnScreenshotSaved;
        foreach (string path in _saved)
        {
            DirAccess.RemoveAbsolute(path);
        }
        DirAccess.RemoveAbsolute(Folder);
        OS.RemoveLogger(logger: _messages);
    }

    // ---- helpers

    private static void Reset()
    {
        ScreenshotOverlayServer.Enabled = false;
        ScreenshotOverlayServer.Scene = null;
        ScreenshotOverlayServer.Text = DefaultText;
        ScreenshotOverlayServer.Layout = ScreenshotOverlayServer.LayoutEnum.Box;
        ScreenshotOverlayServer.Corner = Corner.BottomLeft;
        ScreenshotOverlayServer.TextScale = 1.0f;
        ScreenshotOverlayServer.LineRemoveAll();
    }

    private static Image MakePicture(Vector2I size)
    {
        Image image = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
        image.Fill(PictureColor);
        return image;
    }

    private Image Draw() => Draw(PictureSize);

    private Image Draw(Vector2I size)
    {
        Image image = MakePicture(size);
        ExpectEqual(ScreenshotOverlayServer.DrawOverlay(image: image), Error.Ok, $"DrawOverlay on {size} returns Ok");
        return image;
    }

    private static PackedScene Pack(Node node)
    {
        var scene = new PackedScene();
        scene.Pack(node);
        node.Free();
        return scene;
    }

    private static PackedScene PackLabel(string text) => Pack(new Label { Text = text });

    /// <summary>The part of the picture that is not the same any more.</summary>
    private static Rect2I GetChangedRect(Image before, Image after)
    {
        byte[] bytesBefore = GetPixels(before);
        byte[] bytesAfter = GetPixels(after);
        ReadOnlySpan<int> pixelsBefore = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(bytesBefore);
        ReadOnlySpan<int> pixelsAfter = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(bytesAfter);
        int width = before.GetWidth();
        Rect2I rect = NoRect;
        for (int y = 0; y < before.GetHeight(); y++)
        {
            ReadOnlySpan<int> rowBefore = pixelsBefore.Slice(y * width, width);
            ReadOnlySpan<int> rowAfter = pixelsAfter.Slice(y * width, width);
            if (rowBefore.SequenceEqual(rowAfter))
            {
                continue;
            }
            int first = rowBefore.CommonPrefixLength(rowAfter);
            int last = width - 1;
            while (rowBefore[last] == rowAfter[last])
            {
                last--;
            }
            var changed = new Rect2I(first, y, last - first + 1, 1);
            rect = rect.HasArea() ? rect.Merge(changed) : changed;
        }
        return rect;
    }

    private static byte[] GetPixels(Image image)
    {
        var copy = new Image();
        copy.CopyFrom(image);
        copy.Convert(Image.Format.Rgba8);
        return copy.GetData();
    }

    /// <summary>The box at the bottom left: its padding is dark on every background, white letters are beside it. Works for JPG, too.</summary>
    private static bool HasBox(Image image)
    {
        int unit = Math.Max(FontSize * Math.Min(image.GetWidth(), image.GetHeight()) / 720, 8);
        Color padding = image.GetPixel(unit * 3 / 4, image.GetHeight() - 1 - unit * 3 / 4);
        int whitePixels = 0;
        for (int y = image.GetHeight() - unit * 4; y < image.GetHeight() - unit; y++)
        {
            for (int x = unit; x < unit * 12; x++)
            {
                Color color = image.GetPixel(x, y);
                if (Math.Min(color.R, Math.Min(color.G, color.B)) > 0.75f)
                {
                    whitePixels++;
                }
            }
        }
        return Math.Max(padding.R, Math.Max(padding.G, padding.B)) < 0.3f && whitePixels > 10;
    }

    private Vector2 GetPlayerPosition() => _playerPosition;

    private void OnScreenshotSaved(string path, Image image) => _saved.Add(path);

    private async Task NextFrame() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

    // ---- the lines, with and without a window

    private void TestSwitchAndSettings()
    {
        Expect(Engine.HasSingleton("ScreenshotOverlayServer"), "REQ-1: ScreenshotOverlayServer is a singleton");
        ExpectEqual(ScreenshotOverlayServer.Enabled, false, "REQ-1: off at first");
        ExpectEqual((bool)ProjectSettings.GetSetting(Settings + "enabled"), false, "REQ-1: the setting is off at first");
        ExpectEqual((string)ProjectSettings.GetSetting(Settings + "text"), DefaultText, "REQ-2: the setting has the six lines");
        ExpectEqual((ScreenshotOverlayServer.LayoutEnum)(int)ProjectSettings.GetSetting(Settings + "layout"), ScreenshotOverlayServer.LayoutEnum.Box, "REQ-24: the setting is the box");
        ExpectEqual((Corner)(int)ProjectSettings.GetSetting(Settings + "corner"), Corner.BottomLeft, "REQ-11: the setting is bottom left");
        ExpectEqual((float)ProjectSettings.GetSetting(Settings + "text_scale"), 1.0f, "REQ-11: the setting is the normal size");
        ExpectEqual((string)ProjectSettings.GetSetting(Settings + "scene"), "", "REQ-25: the setting has no scene");
        ExpectEqual(ScreenshotOverlayServer.Text, DefaultText, "REQ-2: the server starts with the text of the setting");
        ExpectEqual(ScreenshotOverlayServer.Layout, ScreenshotOverlayServer.LayoutEnum.Box, "REQ-24: the server starts with the box");
        ExpectEqual(ScreenshotOverlayServer.Corner, Corner.BottomLeft, "REQ-11: the server starts bottom left");
        ExpectEqual(ScreenshotOverlayServer.TextScale, 1.0f, "REQ-11: the server starts with the normal size");
        Expect(ScreenshotOverlayServer.Scene == null, "REQ-25: the server starts without a scene");
    }

    private void TestDefaultLines()
    {
        Reset();
        string[] lines = ScreenshotOverlayServer.MakeOverlayText().Split('\n');
        var expected = new List<string> { "screenshot-overlays 1.4.2", ScreenshotOverlayServer.GetValue(name: "engine") };
        expected.AddRange(new[] { "cpu", "gpu", "ram" }.Select(name => ScreenshotOverlayServer.GetValue(name: name)).Where(value => value != ""));
        ExpectEqual(string.Join("\n", lines.SkipLast(1)), string.Join("\n", expected), "REQ-2: title, engine, processor, graphics card, memory in this order");
        Expect(expected[1].StartsWith("Truely "), "REQ-2: the engine starts with Truely");
        Expect(System.Text.RegularExpressions.Regex.IsMatch(lines[^1], @"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d$"), $"REQ-2: date and time are last (got {lines[^1]})");
        if (_hasWindow)
        {
            Expect(ScreenshotOverlayServer.GetValue(name: "gpu") != "", "REQ-2: with a window the graphics card is known");
        }
    }

    private void TestPlaceholders()
    {
        Reset();
        ScreenshotOverlayServer.Text = "{project};{version};{year};{month};{day};{hour};{minute};{second};{millisecond};{unix};{fps};{physics_frame};{unknown}";
        string[] values = ScreenshotOverlayServer.MakeOverlayText().Split(';');
        ExpectEqual(values.Length, 13, "REQ-3: all placeholders in one line");
        ExpectEqual(values[0], "screenshot-overlays", "REQ-3: {project}");
        ExpectEqual(values[1], "1.4.2", "REQ-3: {version}");
        ExpectEqual(values[2].Length, 4, "REQ-3: {year} has four digits");
        for (int i = 3; i < 8; i++)
        {
            Expect(values[i].Length == 2 && values[i].IsValidInt(), $"REQ-3: month to second have two digits (got {values[i]})");
        }
        ExpectEqual(values[8].Length, 3, "REQ-3: {millisecond} has three digits");
        Expect(Math.Abs(values[9].ToInt() - (long)Time.GetUnixTimeFromSystem()) <= 1, "REQ-3: {unix} is now");
        Expect(values[10].IsValidInt(), "REQ-3: {fps} is a number");
        Expect(values[11].IsValidInt(), "REQ-3: {physics_frame} is a number");
        ExpectEqual(values[12], "{unknown}", "REQ-3: an unknown placeholder stays as typed");
        ScreenshotOverlayServer.Text = "{os}, {renderer}";
        Expect(ScreenshotOverlayServer.MakeOverlayText().StartsWith(ScreenshotOverlayServer.GetValue(name: "os")), "REQ-3: {os} is the system");
    }

    private void TestGameLines()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm";
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        ScreenshotOverlayServer.LineSet(name: "Seed", value: 48151623);
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm\nLevel: Forest\nSeed: 48151623", "REQ-5: added lines are below the others");
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Cave");
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm\nLevel: Cave\nSeed: 48151623", "REQ-5: a changed line keeps its place");
        ScreenshotOverlayServer.LineSet(name: "Level", value: "");
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm\nSeed: 48151623", "REQ-5: an empty line is left out");
        ScreenshotOverlayServer.LineRemove(name: "Seed");
        ScreenshotOverlayServer.LineRemove(name: "Nothing");
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm", "REQ-5: a removed line is gone");
        ScreenshotOverlayServer.LineSet(name: "Seed", value: 1);
        ScreenshotOverlayServer.LineRemoveAll();
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm", "REQ-5: LineRemoveAll keeps the lines of the text");
    }

    private void TestMethodLines()
    {
        Reset();
        ScreenshotOverlayServer.Text = "";
        ScreenshotOverlayServer.LineSet(name: "Position", value: Callable.From(func: GetPlayerPosition));
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Position: (3.0, 4.0)", "REQ-6: the line asks the method");
        _playerPosition = new Vector2(5, 6);
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Position: (5.0, 6.0)", "REQ-6: it asks again for each text");
        ExpectEqual(ScreenshotOverlayServer.GetValue(name: "Position"), "(5.0, 6.0)", "REQ-6: GetValue asks the method");
        ScreenshotOverlayServer.LineSet(name: "Position", value: Callable.From(func: () => ""));
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "", "REQ-6: an empty answer leaves the line out");
    }

    private void TestGoneObject()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm";
        var level = new Node();
        ScreenshotOverlayServer.LineSet(name: "In the tree", value: Callable.From(func: level.IsInsideTree));
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm\nIn the tree: false", "REQ-7: the line of the level is there");
        level.Free();
        int before = _messages.Count;
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), "Farm", "REQ-7: the level is gone, its line too");
        ExpectEqual(_messages.Count, before, "REQ-7: without an error");
    }

    // ---- box and line on a picture that the game already has

    private void TestCornersAndScale()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm\nForest";
        Image clean = MakePicture(PictureSize);
        foreach (Corner corner in new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomRight, Corner.BottomLeft })
        {
            ScreenshotOverlayServer.Corner = corner;
            Rect2I rect = GetChangedRect(clean, Draw());
            bool isLeft = corner is Corner.TopLeft or Corner.BottomLeft;
            bool isTop = corner is Corner.TopLeft or Corner.TopRight;
            ExpectEqual(isLeft ? rect.Position.X : PictureSize.X - rect.End.X, Margin, $"REQ-11: corner {corner}, distance to the side");
            ExpectEqual(isTop ? rect.Position.Y : PictureSize.Y - rect.End.Y, Margin, $"REQ-11: corner {corner}, distance to top or bottom");
            Expect(rect.Size.X < PictureSize.X / 2 && rect.Size.Y < PictureSize.Y / 2, $"REQ-11: corner {corner}, the rest stays the same");
        }
        Reset();
        ScreenshotOverlayServer.Text = "Farm\nForest";
        Rect2I normal = GetChangedRect(clean, Draw());
        ScreenshotOverlayServer.TextScale = 2.0f;
        Rect2I large = GetChangedRect(clean, Draw());
        Expect(large.Size.X > normal.Size.X && large.Size.Y > normal.Size.Y, $"REQ-11: TextScale 2 makes the box larger ({normal.Size}, {large.Size})");
    }

    private void TestOneLine()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm\nForest\nCave";
        Image clean = MakePicture(PictureSize);
        Rect2I box = GetChangedRect(clean, Draw());
        ScreenshotOverlayServer.Layout = ScreenshotOverlayServer.LayoutEnum.Line;
        Rect2I line = GetChangedRect(clean, Draw());
        Expect(line.Size.X > box.Size.X && line.Size.Y < box.Size.Y, $"REQ-24: one line is wider and lower than the box ({box.Size}, {line.Size})");
        ScreenshotOverlayServer.Text = string.Join("\n", new[] { "Farm ", "Forest ", "Cave " }.Select(word => string.Concat(Enumerable.Repeat(word, 15))));
        Rect2I rows = GetChangedRect(clean, Draw());
        Expect(rows.Size.Y > line.Size.Y, $"REQ-24: a line that is too long goes on in the next row ({line.Size}, {rows.Size})");
        Expect(rows.Size.X <= PictureSize.X - 2 * Margin, "REQ-24: the rows stay in the picture");
        ExpectEqual((int)ScreenshotOverlayServer.LayoutEnum.Max, 2, "REQ-24: two layouts");
    }

    private void TestOwnPicture()
    {
        Reset();
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        Image image = MakePicture(PictureSize);
        image.Convert(Image.Format.Rgb8);
        ExpectEqual(ScreenshotOverlayServer.DrawOverlay(image: image), Error.Ok, "REQ-14, 21: DrawOverlay works on a picture of the game, the switch is off");
        Expect(HasBox(image), "REQ-14, 21: the picture has the box");
        ExpectEqual(image.GetSize(), PictureSize, "REQ-14: the size stays");
        ExpectEqual(image.GetFormat(), Image.Format.Rgb8, "REQ-14: the format stays");
        ScreenshotOverlayServer.Enabled = true;
        Image clean = MakePicture(PictureSize);
        string path = ScreenshotServer.SaveScreenshot(image: clean, path: Folder.PathJoin("clean.png"));
        ExpectEqual(GetChangedRect(clean, Image.LoadFromFile(path)), NoRect, "REQ-14: SaveScreenshot adds no lines, the switch is on");
    }

    private void TestTextForScript()
    {
        Reset();
        ScreenshotOverlayServer.Text = "{project} {version}";
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        string text = ScreenshotOverlayServer.MakeOverlayText();
        ExpectEqual(text, "screenshot-overlays 1.4.2\nLevel: Forest", "REQ-16: the lines as text, the switch is off");
        ScreenshotOverlayServer.Enabled = true;
        ExpectEqual(ScreenshotOverlayServer.Enabled, true, "REQ-17: a script switches the lines on");
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText(), text, "REQ-16: the same text, the switch is on");
        ExpectEqual(ScreenshotOverlayServer.GetValue(name: "Level"), "Forest", "REQ-16: GetValue of a line of the game");
        ExpectEqual(ScreenshotOverlayServer.GetValue(name: "project"), "screenshot-overlays", "REQ-16: GetValue of a placeholder");
        ExpectEqual(ScreenshotOverlayServer.GetValue(name: "Nothing"), "", "REQ-16: GetValue of an unknown name is empty");
    }

    private void TestWrongInput()
    {
        Reset();
        GD.Print("  expected errors: seven, one for each wrong input");
        int before = _messages.Count;
        ScreenshotOverlayServer.LineSet(name: "", value: "Forest");
        ScreenshotOverlayServer.Layout = (ScreenshotOverlayServer.LayoutEnum)7;
        ScreenshotOverlayServer.Corner = (Corner)7;
        ScreenshotOverlayServer.TextScale = float.NaN;
        ExpectEqual(ScreenshotOverlayServer.MakeOverlayText().Contains("Forest"), false, "REQ-20: a line without a name is not added");
        ExpectEqual(ScreenshotOverlayServer.Layout, ScreenshotOverlayServer.LayoutEnum.Box, "REQ-20: an unknown layout changes nothing");
        ExpectEqual(ScreenshotOverlayServer.Corner, Corner.BottomLeft, "REQ-20: an unknown corner changes nothing");
        ExpectEqual(ScreenshotOverlayServer.TextScale, 1.0f, "REQ-20: a wrong size changes nothing");
        ExpectEqual(ScreenshotOverlayServer.DrawOverlay(image: null), Error.InvalidParameter, "REQ-20: no picture");
        Image compressed = Image.CreateFromData(128, 128, false, Image.Format.Dxt1, new byte[8192]);
        ExpectEqual(ScreenshotOverlayServer.DrawOverlay(image: compressed), Error.Unavailable, "REQ-20: a compressed picture");
        var tinySize = new Vector2I(95, 200);
        Image tiny = MakePicture(tinySize);
        ExpectEqual(ScreenshotOverlayServer.DrawOverlay(image: tiny), Error.Unavailable, "REQ-20: a side below 96 pixels");
        ExpectEqual(GetChangedRect(MakePicture(tinySize), tiny), NoRect, "REQ-20: the tiny picture stays as it was");
        ExpectEqual(_messages.Count, before + 7, "REQ-20: one message for each wrong input");
    }

    private void TestWrongScene()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm\nForest";
        Image box = Draw();
        GD.Print("  expected: an error for the wrong root, a warning if there is no window");
        int before = _messages.Count;
        ScreenshotOverlayServer.Scene = _overlayWrongRoot;
        ExpectEqual(GetChangedRect(box, Draw()), NoRect, "REQ-28: a wrong root gives the box");
        ExpectEqual(GetChangedRect(box, Draw()), NoRect, "REQ-28: a wrong root gives the box again");
        ExpectEqual(_messages.Count, before + 1, "REQ-28: one message for two pictures");
        if (!_hasWindow)
        {
            ScreenshotOverlayServer.Scene = _overlayBox;
            ExpectEqual(GetChangedRect(box, Draw()), NoRect, "REQ-28: without a window there is the box");
            ExpectEqual(GetChangedRect(box, Draw()), NoRect, "REQ-28: without a window there is the box again");
            ExpectEqual(_messages.Count, before + 2, "REQ-28: one message without a window");
        }
    }

    // ---- with a window

    private async Task TestSavedPictures()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm\nForest";
        await NextFrame();
        Image clean = ScreenshotServer.CaptureViewport();
        string path = ScreenshotServer.TakeScreenshot();
        ExpectEqual(GetChangedRect(clean, Image.LoadFromFile(path)), NoRect, "REQ-1: the switch is off, the file is as before");
        ScreenshotOverlayServer.Enabled = true;
        path = ScreenshotServer.TakeScreenshot();
        Image after = ScreenshotServer.CaptureViewport();
        ExpectEqual(GetChangedRect(clean, after), NoRect, "REQ-8, 14: CaptureViewport right after it is clean");
        Image picture = Image.LoadFromFile(path);
        Rect2I rect = GetChangedRect(clean, picture);
        Expect(HasBox(picture), "REQ-1, 17: the switch is on, the file has the box");
        Expect(rect.HasArea() && rect.End.X < clean.GetWidth() / 2 && rect.Position.Y > clean.GetHeight() / 2, $"REQ-1: only the corner is changed ({rect})");
        await NextFrame();
        ExpectEqual(GetChangedRect(clean, ScreenshotServer.CaptureViewport()), NoRect, "REQ-8: the next frame is clean");
        ScreenshotOverlayServer.Enabled = false;
        path = ScreenshotServer.TakeScreenshot();
        ExpectEqual(GetChangedRect(clean, Image.LoadFromFile(path)), NoRect, "REQ-17: switched off again, the file is clean");
    }

    private async Task TestViewportAndScreen()
    {
        Reset();
        ScreenshotOverlayServer.Text = "Farm\nForest";
        ScreenshotOverlayServer.Enabled = true;
        foreach (string format in new[] { "png", "jpg", "webp" })
        {
            ProjectSettings.SetSetting("display/screenshots/format", format);
            string path = ScreenshotServer.TakeScreenshot();
            ExpectEqual(path.GetExtension(), format, $"REQ-19: the file is a .{format}");
            Expect(HasBox(Image.LoadFromFile(path)), $"REQ-19: the .{format} has the box");
        }
        ProjectSettings.SetSetting("display/screenshots/format", "png");
        SubViewport viewport = await AddViewport(new Vector2I(320, 240));
        Image viewportPicture = Image.LoadFromFile(ScreenshotServer.TakeScreenshot(viewport: viewport));
        ExpectEqual(viewportPicture.GetSize(), new Vector2I(320, 240), "REQ-19: the picture of a sub viewport");
        Expect(HasBox(viewportPicture), "REQ-19: the picture of a sub viewport has the box");
        viewport.QueueFree();
        if (OS.GetName() != "Windows")
        {
            GD.Print("  skipped, not Windows: REQ-19: screens, some platforms cannot capture them");
            return;
        }
        Image screen = ScreenshotServer.CaptureScreen(screen: 0);
        Image screenPicture = Image.LoadFromFile(ScreenshotServer.TakeScreenScreenshot(screen: 0));
        ExpectEqual(screenPicture.GetSize(), screen.GetSize(), "REQ-19: the picture of a whole screen");
        Expect(HasBox(screenPicture), "REQ-19: the picture of a whole screen has the box");
    }

    private async Task TestTinyPicture()
    {
        Reset();
        ScreenshotOverlayServer.Enabled = true;
        SubViewport viewport = await AddViewport(new Vector2I(64, 64));
        Image clean = ScreenshotServer.CaptureViewport(viewport: viewport);
        GD.Print("  expected warning: the picture is too small");
        string path = ScreenshotServer.TakeScreenshot(viewport: viewport);
        Expect(FileAccess.FileExists(path), "REQ-20: a tiny picture is saved anyway");
        ExpectEqual(GetChangedRect(clean, Image.LoadFromFile(path)), NoRect, "REQ-20: a tiny picture has no lines");
        viewport.QueueFree();
    }

    private async Task<SubViewport> AddViewport(Vector2I size)
    {
        var viewport = new SubViewport { Size = size, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        viewport.AddChild(new ColorRect { Color = PictureColor, Size = size });
        AddChild(viewport);
        await NextFrame();
        await NextFrame();
        return viewport;
    }

    private void TestSceneCoversPicture()
    {
        Reset();
        ScreenshotOverlayServer.Scene = Pack(new ColorRect { Color = Colors.Green });
        foreach (Vector2I size in new[] { PictureSize, new Vector2I(720, 1280), new Vector2I(1920, 1080), new Vector2I(320, 180) })
        {
            Image expected = MakePicture(size);
            expected.Fill(Colors.Green);
            ExpectEqual(GetChangedRect(expected, Draw(size)), NoRect, $"REQ-25, 29: the scene covers a picture of {size}");
        }
        ScreenshotOverlayServer.Scene = PackLabel("{project}");
        Image running = Draw();
        GetTree().Paused = true;
        Image paused = Draw();
        GetTree().Paused = false;
        Expect(GetChangedRect(MakePicture(PictureSize), running).HasArea(), "REQ-29: the scene is in the picture");
        ExpectEqual(GetChangedRect(running, paused), NoRect, "REQ-29: the same picture in a paused game");
    }

    private void TestSceneValues()
    {
        Reset();
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        ScreenshotOverlayServer.Scene = PackLabel("Forest, screenshot-overlays");
        Image expected = Draw();
        Expect(GetChangedRect(MakePicture(PictureSize), expected).HasArea(), "REQ-26: the scene is in the picture");
        ScreenshotOverlayServer.Scene = PackLabel("{Level}, {project}");
        ExpectEqual(GetChangedRect(expected, Draw()), NoRect, "REQ-26: placeholders without a script");
        ScreenshotOverlayServer.Scene = Pack(new ValueLabel());
        ExpectEqual(GetChangedRect(expected, Draw()), NoRect, "REQ-26: a script asks for the values");
        ScreenshotOverlayServer.LineSet(name: "Seed", value: 7);
        ScreenshotOverlayServer.Scene = PackLabel("Level: Forest\nSeed: 7");
        expected = Draw();
        ScreenshotOverlayServer.Scene = PackLabel("{lines}");
        ExpectEqual(GetChangedRect(expected, Draw()), NoRect, "REQ-26: {lines} are all lines of the game");
    }

    private async Task TestSceneInSavedPicture()
    {
        Reset();
        ScreenshotOverlayServer.Scene = Pack(new ColorRect { Color = Colors.Green });
        ScreenshotOverlayServer.Enabled = true;
        await NextFrame();
        Image clean = ScreenshotServer.CaptureViewport();
        string path = ScreenshotServer.TakeScreenshot();
        Expect(FileAccess.FileExists(path), "REQ-27: the call returns the path of the file");
        Image expected = MakePicture(clean.GetSize());
        expected.Fill(Colors.Green);
        ExpectEqual(GetChangedRect(expected, Image.LoadFromFile(path)), NoRect, "REQ-27: the file is complete, with the scene");
        ExpectEqual(GetChangedRect(clean, ScreenshotServer.CaptureViewport()), NoRect, "REQ-8: the scene is not on the screen");
        await NextFrame();
        ExpectEqual(GetChangedRect(clean, ScreenshotServer.CaptureViewport()), NoRect, "REQ-8: nor in the next frame");
    }

    private void TestDeliveredBox()
    {
        Reset();
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        ScreenshotOverlayServer.LineSet(name: "Seed", value: 48151623);
        Image box = null;
        Image scene = null;
        long second = -1;
        while (second != (long)Time.GetUnixTimeFromSystem()) // Both pictures need the same time.
        {
            second = (long)Time.GetUnixTimeFromSystem();
            ScreenshotOverlayServer.Scene = null;
            box = Draw();
            ScreenshotOverlayServer.Scene = _overlayBox;
            scene = Draw();
        }
        Image clean = MakePicture(PictureSize);
        Rect2I corner = GetChangedRect(clean, box).Merge(GetChangedRect(clean, scene));
        Expect(corner.Area < clean.GetWidth() * clean.GetHeight() / 4, $"REQ-30: the delivered scene changes only the corner ({corner})");
        int different = 0;
        for (int y = corner.Position.Y; y < corner.End.Y; y++)
        {
            for (int x = corner.Position.X; x < corner.End.X; x++)
            {
                Color a = box.GetPixel(x, y);
                Color b = scene.GetPixel(x, y);
                if (Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))) > 0.05f)
                {
                    different++;
                }
            }
        }
        double percent = 100.0 * different / corner.Area;
        Expect(percent <= 2.0, $"REQ-30: the delivered scene looks like the box, at most 2 % different (got {percent:F2} %)");
    }

    // ---- REQ-23 and REQ-31: numbers for the guide, they never fail the run

    private static Image PrepareMeasurement()
    {
        Reset();
        ScreenshotOverlayServer.LineSet(name: "Level", value: "Forest");
        ScreenshotOverlayServer.LineSet(name: "Seed", value: 48151623);
        Image picture = new FastNoiseLite().GetImage(1920, 1080);
        picture.Convert(Image.Format.Rgba8);
        return picture;
    }

    /// <summary>The first scene of a game takes longer, so this runs before all other scenes.</summary>
    private void MeasureFirstScene()
    {
        Image picture = PrepareMeasurement();
        ScreenshotOverlayServer.Scene = _overlayBox;
        _firstSceneTime = GetMilliseconds(() => ScreenshotOverlayServer.DrawOverlay(image: picture));
    }

    private void Measure()
    {
        Image picture = PrepareMeasurement();
        GD.Print($"  Measured: 1920 x 1080, eight lines, median of 20, {OS.GetProcessorName()}, debug build: {OS.IsDebugBuild()}");
        GD.Print("  | Check | Expected | Measured |");
        PrintTime("Box (REQ-23)", 4.2, GetMedian(() => ScreenshotOverlayServer.DrawOverlay(image: picture)));
        if (_hasWindow)
        {
            ScreenshotOverlayServer.Scene = _overlayBox;
            PrintTime("Scene, the first one", 25.0, _firstSceneTime);
            PrintTime("Scene (REQ-31)", 5.5, GetMedian(() => ScreenshotOverlayServer.DrawOverlay(image: picture)));
        }
        else
        {
            GD.Print("  skipped, no window: Scene (REQ-31)");
        }
        PrintRow("Save as PNG (baseline, no limit)", 42.4, GetMedian(() => ScreenshotServer.SaveScreenshot(image: picture, path: Folder.PathJoin("measure.png"))));
    }

    private static double GetMilliseconds(Action action)
    {
        ulong start = Time.GetTicksUsec();
        action();
        return (Time.GetTicksUsec() - start) / 1000.0;
    }

    private static double GetMedian(Action action)
    {
        double[] times = Enumerable.Range(0, 20).Select(_ => GetMilliseconds(action)).Order().ToArray();
        return (times[9] + times[10]) / 2.0;
    }

    private void PrintTime(string check, double expected, double measured)
    {
        PrintRow(check, expected, measured);
        Expect(measured <= expected, $"{check}: at most {expected:F1} ms");
    }

    private static void PrintRow(string check, double expected, double measured)
    {
        GD.Print($"  | {check} | at most {expected:F1} ms | {measured:F1} ms |");
    }
}
