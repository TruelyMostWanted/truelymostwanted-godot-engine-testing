using Godot;

namespace TruelyInteractive.PaintOnTextures;

/// <summary>
/// Minimal example of Paint On Textures: a menu to paint a shield and a coloring book, the snippets of the wiki guide in order.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Paint-On-Textures
/// </summary>
public partial class Example : Control
{
    private readonly PaintBrush _brush = new();
    private readonly UndoRedo _undoRedo = new();
    private PaintEditor _editor;
    private PaintCanvas _canvas;
    private PanelContainer _menu;
    private Sprite2D _shield;

    public override async void _Ready()
    {
        _editor = GetNode<PaintEditor>(path: "%Editor");
        _canvas = GetNode<PaintCanvas>(path: "%Canvas");
        _menu = GetNode<PanelContainer>(path: "%Menu");

        // 1. Paint a texture in the editor: no code

        // 8. Work with layers
        var picture = PaintPicture.Create(size: new Vector2I(x: 512, y: 512), backgroundColor: Colors.SteelBlue);
        picture.GetLayer(index: 0).ResourceName = "Shield";
        PaintLayer scratches = picture.AddLayer();
        scratches.ResourceName = "Scratches";
        scratches.Opacity = 0.75f;
        GD.Print($"Layers: {picture.GetLayerCount()}");

        // 2. Show it anywhere
        var shieldTexture = new DrawableTexture2D();
        shieldTexture.Picture = picture;
        GetNode<Sprite2D>(path: "Shield").Texture = shieldTexture;
        GD.Print($"Size of the texture: {shieldTexture.GetSize()}");

        // 3. Let the player paint
        _menu.GetNode<Button>(path: "Box/Buttons/Cancel").Pressed += OnCancelPressed;
        _menu.GetNode<Button>(path: "Box/Buttons/Save").Pressed += OnSavePressed;
        Open(selected: GetNode<Sprite2D>(path: "Shield"));
        GD.Print($"The player paints on a copy: {_editor.Picture != picture}");
        OnSavePressed();
        GD.Print($"Saved: {FileAccess.FileExists(path: "user://shield.res")}");

        // 4. Build your own layout
        var dragon = GD.Load<Texture2D>(path: "res://paint-on-textures/resources/dragon.png");
        _canvas.Picture = PaintPicture.CreateFromImage(image: dragon.GetImage());
        _canvas.Tool = PaintCanvas.ToolEnum.Fill;
        _canvas.FillTolerance = 0.2f;
        GetNode<Button>(path: "ColoringBook/Side/Red").Pressed += OnRedPressed;
        OnRedPressed();

        // 5. Add undo to your own layout
        _canvas.StepFinished += OnCanvasStepFinished;
        GetNode<PaintLayerPanel>(path: "%Layers").StepFinished += OnCanvasStepFinished;
        GetNode<Button>(path: "ColoringBook/Side/Undo").Pressed += OnUndoPressed;
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame); // The containers place the canvas.
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        Click(at: _canvas.GetGlobalRect().GetCenter()); // As the player, on the belly of the dragon.
        GD.Print($"Step: {_undoRedo.GetCurrentActionName()}");
        GD.Print($"Belly: {_canvas.Picture.GetImage().GetPixel(x: 128, y: 150)}");
        OnUndoPressed();
        GD.Print($"Belly after undo: {_canvas.Picture.GetImage().GetPixel(x: 128, y: 150)}");

        // 6. Paint by script
        _brush.Size = 6;
        _brush.Hardness = 0.5f;
        Scratch(from: new Vector2(x: 100, y: 100), to: new Vector2(x: 300, y: 200));
        var scratched = (DrawableTexture2D)GetNode<Sprite2D>(path: "Shield").Texture;
        GD.Print($"Scratch: {scratched.Picture.GetLayer(index: 1).Image.GetPixel(x: 200, y: 150).A > 0.5f}");

        // 7. Use your own brush shape
        var grass = new PaintBrush();
        grass.Tip = GD.Load<Texture2D>(path: "res://paint-on-textures/resources/grass.png");
        grass.Size = 48;
        grass.Spacing = 0.8f;
        _editor.GetPaintCanvas().Brush = grass;
        GD.Print($"Own brush shape: {_editor.GetPaintCanvas().Brush.Tip.GetSize()}");

        // 9. Save and load the drawing
        ResourceSaver.Save(resource: _editor.Picture, path: "user://shield.res");
        _editor.Picture.GetImage().SavePng(path: "user://shield.png");
        if (ResourceLoader.Exists(path: "user://shield.res"))
        {
            var texture = new DrawableTexture2D();
            texture.Picture = GD.Load<PaintPicture>(path: "user://shield.res");
            GetNode<Sprite2D>(path: "Shield").Texture = texture;
        }
        var loaded = (DrawableTexture2D)GetNode<Sprite2D>(path: "Shield").Texture;
        GD.Print($"Loaded layers: {loaded.Picture.GetLayerCount()}");

        // 10. Make it fit for touch
        GetNode<PaintToolbar>(path: "%Toolbar").AddThemeConstantOverride(name: "button_size", constant: 44);
        GetNode<PaintLayerPanel>(path: "%Layers").AddThemeConstantOverride(name: "button_size", constant: 44);
        GetNode<PaintLayerPanel>(path: "%Layers").AddThemeConstantOverride(name: "row_height", constant: 48);

        DirAccess.RemoveAbsolute(path: "user://shield.res");
        DirAccess.RemoveAbsolute(path: "user://shield.png");
        GetTree().Quit();
    }

