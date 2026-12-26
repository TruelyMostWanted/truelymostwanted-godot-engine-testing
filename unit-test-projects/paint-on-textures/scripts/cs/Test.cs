using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.PaintOnTextures;

/// <summary>Full API test of Paint On Textures. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private static readonly Color Red = new(1, 0, 0);
    private static readonly Color Blue = new(0, 0, 1);
    private static readonly Color Green = new(0, 1, 0);

    private readonly List<PaintStep> _steps = new();

    protected override async Task RunTests()
    {
        TestBrush();
        TestLayer();
        TestPicture();
        TestTexture();
        TestSaveAndLoad();
        TestPng();
        TestWrongInput();
        await TestCanvas();
        await TestEditor();
        TestParts();
    }

    private void TestBrush()
    {
        var brush = new PaintBrush();
        ExpectEqual((brush.Size, brush.Hardness, brush.Opacity, brush.Spacing), (8, 1.0f, 1.0f, 0.25f), "defaults of a brush");
        ExpectEqual(brush.Tip, null, "a new brush is round");
        brush.Size = 12;
        brush.Hardness = 0.5f;
        brush.Opacity = 0.75f;
        brush.Spacing = 0.5f;
        ExpectEqual((brush.Size, brush.Hardness, brush.Opacity, brush.Spacing), (12, 0.5f, 0.75f, 0.5f), "a brush keeps its values");
    }

    /// <summary>No control and no display: this is what a server without graphics can do.</summary>
    private void TestLayer()
    {
        PaintLayer layer = PaintPicture.Create(new Vector2I(32, 32)).GetLayer(0);
        var regions = new List<Rect2I>();
        layer.RegionChanged += region => regions.Add(region);
        var brush = new PaintBrush();
        brush.Size = 4;
        Vector2[] line = { new(4, 16), new(28, 16) };
        layer.FillRectangle(new Rect2I(0, 0, 32, 32), Blue);
        ExpectEqual((regions.Count, regions[0]), (1, new Rect2I(0, 0, 32, 32)), "region_changed names the changed part");
        layer.DrawStroke(line, Red, brush);
        ExpectEqual(layer.Image.GetPixel(16, 16), Red, "draw_stroke");
        layer.EraseStroke(line, brush);
        ExpectEqual(layer.Image.GetPixel(16, 16).A, 0.0f, "erase_stroke");
        layer.FillRectangle(new Rect2I(0, 0, 32, 32), Blue);
        layer.DrawRectangle(new Rect2I(4, 4, 24, 24), Red, brush);
        ExpectEqual((layer.Image.GetPixel(4, 16), layer.Image.GetPixel(16, 16)), (Red, Blue), "draw_rectangle paints only the edge");
        layer.FillArea(new Vector2I(16, 16), Green);
        ExpectEqual((layer.Image.GetPixel(16, 16), layer.Image.GetPixel(0, 0)), (Green, Blue), "fill_area stops at the edge");
        layer.FillRectangle(new Rect2I(0, 0, 32, 32), Blue);
        layer.DrawEllipse(new Rect2I(4, 4, 24, 24), Red, brush);
        ExpectEqual((layer.Image.GetPixel(4, 16), layer.Image.GetPixel(16, 16)), (Red, Blue), "draw_ellipse paints only the edge");
        layer.FillEllipse(new Rect2I(4, 4, 24, 24), Red);
        ExpectEqual((layer.Image.GetPixel(16, 16), layer.Image.GetPixel(4, 4)), (Red, Blue), "fill_ellipse leaves the corners");
    }

    private void TestPicture()
    {
        PaintPicture picture = PaintPicture.Create(new Vector2I(8, 8), Blue);
        int layerChanges = 0;
        int regionChanges = 0;
        picture.LayersChanged += () => layerChanges++;
        picture.RegionChanged += _ => regionChanges++;
        ExpectEqual(picture.GetSize(), new Vector2I(8, 8), "size of a picture");
        PaintLayer top = picture.AddLayer();
        top.FillRectangle(new Rect2I(0, 0, 8, 8), Red);
        ExpectEqual((layerChanges, regionChanges), (1, 1), "layers_changed and region_changed");
        ExpectEqual(picture.GetImage().GetPixel(4, 4), Red, "the highest layer covers the others");
        top.Visible = false;
        ExpectEqual(picture.GetImage().GetPixel(4, 4), Blue, "a hidden layer is not in the flat image");
        top.Visible = true;
        picture.MoveLayer(1, 0);
        ExpectEqual(picture.GetLayer(0), top, "move_layer");
        picture.MergeLayerDown(1);
        ExpectEqual((picture.GetLayerCount(), picture.GetLayer(0).Image.GetPixel(4, 4)), (1, Blue), "merge_layer_down");
        picture.AddLayer();
        picture.AddLayer();
        picture.RemoveLayer(2);
        ExpectEqual(picture.GetLayerCount(), 2, "remove_layer");
        picture.MergeAllLayers();
        ExpectEqual(picture.GetLayerCount(), 1, "merge_all_layers");
        ExpectEqual((PaintPicture.MaxSize, PaintPicture.MaxLayers), (4096L, 16L), "limits of a picture");
    }

    private void TestTexture()
    {
        var texture = new DrawableTexture2D();
        texture.Picture = PaintPicture.Create(new Vector2I(16, 8), Blue);
        ExpectEqual(texture.GetSize(), new Vector2(16, 8), "the texture has the size of its picture");
        ExpectEqual(texture.GetFormat(), Image.Format.Rgba8, "a painted texture is RGBA8");
        texture.Picture = null;
        ExpectEqual(texture.Picture, null, "a picture can be taken away");
    }

    private void TestSaveAndLoad()
    {
        var texture = new DrawableTexture2D();
        texture.Picture = PaintPicture.Create(new Vector2I(8, 8), Blue);
        texture.Picture.GetLayer(0).ResourceName = "Shield";
        PaintLayer star = texture.Picture.AddLayer();
        star.FillRectangle(new Rect2I(0, 0, 4, 8), Red);
        star.Opacity = 0.5f;
        foreach (string path in new[] { "user://painted_cs.tres", "user://painted_cs.res" })
        {
            ExpectEqual(ResourceSaver.Save(texture, path), Error.Ok, $"save {path}");
            var loaded = ResourceLoader.Load<DrawableTexture2D>(path, "", ResourceLoader.CacheMode.Ignore);
            ExpectEqual(loaded.Picture.GetLayerCount(), 2, $"loaded layers of {path}");
            ExpectEqual(loaded.Picture.GetLayer(0).ResourceName, "Shield", "loaded name of a layer");
            ExpectEqual(loaded.Picture.GetLayer(1).Opacity, 0.5f, "loaded opacity of a layer");
            Expect(HasSamePixels(loaded.Picture, texture.Picture), $"loaded pixels of {path}");
            DirAccess.RemoveAbsolute(path);
        }
        var copy = (PaintPicture)texture.Picture.Duplicate(true);
        copy.GetLayer(0).FillRectangle(new Rect2I(0, 0, 8, 8), Red);
        ExpectEqual(texture.Picture.GetLayer(0).Image.GetPixel(4, 4), Blue, "duplicate(true) has its own pixels");
    }

    private void TestPng()
    {
        PaintPicture picture = PaintPicture.Create(new Vector2I(8, 8), Blue);
        picture.GetLayer(0).FillRectangle(new Rect2I(0, 0, 4, 8), Red);
        ExpectEqual(picture.GetImage().SavePng("user://painted_cs.png"), Error.Ok, "save as PNG");
        PaintPicture loaded = PaintPicture.CreateFromImage(Image.LoadFromFile("user://painted_cs.png"));
        Expect(HasSamePixels(loaded, picture), "a PNG makes the same picture again");
        DirAccess.RemoveAbsolute("user://painted_cs.png");
    }

    private void TestWrongInput()
    {
        PaintPicture picture = PaintPicture.Create(new Vector2I(8, 8), Blue);
        var brush = new PaintBrush();
        var floatTexture = new DrawableTexture2D();
        floatTexture.SetFormat(DrawableTexture2D.DrawableFormat.Rgbah);
        var editor = new PaintEditor();
        Engine.PrintErrorMessages = false;
        ExpectEqual(PaintPicture.Create(new Vector2I(0, 8)), null, "a side of 0 gives null");
        ExpectEqual(PaintPicture.Create(new Vector2I(4097, 8)), null, "a side of 4097 gives null");
        ExpectEqual(PaintPicture.CreateFromImage(null), null, "no image gives null");
        picture.RemoveLayer(0);
        picture.RemoveLayer(5);
        picture.MoveLayer(0, 3);
        ExpectEqual(picture.GetLayerCount(), 1, "the last layer cannot be removed");
        brush.Size = 0;
        ExpectEqual(brush.Size, 8, "a brush of 0 px is refused");
        floatTexture.Picture = picture;
        ExpectEqual(floatTexture.Picture, null, "a float texture takes no picture");
        editor.UndoMemoryLimit = -1;
        ExpectEqual(editor.UndoMemoryLimit, 67108864, "a negative memory limit is refused");
        editor.GetPaintCanvas().ActiveLayer = 3;
        ExpectEqual(editor.GetPaintCanvas().ActiveLayer, 0, "a missing layer cannot be chosen");
        Engine.PrintErrorMessages = true;
        editor.Free();
    }

    private async Task TestCanvas()
    {
        var canvas = new PaintCanvas();
        canvas.Size = new Vector2(160, 160);
        AddChild(canvas);
        canvas.Picture = PaintPicture.Create(new Vector2I(16, 16), Blue);
        canvas.Color = Red;
        _steps.Clear();
        canvas.StepFinished += step => _steps.Add(step);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var position = new Vector2(85, 85);
        ExpectEqual(canvas.GetPicturePosition(position), new Vector2I(8, 8), "get_picture_position");

        canvas.Tool = PaintCanvas.ToolEnum.Fill;
        Press(position, true);
        Press(position, false);
        if (!ExpectEqual(_steps.Count, 1, "a fill is one step"))
        {
            return;
        }
        ExpectEqual(canvas.Picture.GetImage().GetPixel(8, 8), Red, "the fill is in the picture");
        Expect(_steps[0].GetActionName() != "", "a step has a name");
        Expect(_steps[0].GetMemoryUsage() > 0, "a step knows its memory");
        _steps[0].Revert();
        ExpectEqual(canvas.Picture.GetImage().GetPixel(8, 8), Blue, "revert");
        _steps[0].Apply();
        ExpectEqual(canvas.Picture.GetImage().GetPixel(8, 8), Red, "apply");

        // The undo code of the guide. A Callable from a delegate would print an error for each step.
        var undoRedo = new UndoRedo();
        undoRedo.CreateAction(name: _steps[0].GetActionName());
        undoRedo.AddDoMethod(callable: new Callable(target: _steps[0], method: PaintStep.MethodName.Apply));
        undoRedo.AddUndoMethod(callable: new Callable(target: _steps[0], method: PaintStep.MethodName.Revert));
        undoRedo.CommitAction(execute: false);
        undoRedo.Undo();
        ExpectEqual(canvas.Picture.GetImage().GetPixel(8, 8), Blue, "undo with an own UndoRedo");
        undoRedo.Redo();
        ExpectEqual(canvas.Picture.GetImage().GetPixel(8, 8), Red, "redo with an own UndoRedo");
        undoRedo.Free();

        canvas.Tool = PaintCanvas.ToolEnum.Brush;
        canvas.Color = Green;
        Press(position, true);
        canvas.CancelStroke();
        Press(position, false);
        ExpectEqual((_steps.Count, canvas.Picture.GetImage().GetPixel(8, 8)), (1, Red), "a cancelled stroke is gone");
        canvas.Editable = false;
        Press(position, true);
        Press(position, false);
        ExpectEqual((_steps.Count, canvas.Picture.GetImage().GetPixel(8, 8)), (1, Red), "nobody paints on a canvas that is not editable");
        canvas.Zoom = 4.0f;
        ExpectEqual(canvas.Zoom, 4.0f, "zoom");
        canvas.ShowWholePicture();
        Expect(canvas.Zoom > 4.0f, "show_whole_picture");
        ExpectEqual((int)PaintCanvas.ToolEnum.Max, 7, "number of tools");
        canvas.Free();
    }

    private async Task TestEditor()
    {
        var editor = new PaintEditor();
        editor.Size = new Vector2(800, 400);
        AddChild(editor);
        editor.Picture = PaintPicture.Create(new Vector2I(16, 16), Blue);
        _steps.Clear();
        editor.StepFinished += step => _steps.Add(step);
        PaintCanvas canvas = editor.GetPaintCanvas();
        canvas.Tool = PaintCanvas.ToolEnum.Fill;
        canvas.Color = Red;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Press(canvas.GetGlobalRect().GetCenter(), true);
        Press(canvas.GetGlobalRect().GetCenter(), false);
        ExpectEqual(_steps.Count, 1, "the editor passes the step on");
        Expect(editor.GetUndoRedo().HasUndo(), "the step is in the history");
        editor.GetUndoRedo().Undo();
        ExpectEqual(editor.Picture.GetImage().GetPixel(8, 8), Blue, "undo");
        editor.GetUndoRedo().Redo();
        ExpectEqual((editor.Picture.GetImage().GetPixel(8, 8), _steps.Count), (Red, 1), "redo is no new step");
        editor.HistoryEnabled = false;
        Expect(!editor.GetUndoRedo().HasUndo(), "no history when it is switched off");
        editor.HistoryEnabled = true;
        editor.LayersVisible = false;
        Expect(!editor.LayersVisible, "layers_visible");
        editor.Free();
    }

    /// <summary>Every part works with a canvas alone.</summary>
    private void TestParts()
    {
        var canvas = new PaintCanvas();
        var toolbar = new PaintToolbar();
        var layers = new PaintLayerPanel();
        AddChild(canvas);
        AddChild(toolbar);
        AddChild(layers);
        int changes = 0;
        canvas.SettingsChanged += () => changes++;
        toolbar.Canvas = canvas;
        layers.Canvas = canvas;
        canvas.Picture = PaintPicture.Create(new Vector2I(16, 16));
        canvas.Tool = PaintCanvas.ToolEnum.Rectangle;
        canvas.ShapesFilled = true;
        canvas.FillTolerance = 0.5f;
        Expect(changes >= 4, "settings_changed");
        Expect(toolbar.Canvas == canvas && layers.Canvas == canvas, "toolbar and layers know the canvas");
        ExpectEqual((toolbar.GetThemeConstant("button_size"), layers.GetThemeConstant("row_height")), (34, 40), "sizes of the theme");
        Expect(layers.HasSignal(PaintLayerPanel.SignalName.StepFinished), "the list of layers reports steps");
        canvas.Free();
        Expect(toolbar.Canvas == null && layers.Canvas == null, "a freed canvas is null");
        toolbar.Free();
        layers.Free();
    }

    private static bool HasSamePixels(PaintPicture first, PaintPicture second)
        => System.MemoryExtensions.SequenceEqual<byte>(first.GetImage().GetData(), second.GetImage().GetData());

    private void Press(Vector2 at, bool pressed)
    {
        var click = new InputEventMouseButton();
        click.ButtonIndex = MouseButton.Left;
        click.Pressed = pressed;
        click.Position = at;
        click.GlobalPosition = at;
        GetViewport().PushInput(click, true);
    }
}
