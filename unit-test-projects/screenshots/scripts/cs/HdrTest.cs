using System;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.Screenshots;

/// <summary>HDR 2D: a picture of ScreenshotServer has the colors of the screen, in the window and in a SubViewport (#1550). Same tests as scripts/gd/HdrTest.gd.
/// Needs a window, once per renderer:
/// godot --path unit-test-projects/screenshots --audio-driver Dummy --rendering-method forward_plus|mobile|gl_compatibility res://scenes/hdr_cs.tscn</summary>
public partial class HdrTest : FeatureTest
{
    private const string Folder = "user://screenshots-hdr-test";
    private const float Tolerance = 0.03f;
    private static readonly Color ScreenColor = new(0.5f, 0.25f, 0.75f);

    private SubViewport _view;
    private bool _hasLinearColors;

    protected override async Task RunTests()
    {
        string renderer = RenderingServer.GetCurrentRenderingMethod();
        GD.Print("renderer: ", renderer);
        _hasLinearColors = renderer != "gl_compatibility"; // There, the colors are those of the screen, also with HDR 2D.
        if (!Expect(DisplayServer.GetName() != "headless", "the test has a window"))
        {
            return;
        }
        ProjectSettings.SetSetting("display/screenshots/folder", Folder);
        AddChild(MakeColorRect());
        _view = new SubViewport { Size = new Vector2I(64, 64), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        _view.AddChild(MakeColorRect());
        AddChild(_view);

        // Each viewport counts for itself, so the two never have the same setting.
        foreach (bool isWindowHdr in new[] { false, true })
        {
            GetWindow().UseHdr2D = isWindowHdr;
            _view.UseHdr2D = !isWindowHdr;
            await WaitForPicture();
            TestPicture(GetWindow(), isWindowHdr, "window");
            TestPicture(_view, !isWindowHdr, "SubViewport");
        }

        // As a window with HDR output does it: the renderer uses HDR 2D, the property stays off.
        GetWindow().UseHdr2D = false;
        RenderingServer.ViewportSetUseHdr2D(GetWindow().GetViewportRid(), true);
        await WaitForPicture();
        TestPicture(GetWindow(), true, "window as with HDR output");
    }

    private void TestPicture(Viewport viewport, bool isHdr, string viewportName)
    {
        string label = $"{viewportName}, HDR 2D {(isHdr ? "on" : "off")}";
        Image raw = viewport.GetTexture().GetImage();
        Image image = ScreenshotServer.CaptureViewport(viewport);
        ExpectScreenColor(image, label + ": CaptureViewport");
        if (isHdr && _hasLinearColors)
        {
            Expect(GetCenter(raw).R < 0.3f, label + ": the picture of the viewport itself is dark");
        }
        else
        {
            Expect(image.GetData().AsSpan().SequenceEqual(raw.GetData()), label + ": the picture of the viewport is not changed");
        }
        foreach (string format in new[] { "png", "jpg", "webp" })
        {
            ProjectSettings.SetSetting("display/screenshots/format", format);
            string path = ScreenshotServer.TakeScreenshot(viewport);
            if (Expect(path.EndsWith("." + format), $"{label}: TakeScreenshot saves .{format}"))
            {
                ExpectScreenColor(Image.LoadFromFile(path), $"{label}: .{format}");
                DirAccess.RemoveAbsolute(path);
            }
        }
    }

    private void ExpectScreenColor(Image image, string message)
    {
        Color color = GetCenter(image);
        float difference = Mathf.Max(Mathf.Abs(color.R - ScreenColor.R), Mathf.Max(Mathf.Abs(color.G - ScreenColor.G), Mathf.Abs(color.B - ScreenColor.B)));
        Expect(difference < Tolerance, $"{message} has the color of the screen (expected {ScreenColor}, got {color})");
    }

    private static Color GetCenter(Image image) => image.GetPixelv(image.GetSize() / 2);

    private static ColorRect MakeColorRect()
    {
        var rect = new ColorRect { Color = ScreenColor };
        rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return rect;
    }

    private async Task WaitForPicture()
    {
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
    }
}
