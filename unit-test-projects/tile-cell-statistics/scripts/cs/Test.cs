using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.TileCellStatistics;

/// <summary>
/// Test of Tile Cell Statistics. The section is a part of the editor and has no functions for scripts, so this checks the level
/// of the requirements with the snippet of the guide. Same tests as scripts/gd/Test.gd.
/// </summary>
public partial class Test : FeatureTest
{
    private const int Forest = 0;
    private const int Walls = 1;

    protected override Task RunTests()
    {
        TestLevel("shared cells", GD.Load<PackedScene>("res://scenes/level.tscn"));
        TestLevel("own cells", GD.Load<PackedScene>("res://scenes/level_own_cells.tscn"));
        return Task.CompletedTask;
    }

    private void TestLevel(string title, PackedScene scene)
    {
        Node level = scene.Instantiate();
        TileMapCells cells = level.GetNode<TileMapLayer>("Ground").CopyCells();
        ExpectEqual(cells.GetUsedCells().Count, 1250, $"REQ-1: cells, {title}");
        ExpectEqual(cells.GetUsedRect(), new Rect2I(0, 0, 50, 30), $"REQ-1: smallest and largest coords, {title}");
        ExpectEqual(cells.PathGraphNeighbors.Count, 12, $"REQ-2: cells with path exits, {title}");

        Dictionary<(int, Vector2I), int> counts = CountTiles(cells);
        ExpectEqual(counts.Count, 4, $"REQ-4: different tiles, {title}");
        ExpectEqual(counts.GetValueOrDefault((Forest, new Vector2I(0, 0))), 500, $"REQ-4: grass, {title}");
        ExpectEqual(counts.GetValueOrDefault((Forest, new Vector2I(1, 0))), 300, $"REQ-4: trees, {title}");
        ExpectEqual(counts.GetValueOrDefault((Forest, new Vector2I(2, 0))), 100, $"REQ-4: water, {title}");
        ExpectEqual(counts.GetValueOrDefault((Walls, new Vector2I(0, 0))), 350, $"REQ-4: walls, {title}");
        level.Free();
    }

    /// <summary>The snippet of the guide.</summary>
    private static Dictionary<(int, Vector2I), int> CountTiles(TileMapCells cells)
    {
        var counts = new Dictionary<(int, Vector2I), int>();
        foreach (Vector2I coords in cells.GetUsedCells())
        {
            var key = (cells.GetCellSourceId(coords), cells.GetCellAtlasCoords(coords));
            counts[key] = counts.GetValueOrDefault(key, 0) + 1;
        }
        return counts;
    }
}
