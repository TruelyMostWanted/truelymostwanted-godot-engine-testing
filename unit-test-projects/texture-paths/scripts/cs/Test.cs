using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.TexturePaths;

/// <summary>
/// Full API test of Texture Paths (TexturePath2D, TexturePath3D): shape, following, colors, moving, pause, shader data, wrong numbers.
/// Same tests as scripts/gd/Test.gd. The picture itself is checked by the engine unit tests and the playtest.
/// REQ-17 (a live audio texture) needs AudioSpectrumTexture (#928) and is not checked here.
/// </summary>
public partial class Test : FeatureTest
{
    protected override async Task RunTests()
    {
        TestDefaults2D();
        TestDefaults3D();
        await TestBand2DFollowsThePath();
        await TestBand3DFollowsThePath();
        await TestBoxAndBandStayTogether();
        await TestSeveralBands();
        await TestColorAlongThePath();
        await TestAutoscrollAndPause();
        await TestSameSpeed();
        await TestShaderData();
        await TestClosedPath();
        TestWrongNumbers();
    }

    private Path2D MakePath2D(params Vector2[] points)
    {
        var path = new Path2D();
        path.Curve = new Curve2D();
        foreach (Vector2 point in points)
        {
            path.Curve.AddPoint(position: point);
        }
        AddChild(node: path);
        return path;
    }

    private Path3D MakePath3D(params Vector3[] points)
    {
        var path = new Path3D();
        path.Curve = new Curve3D();
        foreach (Vector3 point in points)
        {
            path.Curve.AddPoint(position: point);
        }
        AddChild(node: path);
        return path;
    }

    /// <summary>The mesh of a 3D band, as the renderer has it. Empty without a mesh.</summary>
    private static Godot.Collections.Array GetMeshArrays(TexturePath3D band)
    {
        if (RenderingServer.MeshGetSurfaceCount(mesh: band.GetBase()) == 0)
        {
            return new Godot.Collections.Array();
        }
        return RenderingServer.MeshSurfaceGetArrays(mesh: band.GetBase(), surface: 0);
    }

    private async Task WaitForDraw()
    {
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitSeconds(double seconds)
    {
        await ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);
    }

    private void TestDefaults2D()
    {
        var band = new TexturePath2D();
        Expect(band is Line2D, "TexturePath2D inherits Line2D");
        ExpectEqual(band.ScrollOffset, 0.0, "2D: ScrollOffset is 0 by default");
        ExpectEqual(band.Autoscroll, 0.0, "2D: Autoscroll is 0 by default");
        ExpectEqual(band.TextureMode, Line2D.LineTextureMode.Stretch, "2D: the texture lies once by default");
        ExpectEqual(band.DefaultColor, Colors.White, "2D: the texture keeps its colors by default");
        ExpectEqual(band.TextureRepeat, CanvasItem.TextureRepeatEnum.Enabled, "2D: the texture may repeat by default");
        band.ScrollOffset = 12.5;
        band.Autoscroll = -64.0;
        ExpectEqual(band.ScrollOffset, 12.5, "2D: ScrollOffset set");
        ExpectEqual(band.Autoscroll, -64.0, "2D: Autoscroll set");
        band.Free();
    }