    // 3. Let the player paint
    public void Open(Sprite2D selected)
    {
        _shield = selected;
        var texture = (DrawableTexture2D)_shield.Texture;
        _editor.Picture = (PaintPicture)texture.Picture.Duplicate(deep: true);
        _menu.Show();
        _editor.GetPaintCanvas().GrabFocus();
    }

    private void OnCancelPressed()
    {
        _menu.Hide();
    }

    private void OnSavePressed()
    {
        var texture = new DrawableTexture2D();
        texture.Picture = _editor.Picture;
        _shield.Texture = texture;
        ResourceSaver.Save(resource: _editor.Picture, path: "user://shield.res");
        _menu.Hide();
    }

    // 4. Build your own layout
    private void OnRedPressed()
    {
        _canvas.Color = Colors.Red;
    }

    // 5. Add undo to your own layout
    private void OnCanvasStepFinished(PaintStep step)
    {
        _undoRedo.CreateAction(name: step.GetActionName());
        _undoRedo.AddDoMethod(callable: new Callable(target: step, method: PaintStep.MethodName.Apply));
        _undoRedo.AddUndoMethod(callable: new Callable(target: step, method: PaintStep.MethodName.Revert));
        _undoRedo.CommitAction(execute: false);
    }

    private void OnUndoPressed()
    {
        _undoRedo.Undo();
    }

    public override void _ExitTree()
    {
        _undoRedo.Free();
    }

    // 6. Paint by script
    public void Scratch(Vector2 from, Vector2 to)
    {
        var texture = (DrawableTexture2D)GetNode<Sprite2D>(path: "Shield").Texture;
        PaintLayer layer = texture.Picture.GetLayer(index: texture.Picture.GetLayerCount() - 1);
        layer.DrawStroke(points: new[] { from, to }, color: new Color(r: 0.1f, g: 0.1f, b: 0.1f, a: 0.8f), brush: _brush);
    }

    private void Click(Vector2 at)
    {
        foreach (bool pressed in new[] { true, false })
        {
            var click = new InputEventMouseButton();
            click.ButtonIndex = MouseButton.Left;
            click.Pressed = pressed;
            click.Position = at;
            click.GlobalPosition = at;
            GetViewport().PushInput(@event: click, inLocalCoords: true);
        }
    }
}
