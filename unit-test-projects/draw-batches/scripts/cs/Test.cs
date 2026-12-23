using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.DrawBatches;

/// <summary>
/// Test of Draw Batches: the batch calls of CanvasItem and RenderingServer. Same tests as scripts/gd/Test.gd, without StarMap in C++.
/// A headless run draws nothing. It checks the wrong calls, then starts this scene in a window once per renderer for pictures and draw calls.
/// Some checks print an ERROR by design. The last check fails if there was one that no check expects.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Scene = "res://scenes/test_cs.tscn";
    private static readonly string[] Renderers = ["gl_compatibility", "mobile", "forward_plus"];
    private static readonly Vector2I Size = new(200, 200);
    private const string NoBatchInNode = "ERROR: There is no open batch. Call draw_batch_start() first.";
    private const string NoBatchInServer = "ERROR: There is no open batch. Call canvas_item_batch_start() first.";
    private const string OutsideOfDraw = "ERROR: Drawing is only allowed inside this node's `_draw()`*";
    private const string NoCanvasItem = "ERROR: Parameter \"canvas_item\" is null.";
    private const string InvalidPolygon = "ERROR: Invalid polygon data, triangulation failed.";
    /// <summary>The largest row of the engine in points (BATCH_MAX_POINTS), here in rectangles with 4 points each.</summary>
    private const int RectsInLargestRow = 1048576 / 4;
    /// <summary>The GPU may round a color that lies between two steps of 255 the other way. Nobody sees one step.</summary>
    private const int RoundingSteps = 1;

    /// <summary>Keeps the text of every error and warning.</summary>
    private partial class ErrorLog : Logger
    {
        private readonly List<string> _lines = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            string kind = errorType == (int)ErrorType.Warning ? "WARNING: " : "ERROR: ";
            lock (_lines)
            {
                _lines.Add(kind + (rationale == "" ? code : rationale));
            }
        }

        /// <summary>Removes the lines that match the pattern and returns them.</summary>
        public List<string> Take(string pattern)
        {
            lock (_lines)
            {
                var taken = _lines.Where(line => line.Match(pattern)).ToList();
                _lines.RemoveAll(line => line.Match(pattern));
                return taken;
            }
        }
    }

    private partial class Painter2D : Node2D
    {
        public Action<CanvasItem> Paint;

        public override void _Draw() => Paint(this);
    }

    private partial class PainterControl : Control
    {
        public Action<CanvasItem> Paint;

        public override void _Draw() => Paint(this);
    }

    /// <summary>What a node looks like and what it costs.</summary>
    private record Drawing(Image Image, int DrawCalls);

    private readonly bool _headless = DisplayServer.GetName() == "headless";
    private readonly ErrorLog _log = new();
    private int _errorsOnPurpose;
    private ImageTexture _texture;
    private QuadMesh _quad;
    private MultiMesh _multimesh;

    protected override async Task RunTests()
    {
        GD.Print($"  renderer: {RenderingServer.GetCurrentRenderingMethod()}");
        OS.AddLogger(_log);
        CreateResources();
        await TestWrongCalls();
        if (!_headless)
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            await TestDrawCalls();
            await TestSamePicture();
            await TestTransformAroundTheBatch();
            await TestEffectsOfTheNode();
            await TestParticles();
            await TestUse();
            await TestServer();
            await TestWrongValues();
            await TestLargestRow();
        }
        ExpectEqual(string.Join("\n", _log.Take("*")), "", "no other error or warning");
        OS.RemoveLogger(_log);
        GD.Print($"  errors on purpose: {_errorsOnPurpose}");
        if (_headless)
        {
            TestRenderers();
        }
    }

    private void CreateResources()
    {
        Image image = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        image.Fill(new Color(1, 1, 1, 0.6f));
        image.FillRect(new Rect2I(8, 8, 16, 16), Colors.Orange);
        _texture = ImageTexture.CreateFromImage(image);
        _quad = new QuadMesh { Size = new Vector2(40, 40) };
        _multimesh = new MultiMesh { Mesh = _quad, InstanceCount = 2 };
        _multimesh.SetInstanceTransform2D(0, new Transform2D(0, new Vector2(140, 60)));
        _multimesh.SetInstanceTransform2D(1, new Transform2D(0.5f, new Vector2(160, 90)));
    }

    // ---- Tools

    /// <summary>Draws a node in a viewport of its own, then frees both. <paramref name="setup"/> changes the node after it was added.</summary>
    private async Task<Drawing> DrawNode(CanvasItem node, Action<CanvasItem> setup = null, Vector2I? size = null)
    {
        var viewport = new SubViewport
        {
            Size = size ?? Size,
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);
        viewport.AddChild(node);
        setup?.Invoke(node);
        var drawing = new Drawing(null, 0);
        if (_headless)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        else
        {
            // The render info is there after two frames.
            for (int i = 0; i < 3; i++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            int drawCalls = RenderingServer.ViewportGetRenderInfo(viewport.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Canvas, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            drawing = new Drawing(viewport.GetTexture().GetImage(), drawCalls);
        }
        viewport.Free();
        return drawing;
    }

    private Task<Drawing> DrawShapes(Action<CanvasItem> paint, Action<CanvasItem> setup = null, Vector2I? size = null)
        => DrawNode(new Painter2D { Paint = paint }, setup, size);

    private static Action<CanvasItem> InBatch(Action<CanvasItem> paint) => item =>
    {
        item.DrawBatchStart();
        paint(item);
        item.DrawBatchEnd();
    };

    /// <summary>Draws the shapes without and with a batch: the picture is the same, and the batch needs exactly this number of draw calls.</summary>
    private async Task ExpectBatch(Action<CanvasItem> paint, int drawCalls, string message, Action<CanvasItem> setup = null)
    {
        Drawing plain = await DrawShapes(paint, setup);
        Drawing batched = await DrawShapes(InBatch(paint), setup);
        ExpectSame(batched, plain, message);
        ExpectEqual(batched.DrawCalls, drawCalls, $"{message}: draw calls");
    }

    private void ExpectSame(Drawing actual, Drawing expected, string message)
    {
        if (_headless)
        {
            return;
        }
        Expect(!expected.Image.IsInvisible(), $"{message}: something is drawn");
        ExpectEqual(DescribeDifference(actual.Image, expected.Image), "no difference", $"{message}: same picture");
    }

    private static string DescribeDifference(Image actual, Image expected)
    {
        if (actual.GetData().AsSpan().SequenceEqual(expected.GetData()))
        {
            return "no difference";
        }
        // HDR 2D pictures are linear.
        bool isLinear = expected.GetFormat() != Image.Format.Rgba8;
        int pixels = 0;
        int largest = 0;
        for (int y = 0; y < expected.GetHeight(); y++)
        {
            for (int x = 0; x < expected.GetWidth(); x++)
            {
                Color a = actual.GetPixel(x, y);
                Color b = expected.GetPixel(x, y);
                if (a == b)
                {
                    continue;
                }
                if (isLinear)
                {
                    a = a.LinearToSrgb();
                    b = b.LinearToSrgb();
                }
                float difference = Mathf.Max(Mathf.Max(Mathf.Abs(a.R - b.R), Mathf.Abs(a.G - b.G)), Mathf.Max(Mathf.Abs(a.B - b.B), Mathf.Abs(a.A - b.A)));
                int steps = Mathf.RoundToInt(difference * 255.0f);
                if (steps > RoundingSteps)
                {
                    pixels++;
                    largest = Math.Max(largest, steps);
                }
            }
        }
        return pixels == 0 ? "no difference" : $"{pixels} pixels differ, by up to {largest} of 255 steps";
    }

    private void ExpectErrors(string pattern, int count, string message)
    {
        _errorsOnPurpose += count;
        ExpectEqual(_log.Take(pattern).Count, count, message);
    }

    // ---- Shapes

    private static void PaintCircles(CanvasItem item)
    {
        for (int i = 0; i < 2000; i++)
        {
            item.DrawCircle(new Vector2(i % 50, i / 50) * new Vector2(4, 5) + new Vector2(2, 2), 1.8f, Color.FromHsv(i / 2000.0f, 1, 1));
        }
    }

    /// <summary>Every shape that joins, see-through and on top of each other.</summary>
    private static void PaintMixed(CanvasItem item)
    {
        Vector2[] triangle = [new(20.3f, 180.3f), new(100.3f, 90.3f), new(180.3f, 170.3f)];
        Vector2[] corners = [new(100.3f, 20.3f), new(170.3f, 60.3f), new(130.3f, 140.3f), new(80.3f, 100.3f)];
        Vector2[] path = [new(10.3f, 100.3f), new(60.3f, 150.3f), new(120.3f, 80.3f), new(190.3f, 130.3f)];
        item.DrawRect(new Rect2(10.3f, 10.3f, 90, 60), new Color(1, 0, 0, 0.4f));
        item.DrawCircle(new Vector2(90.3f, 60.3f), 40.0f, new Color(0, 1, 0, 0.4f));
        item.DrawRect(new Rect2(30.3f, 30.3f, 120, 90), new Color(0, 0, 1, 0.4f), false, 6.0f);
        item.DrawCircle(new Vector2(110.3f, 110.3f), 45.0f, new Color(1, 1, 0, 0.4f), false, 8.0f);
        item.DrawArc(new Vector2(60.3f, 130.3f), 40.0f, 0.5f, 4.0f, 24, new Color(1, 0, 1, 0.4f), 10.0f);
        item.DrawEllipse(new Vector2(140.3f, 50.3f), 40.0f, 20.0f, new Color(0, 1, 1, 0.4f));
        item.DrawEllipse(new Vector2(140.3f, 50.3f), 50.0f, 30.0f, new Color(1, 1, 1, 0.4f), false, 3.0f);
        item.DrawEllipseArc(new Vector2(70.3f, 60.3f), 60.0f, 30.0f, 0.0f, 3.0f, 24, new Color(1, 0.6f, 0, 0.4f), 5.0f);
        item.DrawColoredPolygon(triangle, new Color(0.2f, 0.8f, 0.4f, 0.4f));
        item.DrawPolygon(corners, [new Color(1, 0, 0, 0.4f), new Color(0, 1, 0, 0.4f), new Color(0, 0, 1, 0.4f), new Color(1, 1, 0, 0.4f)]);
        item.DrawPrimitive(triangle, [new Color(1, 0, 0, 0.4f), new Color(0, 1, 0, 0.4f), new Color(0, 0, 1, 0.4f)], []);
        item.DrawLine(new Vector2(5.3f, 190.3f), new Vector2(195.3f, 20.3f), new Color(1, 1, 1, 0.4f), 5.0f);
        item.DrawDashedLine(new Vector2(5.3f, 20.3f), new Vector2(195.3f, 190.3f), new Color(1, 0.2f, 0.6f, 0.4f), 4.0f, 12.0f);
        item.DrawPolyline(path, new Color(0.4f, 0.4f, 1, 0.4f), 7.0f);
        item.DrawMultiline(path, new Color(1, 1, 0.4f, 0.4f), 3.0f);
    }

    private static void PaintSmoothEdges(CanvasItem item)
    {
        item.DrawRect(new Rect2(10.3f, 10.3f, 90, 60), new Color(1, 0, 0, 0.4f), true, -1.0f, true);
        item.DrawRect(new Rect2(30.3f, 30.3f, 120, 90), new Color(0, 0, 1, 0.4f), false, 6.0f, true);
        item.DrawCircle(new Vector2(90.3f, 60.3f), 40.0f, new Color(0, 1, 0, 0.4f), true, -1.0f, true);
        item.DrawCircle(new Vector2(110.3f, 110.3f), 45.0f, new Color(1, 1, 0, 0.4f), false, 8.0f, true);
        item.DrawArc(new Vector2(60.3f, 130.3f), 40.0f, 0.5f, 4.0f, 24, new Color(1, 0, 1, 0.4f), 10.0f, true);
        item.DrawLine(new Vector2(5.3f, 190.3f), new Vector2(195.3f, 20.3f), new Color(1, 1, 1, 0.4f), 5.0f, true);
        item.DrawPolyline([new(10.3f, 100.3f), new(60.3f, 150.3f), new(120.3f, 80.3f)], new Color(0.4f, 0.4f, 1, 0.4f), 7.0f, true);
    }

    private static void PaintThinLines(CanvasItem item)
    {
        item.DrawLine(new Vector2(5.3f, 190.3f), new Vector2(195.3f, 20.3f), Colors.Red);
        item.DrawRect(new Rect2(30.3f, 30.3f, 120, 90), Colors.Green, false);
        item.DrawCircle(new Vector2(110.3f, 110.3f), 45.0f, Colors.Yellow, false);
        item.DrawArc(new Vector2(60.3f, 130.3f), 40.0f, 0.5f, 4.0f, 24, Colors.Magenta);
        item.DrawPolyline([new(10.3f, 100.3f), new(60.3f, 150.3f), new(120.3f, 80.3f)], Colors.Cyan);
        item.DrawMultiline([new(20.3f, 10.3f), new(180.3f, 15.3f), new(20.3f, 180.3f), new(180.3f, 185.3f)], Colors.White);
    }

    private static void PaintThinLinesBetween(CanvasItem item)
    {
        item.DrawCircle(new Vector2(60.3f, 60.3f), 40.0f, Colors.Red);
        item.DrawLine(new Vector2(5.3f, 190.3f), new Vector2(195.3f, 20.3f), Colors.White);
        item.DrawLine(new Vector2(5.3f, 20.3f), new Vector2(195.3f, 190.3f), Colors.White);
        item.DrawCircle(new Vector2(120.3f, 120.3f), 40.0f, Colors.Blue);
    }

    private static void PaintStyleBoxes(CanvasItem item)
    {
        var flat = new StyleBoxFlat
        {
            BgColor = new Color(0.2f, 0.4f, 0.8f, 0.6f),
            BorderColor = new Color(1, 0.8f, 0.2f, 0.6f),
            ShadowColor = new Color(0, 0, 0, 0.4f),
            ShadowSize = 8,
        };
        flat.SetBorderWidthAll(4);
        flat.SetCornerRadiusAll(12);
        var line = new StyleBoxLine { Color = new Color(1, 0, 0, 0.6f), Thickness = 6 };
        item.DrawStyleBox(flat, new Rect2(20, 20, 100, 60));
        item.DrawStyleBox(line, new Rect2(30, 90, 140, 10));
        item.DrawStyleBox(flat, new Rect2(60, 60, 120, 100));
    }

    /// <summary>Text, a texture and meshes, each between two circles.</summary>
    private void PaintOthersBetween(CanvasItem item)
    {
        item.DrawCircle(new Vector2(40.3f, 40.3f), 30.0f, Colors.Red);
        item.DrawString(ThemeDB.FallbackFont, new Vector2(20, 50), "Star");
        item.DrawCircle(new Vector2(60.3f, 60.3f), 20.0f, new Color(0, 1, 0, 0.4f));
        item.DrawTexture(_texture, new Vector2(60, 60));
        item.DrawCircle(new Vector2(90.3f, 90.3f), 20.0f, new Color(0, 0, 1, 0.4f));
        item.DrawMesh(_quad, _texture, new Transform2D(0.3f, new Vector2(100, 110)));
        item.DrawCircle(new Vector2(120.3f, 120.3f), 20.0f, new Color(1, 1, 0, 0.4f));
        item.DrawMultimesh(_multimesh, _texture);
        item.DrawCircle(new Vector2(150.3f, 80.3f), 20.0f, new Color(1, 0, 1, 0.4f));
    }

    private static void PaintMoved(CanvasItem item)
    {
        for (int i = 0; i < 12; i++)
        {
            item.DrawSetTransform(new Vector2(20 + i * 14, 60), i * 0.3f, new Vector2(1.0f, 0.5f));
            item.DrawCircle(Vector2.Zero, 16.0f, Color.FromHsv(i / 12.0f, 1, 1, 0.4f));
            item.DrawRect(new Rect2(-8, -8, 16, 16), Color.FromHsv(i / 12.0f, 0.5f, 1, 0.4f), false, 3.0f);
        }
        item.DrawSetTransformMatrix(new Transform2D(new Vector2(1, 0.4f), new Vector2(-0.3f, 1.2f), new Vector2(100, 110)));
        item.DrawRect(new Rect2(0, 0, 50, 40), new Color(1, 1, 1, 0.4f));
        item.DrawSetTransform(Vector2.Zero);
        item.DrawCircle(new Vector2(40.3f, 150.3f), 20.0f, Colors.Gold);
    }

    /// <summary>The first slice is hidden and moves its shape. This must not move the shapes after it.</summary>
    private static void PaintAnimation(CanvasItem item)
    {
        item.DrawCircle(new Vector2(40.3f, 40.3f), 20.0f, Colors.Red);
        item.DrawAnimationSlice(100000, 99999, 100000);
        item.DrawSetTransform(new Vector2(50, 0));
        item.DrawCircle(new Vector2(40.3f, 80.3f), 20.0f, Colors.Green);
        item.DrawAnimationSlice(100000, 0, 99999);
        item.DrawCircle(new Vector2(40.3f, 120.3f), 20.0f, Colors.Blue);
        item.DrawEndAnimation();
        item.DrawCircle(new Vector2(40.3f, 160.3f), 20.0f, Colors.White);
    }

    // ---- Tests

    private async Task TestDrawCalls()
    {
        Drawing plain = await DrawShapes(PaintCircles);
        ExpectEqual(plain.DrawCalls, 2000, "REQ-15: 2000 circles without a batch cost as many draw calls as before");
        await ExpectBatch(PaintCircles, 1, "REQ-1: 2000 circles");
        await ExpectBatch(PaintMixed, 1, "REQ-2, REQ-3: mixed see-through shapes");
        await ExpectBatch(PaintSmoothEdges, 1, "REQ-5: smooth edges");
        await ExpectBatch(PaintThinLines, 1, "REQ-6: thin lines");
        await ExpectBatch(PaintThinLinesBetween, 3, "REQ-6: thin lines between circles");
        await ExpectBatch(PaintStyleBoxes, 1, "REQ-8: style boxes");
    }

    private async Task TestSamePicture()
    {
        // 5 rows of shapes, and text, texture, mesh and multimesh between them.
        await ExpectBatch(PaintOthersBetween, 9, "REQ-7: text, texture and meshes between circles");
        await ExpectBatch(PaintMoved, 1, "REQ-4: moved, turned and scaled shapes");
        await ExpectBatch(PaintAnimation, 3, "REQ-3: animation slices");
    }

    private async Task TestTransformAroundTheBatch()
    {
        void Paint(CanvasItem item, bool useBatch)
        {
            item.DrawSetTransform(new Vector2(60, 40), 0.3f);
            if (useBatch)
            {
                item.DrawBatchStart();
            }
            item.DrawCircle(Vector2.Zero, 30.0f, Colors.Red);
            item.DrawSetTransform(new Vector2(120, 100), 0.6f);
            item.DrawCircle(Vector2.Zero, 30.0f, Colors.Green);
            if (useBatch)
            {
                item.DrawBatchEnd();
            }
            item.DrawRect(new Rect2(0, 0, 60, 30), Colors.Blue);
        }
        Drawing plain = await DrawShapes(item => Paint(item, false));
        Drawing batched = await DrawShapes(item => Paint(item, true));
        ExpectSame(batched, plain, "REQ-4: a transform from before the batch, and one that stays after it");

        // The first slice is hidden. The batch begins with the transform from before it.
        void PaintAfterSlice(CanvasItem item, bool useBatch)
        {
            item.DrawSetTransform(new Vector2(60, 40));
            item.DrawAnimationSlice(100000, 99999, 100000);
            item.DrawSetTransform(new Vector2(120, 100));
            item.DrawCircle(Vector2.Zero, 30.0f, Colors.Green);
            item.DrawAnimationSlice(100000, 0, 99999);
            if (useBatch)
            {
                item.DrawBatchStart();
            }
            item.DrawCircle(Vector2.Zero, 30.0f, Colors.Red);
            if (useBatch)
            {
                item.DrawBatchEnd();
            }
            item.DrawRect(new Rect2(0, 0, 60, 30), Colors.Blue);
        }
        plain = await DrawShapes(item => PaintAfterSlice(item, false));
        batched = await DrawShapes(item => PaintAfterSlice(item, true));
        ExpectSame(batched, plain, "REQ-3: a batch after a hidden animation slice with its own transform");
    }

    private async Task TestEffectsOfTheNode()
    {
        void TintWithHdr(CanvasItem painter)
        {
            Tint(painter);
            painter.GetViewport().UseHdr2D = true;
        }
        await ExpectBatch(PaintMixed, 1, "REQ-18: color of the node", Tint);
        await ExpectBatch(PaintMixed, 1, "REQ-3, REQ-18: color of the node with HDR 2D", TintWithHdr);
        await ExpectBatch(PaintSmoothEdges, 1, "REQ-3, REQ-18: smooth edges and color of the node with HDR 2D", TintWithHdr);
        await ExpectBatch(PaintMixed, 1, "REQ-18: material", painter =>
        {
            var shader = new Shader { Code = "shader_type canvas_item; void fragment() { COLOR.rgb = mix(COLOR.brg, vec3(UV, 0.0), 0.3); }" };
            painter.Material = new ShaderMaterial { Shader = shader };
        });
        await ExpectBatch(PaintMixed, 1, "REQ-18: light", painter =>
        {
            var light = new PointLight2D
            {
                Texture = _texture,
                TextureScale = 4.0f,
                Position = new Vector2(90, 90),
                Color = Colors.Orange,
            };
            painter.AddSibling(light);
        });
        await ExpectBatch(PaintMixed, 1, "REQ-18: clipping", painter =>
        {
            RenderingServer.CanvasItemSetCustomRect(painter.GetCanvasItem(), true, new Rect2(40, 40, 100, 80));
            RenderingServer.CanvasItemSetClip(painter.GetCanvasItem(), true);
        });
    }

    private static void Tint(CanvasItem painter)
    {
        painter.Modulate = new Color(0.6f, 0.8f, 1, 0.8f);
        painter.SelfModulate = new Color(1, 0.7f, 0.9f);
    }

    /// <summary>One particle that stands still, between two circles.</summary>
    private async Task TestParticles()
    {
        var material = new ParticleProcessMaterial { Gravity = Vector3.Zero };
        Rid particles = RenderingServer.ParticlesCreate();
        RenderingServer.ParticlesSetMode(particles, RenderingServer.ParticlesMode.Mode2D);
        RenderingServer.ParticlesSetDrawPasses(particles, 1);
        RenderingServer.ParticlesSetDrawPassMesh(particles, 0, _quad.GetRid());
        RenderingServer.ParticlesSetProcessMaterial(particles, material.GetRid());
        RenderingServer.ParticlesSetAmount(particles, 1);
        RenderingServer.ParticlesSetLifetime(particles, 1000);
        RenderingServer.ParticlesSetExplosivenessRatio(particles, 1);
        RenderingServer.ParticlesSetEmitting(particles, true);
        void Paint(CanvasItem item)
        {
            item.DrawCircle(new Vector2(80.3f, 80.3f), 30.0f, Colors.Red);
            item.DrawSetTransform(new Vector2(100, 100));
            RenderingServer.CanvasItemAddParticles(item.GetCanvasItem(), particles, _texture.GetRid());
            item.DrawSetTransform(Vector2.Zero);
            item.DrawCircle(new Vector2(120.3f, 120.3f), 20.0f, Colors.Blue);
        }
        // The first drawing starts the particle, some frames later it is there.
        bool isVisible = false;
        for (int i = 0; i < 20 && !isVisible; i++)
        {
            Drawing drawing = await DrawShapes(Paint);
            isVisible = drawing.Image.GetPixel(100, 100).ToRgba32() == Colors.Orange.ToRgba32();
        }
        Expect(isVisible, "REQ-7: the particle is visible");
        await ExpectBatch(Paint, 3, "REQ-7: particles between circles");
        RenderingServer.FreeRid(particles);
    }

    private async Task TestUse()
    {
        Drawing plain = await DrawShapes(PaintMixed);

        Drawing inControl = await DrawNode(new PainterControl { Paint = InBatch(PaintMixed) });
        ExpectSame(inControl, plain, "REQ-14: Control");
        ExpectEqual(inControl.DrawCalls, 1, "REQ-14: Control: draw calls");

        Drawing forgotten = await DrawShapes(item =>
        {
            item.DrawBatchStart();
            item.DrawBatchStart();
            PaintMixed(item);
        });
        ExpectSame(forgotten, plain, "REQ-9: forgotten ends");
        ExpectEqual(forgotten.DrawCalls, 1, "REQ-9: forgotten ends: draw calls");

        await ExpectBatch(InBatch(PaintMoved), 1, "REQ-10: a batch inside a batch");
        await ExpectBatch(item => item.DrawCircle(new Vector2(90, 90), 40.0f, Colors.Gold), 1, "REQ-23: one shape");

        Drawing empty = await DrawShapes(InBatch(_ => { }));
        Expect(empty.Image.IsInvisible(), "REQ-12, REQ-23: an empty batch draws nothing");
        ExpectEqual(empty.DrawCalls, 0, "REQ-12, REQ-23: an empty batch: draw calls");
    }

    /// <summary>Also runs headless, then only the errors are checked.</summary>
    private async Task TestWrongCalls()
    {
        Drawing plain = await DrawShapes(PaintMixed);
        Drawing tooMany = await DrawShapes(painter =>
        {
            InBatch(PaintMixed)(painter);
            painter.DrawBatchEnd();
        });
        ExpectErrors(NoBatchInNode, 1, "REQ-11: an end without a batch prints an error");
        ExpectSame(tooMany, plain, "REQ-11: an end without a batch");

        Drawing outside = await DrawShapes(PaintMixed, painter =>
        {
            painter.DrawBatchStart();
            painter.DrawBatchEnd();
        });
        ExpectErrors(OutsideOfDraw, 2, "REQ-11: calls outside of _Draw() print the error of every draw call");
        ExpectSame(outside, plain, "REQ-11: calls outside of _Draw()");

        Rid item = RenderingServer.CanvasItemCreate();
        RenderingServer.CanvasItemBatchEnd(item);
        ExpectErrors(NoBatchInServer, 1, "REQ-11, REQ-19: the server prints an error for an end without a batch");
        RenderingServer.CanvasItemBatchStart(new Rid());
        RenderingServer.CanvasItemBatchEnd(new Rid());
        ExpectErrors(NoCanvasItem, 2, "REQ-19: the server prints an error without a canvas item");
        RenderingServer.CanvasItemBatchStart(item);
        RenderingServer.CanvasItemClear(item);
        RenderingServer.CanvasItemBatchEnd(item);
        ExpectErrors(NoBatchInServer, 1, "REQ-19: CanvasItemClear() throws the open batch away");
        RenderingServer.CanvasItemBatchStart(item);
        RenderingServer.FreeRid(item);

        await DrawShapes(painter =>
        {
            painter.DrawBatchStart();
            RenderingServer.CanvasItemClear(painter.GetCanvasItem());
            painter.DrawCircle(new Vector2(60, 60), 30.0f, Colors.Red);
        });
        ExpectErrors("*", 0, "REQ-9: a forgotten end after CanvasItemClear() prints nothing");

        static void WrongPolygon(CanvasItem painter)
            => painter.DrawColoredPolygon([new Vector2(0, 0), new Vector2(80, 0), new Vector2(0, 80), new Vector2(float.NaN, 0)], Colors.White);
        await DrawShapes(WrongPolygon);
        ExpectErrors(InvalidPolygon, 1, "REQ-13: a polygon with NAN prints an error without a batch");
        await DrawShapes(InBatch(WrongPolygon));
        ExpectErrors(InvalidPolygon, 1, "REQ-13: a polygon with NAN prints the same error in a batch");
    }

    /// <summary>The shapes lie in canvas items of the server, the node only holds them.</summary>
    private async Task TestServer()
    {
        Rid[] items = [RenderingServer.CanvasItemCreate(), RenderingServer.CanvasItemCreate()];
        void Setup(CanvasItem node)
        {
            foreach (Rid item in items)
            {
                RenderingServer.CanvasItemSetParent(item, node.GetCanvasItem());
            }
        }
        void Paint()
        {
            for (int i = 0; i < 100; i++)
            {
                Vector2 place = new Vector2(i % 10, i / 10) * 20.0f;
                RenderingServer.CanvasItemAddCircle(items[0], place, 12.0f, new Color(1, 0, 0, 0.4f));
                RenderingServer.CanvasItemAddRect(items[1], new Rect2(place, new Vector2(9, 9)), new Color(0, 1, 0, 0.4f));
            }
        }

        Paint();
        Drawing plain = await DrawNode(new Node2D(), Setup);
        foreach (Rid item in items)
        {
            RenderingServer.CanvasItemClear(item);
            RenderingServer.CanvasItemBatchStart(item);
        }
        Paint();
        Drawing open = await DrawNode(new Node2D(), Setup);
        Expect(open.Image.IsInvisible(), "REQ-19: the shapes of an open batch are not visible yet");
        foreach (Rid item in items)
        {
            RenderingServer.CanvasItemBatchEnd(item);
        }
        Drawing batched = await DrawNode(new Node2D(), Setup);
        ExpectSame(batched, plain, "REQ-19: two canvas items of the server");
        ExpectEqual(batched.DrawCalls, 2, "REQ-19: each canvas item has its own batch: draw calls");
        foreach (Rid item in items)
        {
            RenderingServer.FreeRid(item);
        }
    }

    private async Task TestWrongValues()
    {
        await ExpectBatch(item =>
        {
            item.DrawRect(new Rect2(50, 50, 0, 0), Colors.Red);
            item.DrawRect(new Rect2(90, 90, -40, 30), Colors.Green);
            item.DrawCircle(new Vector2(50, 50), 0.0f, Colors.Blue);
            item.DrawCircle(new Vector2(140, 140), -30.0f, Colors.Yellow);
        }, 1, "REQ-23: size 0 and negative sizes");

        void Paint(CanvasItem item, float[] wrongValues)
        {
            item.DrawCircle(new Vector2(60, 60), 30.0f, Colors.Red);
            foreach (float value in wrongValues)
            {
                item.DrawCircle(new Vector2(value, 60), 30.0f, Colors.White);
                item.DrawCircle(new Vector2(60, 60), value, Colors.White);
                item.DrawRect(new Rect2(0, 0, value, 50), Colors.White);
                item.DrawLine(new Vector2(0, value), new Vector2(200, 200), Colors.White, 4.0f);
            }
            item.DrawCircle(new Vector2(120, 120), 30.0f, Colors.Blue);
        }
        void Wrong(CanvasItem item) => Paint(item, [float.NaN, float.PositiveInfinity, float.NegativeInfinity]);
        // Without a batch the GPU decides what a NAN looks like. So the expected picture has no such shape.
        Drawing plain = await DrawShapes(item => Paint(item, []));
        await DrawShapes(Wrong);
        List<string> messages = _log.Take("*");
        Drawing batched = await DrawShapes(InBatch(Wrong));
        Expect(_log.Take("*").SequenceEqual(messages), "REQ-23: NAN and infinite shapes: the same messages as without a batch");
        ExpectSame(batched, plain, "REQ-23: NAN and infinite shapes are left out");
        ExpectEqual(batched.DrawCalls, 1, "REQ-23: NAN and infinite shapes: draw calls");
    }

    private async Task TestLargestRow()
    {
        var size = new Vector2I(512, 513);
        foreach (int difference in new[] { -1, 0, 1 })
        {
            int count = RectsInLargestRow + difference;
            void Paint(CanvasItem item)
            {
                for (int i = 0; i < count; i++)
                {
                    item.DrawRect(new Rect2(i % 512, i / 512, 1, 1), i % 3 == 0 ? Colors.Red : Colors.Blue);
                }
            }
            Drawing plain = await DrawShapes(Paint, null, size);
            Drawing batched = await DrawShapes(InBatch(Paint), null, size);
            ExpectSame(batched, plain, $"REQ-23, REQ-24: {count} rectangles");
            ExpectEqual(batched.DrawCalls, difference > 0 ? 2 : 1, $"REQ-23, REQ-24: {count} rectangles: draw calls");
        }
    }

    private void TestRenderers()
    {
        bool noDisplay = OS.GetName() == "Linux" && !OS.HasEnvironment("DISPLAY") && !OS.HasEnvironment("WAYLAND_DISPLAY");
        if (noDisplay || !OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  pictures and draw calls in the three renderers (needs a desktop with a display)");
            return;
        }
        foreach (string renderer in Renderers)
        {
            string[] args = ["--rendering-method", renderer, "--audio-driver", "Dummy", "--path", ProjectSettings.GlobalizePath("res://"), Scene];
            var output = new Godot.Collections.Array();
            int code = OS.Execute(OS.GetExecutablePath(), args, output, true);
            string text = output[0].AsString();
            GD.Print(text);
            // An error before this line comes from the start of the engine, not from this test.
            int errors = text.Split("renderer: ", 2)[^1].Split("ERROR:").Length - 1;
            ExpectEqual(code, 0, $"all checks pass in a window with {renderer}");
            Expect(text.Contains("renderer: " + renderer), $"the window uses {renderer}");
            Expect(text.Contains($"errors on purpose: {errors}"), $"{renderer}: no other error in the console");
        }
    }
}