    private void TestDefaults3D()
    {
        var band = new TexturePath3D();
        Expect(band is GeometryInstance3D, "TexturePath3D inherits GeometryInstance3D");
        ExpectEqual(band.Autoscroll, 0.0, "3D: Autoscroll is 0 by default");
        ExpectEqual(band.Color, Colors.White, "3D: Color is white by default");
        ExpectEqual(band.ColorGradient, null, "3D: no ColorGradient by default");
        ExpectEqual(band.Material, null, "3D: no own Material by default");
        ExpectEqual(band.MeshAlignment, LineBase3D.MeshAlignmentEnum.Local, "3D: flat by default");
        ExpectEqual(band.ScrollOffset, 0.0, "3D: ScrollOffset is 0 by default");
        Expect(band.Shaded, "3D: lit by default");
        ExpectEqual(band.Texture, null, "3D: no Texture by default");
        ExpectEqual(band.TileLength, 0.0f, "3D: TileLength is 0 by default");
        ExpectEqual(band.TilingMode, LineBase3D.TilingModeEnum.ModeStretch, "3D: the texture lies once by default");
        ExpectEqual(band.Width, 1.0f, "3D: Width is 1 by default");
        ExpectEqual(band.WidthCurve, null, "3D: no WidthCurve by default");

        var texture = new PlaceholderTexture2D();
        var material = new ShaderMaterial();
        var gradient = new Gradient();
        var widthCurve = new Curve();
        band.Autoscroll = -2.0;
        band.Color = Colors.Red;
        band.ColorGradient = gradient;
        band.Material = material;
        band.MeshAlignment = LineBase3D.MeshAlignmentEnum.Billboard;
        band.ScrollOffset = 1.5;
        band.Shaded = false;
        band.Texture = texture;
        band.TileLength = 0.5f;
        band.TilingMode = LineBase3D.TilingModeEnum.ModeTile;
        band.Width = 2.0f;
        band.WidthCurve = widthCurve;
        ExpectEqual(band.Autoscroll, -2.0, "3D: Autoscroll set");
        ExpectEqual(band.Color, Colors.Red, "3D: Color set");
        ExpectEqual(band.ColorGradient, gradient, "3D: ColorGradient set");
        ExpectEqual<Material>(band.Material, material, "3D: Material set");
        ExpectEqual(band.MeshAlignment, LineBase3D.MeshAlignmentEnum.Billboard, "3D: MeshAlignment set");
        ExpectEqual(band.ScrollOffset, 1.5, "3D: ScrollOffset set");
        Expect(!band.Shaded, "3D: Shaded set");
        ExpectEqual<Texture2D>(band.Texture, texture, "3D: Texture set");
        ExpectEqual(band.TileLength, 0.5f, "3D: TileLength set");
        ExpectEqual(band.TilingMode, LineBase3D.TilingModeEnum.ModeTile, "3D: TilingMode set");
        ExpectEqual(band.Width, 2.0f, "3D: Width set");
        ExpectEqual(band.WidthCurve, widthCurve, "3D: WidthCurve set");
        band.Free();
    }

    private async Task TestBand2DFollowsThePath() // REQ-1, REQ-2
    {
        Path2D path = MakePath2D(new Vector2(0, 0), new Vector2(100, 0));
        var band = new TexturePath2D();
        path.AddChild(node: band);
        await WaitForDraw();
        Expect(band.Points.SequenceEqual(path.Curve.GetBakedPoints()), "2D: the band has the points of the path");
        path.Curve.SetPointPosition(idx: 1, position: new Vector2(100, 50));
        await WaitForDraw();
        ExpectEqual(band.Points[^1], new Vector2(100, 50), "2D: the band follows a moved point");
        var other = new Curve2D();
        other.AddPoint(position: new Vector2(0, 0));
        other.AddPoint(position: new Vector2(0, 70));
        path.Curve = other;
        await WaitForDraw();
        ExpectEqual(band.Points[^1], new Vector2(0, 70), "2D: the band follows another curve");
        path.Free();
    }

    private async Task TestBand3DFollowsThePath() // REQ-1, REQ-2
    {
        Path3D path = MakePath3D(new Vector3(0, 0, 0), new Vector3(0, 0, -10));
        var band = new TexturePath3D();
        band.Width = 2.0f;
        path.AddChild(node: band);
        await WaitForDraw();
        Expect(band.GetAabb().Position.DistanceTo(new Vector3(-1, 0, -10)) < 0.001f, $"3D: the band lies flat along the path ({band.GetAabb()})");
        path.Curve.SetPointPosition(idx: 1, position: new Vector3(0, 0, -20));
        await WaitForDraw();
        Expect(Mathf.Abs(band.GetAabb().Size.Z - 20.0f) < 0.001f, "3D: the band follows a moved point");
        path.Curve = null;
        await WaitForDraw();
        Expect(GetMeshArrays(band).Count == 0, "3D: without a curve nothing is drawn");
        path.Free();
    }

