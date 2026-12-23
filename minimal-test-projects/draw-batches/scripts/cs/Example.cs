using Godot;

namespace TruelyInteractive.DrawBatches;

/// <summary>
/// Minimal example of Draw Batches: the star map of the wiki guide, with a switch for the batch and the number of draw calls.
/// Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Control
{
    private Vector2[] _stars = new Vector2[500];
    private Vector2[] _dust = new Vector2[100];
    private Label _drawCalls;
    private CheckButton _useBatch;

    public override async void _Ready()
    {
        _drawCalls = GetNode<Label>(path: "%DrawCalls");
        _useBatch = GetNode<CheckButton>(path: "%UseBatch");
        // The same map at every start.
        GD.Seed(seed: 935);
        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = new Vector2(x: 20 + GD.Randf() * (Size.X - 90), y: 20 + GD.Randf() * (Size.Y - 50));
        }
        for (int i = 0; i < _dust.Length; i++)
        {
            _dust[i] = new Vector2(x: GD.Randf() * Size.X, y: GD.Randf() * Size.Y);
        }
        _useBatch.Toggled += _ => QueueRedraw();
        // With a window the map stays open to try the switch.
        if (DisplayServer.GetName() == "headless")
        {
            await ToSignal(source: this, signal: CanvasItem.SignalName.Draw);
            GD.Print("Stars drawn without a batch: ", _stars.Length);
            // The signal comes while the node still draws: a redraw counts only from the next frame on.
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
            _useBatch.ButtonPressed = true;
            await ToSignal(source: this, signal: CanvasItem.SignalName.Draw);
            GD.Print("Stars drawn with a batch: ", _stars.Length);
            GetTree().Quit();
        }
    }

    public override void _Process(double delta)
    {
        // 1. Look at the draw calls: the same number as "Total Draw Calls" in the tab Monitors
        _drawCalls.Text = $"Draw calls: {Performance.GetMonitor(monitor: Performance.Monitor.RenderTotalDrawCallsInFrame)}";
    }

    public override void _Draw()
    {
        // Only filled rectangles: Godot joins them already, also without a batch
        foreach (Vector2 place in _dust)
        {
            DrawRect(rect: new Rect2(position: place, size: new Vector2(x: 2, y: 2)), color: new Color(r: 1, g: 1, b: 1, a: 0.3f));
        }
        // 2. Put the shapes into a batch
        if (_useBatch.ButtonPressed)
        {
            DrawBatchStart();
        }
        foreach (Vector2 star in _stars)
        {
            DrawCircle(position: star, radius: 6.0f, color: Colors.Gold);
            // 4. Give every ring a width
            DrawCircle(position: star, radius: 9.0f, color: Colors.White, filled: false, width: 2.0f);
            DrawRect(rect: new Rect2(position: star + new Vector2(x: -10, y: 12), size: new Vector2(x: 20, y: 4)), color: Colors.LimeGreen);
        }
        if (_useBatch.ButtonPressed)
        {
            DrawBatchEnd();
        }
        // 3. Draw text after the shapes
        for (int i = 0; i < _stars.Length; i++)
        {
            DrawString(font: ThemeDB.FallbackFont, pos: _stars[i] + new Vector2(x: 12, y: 5), text: $"Star {i}", fontSize: 10);
        }
    }
}
