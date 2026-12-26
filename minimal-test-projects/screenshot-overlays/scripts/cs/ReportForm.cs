using Godot;

namespace TruelyInteractive.ScreenshotOverlays;

/// <summary>7. Show the lines in a bug form. Same as scripts/gd/report_form.gd.</summary>
public partial class ReportForm : PanelContainer
{
    public void Open()
    {
        Image image = ScreenshotServer.CaptureViewport();
        if (image == null)
        {
            return;
        }
        ScreenshotOverlayServer.DrawOverlay(image: image);
        GetNode<TextureRect>(path: "Rows/Frame/Picture").Texture = ImageTexture.CreateFromImage(image: image);
        GetNode<Label>(path: "Rows/Info").Text = ScreenshotOverlayServer.MakeOverlayText();
        Show();
    }
}