    private async Task TestBoxAndBandStayTogether() // REQ-3
    {
        Path2D path = MakePath2D(new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 100));
        var band = new TexturePath2D();
        var box = new PathFollow2D();
        box.CubicInterp = false;
        path.AddChild(node: band);
        path.AddChild(node: box);
        path.Curve.SetPointPosition(idx: 1, position: new Vector2(150, 30));
        await WaitForDraw();
        Vector2[] points = band.Points;
        float largest = 0.0f;
        for (int step = 0; step <= 10; step++)
        {
            box.ProgressRatio = step / 10.0f;
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 point = Geometry2D.GetClosestPointToSegment(point: box.Position, s1: points[i - 1], s2: points[i]);
                nearest = Mathf.Min(nearest, point.DistanceTo(box.Position));
            }
            largest = Mathf.Max(largest, nearest);
        }
        Expect(largest < 0.01f, $"a box is always on the band, also after a change of the path ({largest})");
        path.Free();
    }

    private async Task TestSeveralBands() // REQ-4
    {
        Path3D path = MakePath3D(new Vector3(0, 0, 0), new Vector3(0, 0, -10));
        var rails = new TexturePath3D();
        var gravel = new TexturePath3D();
        rails.Position = new Vector3(0.0f, 0.03f, 0.0f);
        gravel.Width = 3.0f;
        path.AddChild(node: rails);
        path.AddChild(node: gravel);
        await WaitForDraw();
        Expect(GetMeshArrays(rails).Count > 0 && GetMeshArrays(gravel).Count > 0, "one path has two bands");
        Aabb railsBox = rails.GlobalTransform * rails.GetAabb();
        Aabb gravelBox = gravel.GlobalTransform * gravel.GetAabb();
        // The height is read from the corners: the box of a flat mesh is at least 0.00001 thick.
        Vector3[] railsCorners = GetMeshArrays(rails)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Vector3[] gravelCorners = GetMeshArrays(gravel)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Expect(Mathf.IsEqualApprox(railsBox.Size.Z, 10.0f) && railsCorners.All(corner => Mathf.IsEqualApprox((rails.GlobalTransform * corner).Y, 0.03f)), $"the picture of a band is moved up from the ground ({railsBox})");
        Expect(Mathf.IsEqualApprox(gravelBox.Size.Z, 10.0f) && gravelCorners.All(corner => Mathf.IsZeroApprox((gravel.GlobalTransform * corner).Y)), $"the other band stays on the ground ({gravelBox})");
        path.Free();
    }

    private async Task TestColorAlongThePath() // REQ-9
    {
        var gradient = new Gradient();
        gradient.SetColor(point: 0, color: Colors.White);
        gradient.SetColor(point: 1, color: Colors.Red);
        Path3D path = MakePath3D(new Vector3(0, 0, 0), new Vector3(0, 0, -10));
        var band = new TexturePath3D();
        band.ColorGradient = gradient;
        path.AddChild(node: band);
        await WaitForDraw();
        Color[] colors = GetMeshArrays(band)[(int)Mesh.ArrayType.Color].AsColorArray();
        Expect(colors[0].IsEqualApprox(Colors.White), "3D: the first color at the start");
        Expect(colors[^1].IsEqualApprox(Colors.Red), "3D: the last color at the end");
        path.Free();
    }

    private async Task TestAutoscrollAndPause() // REQ-12, REQ-15
    {
        Path2D path2D = MakePath2D(new Vector2(0, 0), new Vector2(100, 0));
        Path3D path3D = MakePath3D(new Vector3(0, 0, 0), new Vector3(0, 0, -10));
        var belt = new TexturePath2D();
        var rails = new TexturePath3D();
        belt.ProcessMode = ProcessModeEnum.Pausable;
        rails.ProcessMode = ProcessModeEnum.Pausable;
        belt.Autoscroll = 64.0;
        rails.Autoscroll = -2.0;
        path2D.AddChild(node: belt);
        path3D.AddChild(node: rails);
        await WaitSeconds(0.2);
        Expect(belt.ScrollOffset > 0.0, $"2D: the belt runs forwards ({belt.ScrollOffset})");
        Expect(rails.ScrollOffset < 0.0, $"3D: the texture runs backwards ({rails.ScrollOffset})");

        GetTree().Paused = true;
        double beltOffset = belt.ScrollOffset;
        double railsOffset = rails.ScrollOffset;
        await WaitSeconds(0.1);
        ExpectEqual(belt.ScrollOffset, beltOffset, "2D: a paused game stops the belt");
        ExpectEqual(rails.ScrollOffset, railsOffset, "3D: a paused game stops the texture");
        GetTree().Paused = false;
        path2D.Free();
        path3D.Free();
    }

    private async Task TestSameSpeed() // REQ-13
    {
        Path3D path = MakePath3D(new Vector3(0, 0, 0), new Vector3(0, 0, -10));
        var band = new TexturePath3D();
        var box = new PathFollow3D();
        band.TilingMode = LineBase3D.TilingModeEnum.ModeTile;
        band.TileLength = 4.0f;
        path.AddChild(node: band);
        path.AddChild(node: box);
        band.ScrollOffset = 3.0;
        box.Progress = 3.0f;
        await WaitForDraw();
        Vector2[] uvs = GetMeshArrays(band)[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        float uAtBox = uvs[0].X - box.Position.Z / 4.0f;
        Expect(Mathf.Abs(uAtBox - Mathf.Round(uAtBox)) < 0.001f, $"the start of the texture moved with the box ({uAtBox})");
        path.Free();
    }

    private async Task TestShaderData() // REQ-16
    {
        Path3D path = MakePath3D(new Vector3(0, 0, 0), new Vector3(0, 0, -10));
        var band = new TexturePath3D();
        band.Material = new ShaderMaterial();
        band.MeshAlignment = LineBase3D.MeshAlignmentEnum.Billboard;
        path.AddChild(node: band);
        await WaitForDraw();
        Godot.Collections.Array arrays = GetMeshArrays(band);
        Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        Expect(uvs[0].IsEqualApprox(new Vector2(0, 0)), "without a texture, UV starts at (0, 0)");
        Expect(uvs[^1].IsEqualApprox(new Vector2(1, 1)), "without a texture, UV ends at (1, 1)");
        float[] custom = arrays[(int)Mesh.ArrayType.Custom0].AsFloat32Array();
        Expect(new Vector3(custom[0], custom[1], custom[2]).IsEqualApprox(new Vector3(0, 0, -1)), "CUSTOM0 has the direction of the path");
        Expect(Mathf.IsEqualApprox(Mathf.Abs(custom[3]), 0.5f), "CUSTOM0 has the distance to the side");
        path.Free();
    }

    private async Task TestClosedPath()
    {
        Path2D path2D = MakePath2D(new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 100), new Vector2(0, 0));
        var belt = new TexturePath2D();
        path2D.AddChild(node: belt);
        Path3D path3D = MakePath3D(new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 10), new Vector3(0, 0, 0));
        var rails = new TexturePath3D();
        rails.TilingMode = LineBase3D.TilingModeEnum.ModeTile;
        path3D.AddChild(node: rails);
        await WaitForDraw();
        Expect(belt.Closed, "2D: a closed path closes the band");
        Vector2[] uvs = GetMeshArrays(rails)[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        float repeats = uvs[^1].X - uvs[0].X;
        Expect(Mathf.Abs(repeats - Mathf.Round(repeats)) < 0.001f, $"3D: a whole number of tiles on a closed path ({repeats})");
        path2D.Free();
        path3D.Free();
    }

    private void TestWrongNumbers() // REQ-22
    {
        GD.Print("  (the next errors are expected: numbers that are not finite)");
        var belt = new TexturePath2D();
        belt.ScrollOffset = 1.0;
        belt.Autoscroll = 2.0;
        belt.ScrollOffset = double.NaN;
        belt.Autoscroll = double.PositiveInfinity;
        ExpectEqual(belt.ScrollOffset, 1.0, "2D: ScrollOffset keeps the old value");
        ExpectEqual(belt.Autoscroll, 2.0, "2D: Autoscroll keeps the old value");
        belt.Width = -5.0f;
        ExpectEqual(belt.Width, 0.0f, "2D: a negative Width counts as 0");
        belt.Free();

        var rails = new TexturePath3D();
        rails.Width = 3.0f;
        rails.TileLength = 4.0f;
        rails.ScrollOffset = 1.0;
        rails.Autoscroll = 2.0;
        rails.Width = float.NaN;
        rails.TileLength = float.PositiveInfinity;
        rails.ScrollOffset = double.NegativeInfinity;
        rails.Autoscroll = double.NaN;
        rails.Color = new Color(float.NaN, 1.0f, 1.0f);
        ExpectEqual(rails.Width, 3.0f, "3D: Width keeps the old value");
        ExpectEqual(rails.TileLength, 4.0f, "3D: TileLength keeps the old value");
        ExpectEqual(rails.ScrollOffset, 1.0, "3D: ScrollOffset keeps the old value");
        ExpectEqual(rails.Autoscroll, 2.0, "3D: Autoscroll keeps the old value");
        ExpectEqual(rails.Color, Colors.White, "3D: Color keeps the old value");
        rails.Width = -1.0f;
        rails.TileLength = -1.0f;
        ExpectEqual(rails.Width, 0.0f, "3D: a negative Width counts as 0");
        ExpectEqual(rails.TileLength, 0.0f, "3D: a negative TileLength counts as 0");
        rails.Free();
    }
}
