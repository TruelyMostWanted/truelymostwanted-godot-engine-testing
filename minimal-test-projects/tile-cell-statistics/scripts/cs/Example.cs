using System.Collections.Generic;
using Godot;

namespace TruelyInteractive.TileCellStatistics;

/// <summary>
/// Minimal example of Tile Cell Statistics: the snippet of the wiki guide. Same as scripts/gd/Example.gd.
/// Select Ground in the editor: the section "Cell Statistics" in the inspector shows the same numbers.
/// </summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        // Count in a game
        var ground = GetNode<TileMapLayer>(path: "Ground");
        foreach (((int sourceId, Vector2I atlasCoords), int count) in CountTiles(cells: ground.SharedCells))
        {
            GD.Print($"Source {sourceId}, tile {atlasCoords}: {count} cells");
        }
        GetTree().Quit();
    }

    public static Dictionary<(int, Vector2I), int> CountTiles(TileMapCells cells)
    {
        var counts = new Dictionary<(int, Vector2I), int>();
        foreach (Vector2I coords in cells.GetUsedCells())
        {
            var key = (cells.GetCellSourceId(coords: coords), cells.GetCellAtlasCoords(coords: coords));
            counts[key] = counts.GetValueOrDefault(key: key, defaultValue: 0) + 1;
        }
        return counts;
    }
}
