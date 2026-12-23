using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.SharedTileCells;

/// <summary>
/// Minimal example of Shared Tile Cells: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// Walls, WallShadow and Minimap show the cells of resources/walls.tres. With a window, each step stays for a second.
/// </summary>
public partial class Example : Node
{
    private static readonly Vector2I Wall = new(x: 1, y: 0);
    private static readonly Vector2I Bomb = new(x: 7, y: 2);

    private TileMapLayer _walls;
    private TileMapLayer _shadow;
    private TileMapLayer _minimap;

    public override async void _Ready()
    {
        _walls = GetNode<TileMapLayer>(path: "Walls");
        _shadow = GetNode<TileMapLayer>(path: "WallShadow");
        _minimap = GetNode<TileMapLayer>(path: "Minimap");

        // 1. Share the cells of a painted layer
        _walls.SharedCells = _walls.CopyCells();
        _shadow.SharedCells = _walls.SharedCells;
        // 4. Show them in another scene
        _minimap.SharedCells = _walls.SharedCells;
        await ShowStep($"Cells of the shadow and the minimap: {_shadow.GetUsedCells().Count}, {_minimap.GetUsedCells().Count}");

        // 3. Break a wall in the game
        Explode(cell: Bomb);
        await ShowStep($"Wall in the minimap after the bomb: {_minimap.GetCellSourceId(coords: Bomb)}");

        // The level starts again: every start gets its own copy of the cells.
        Node level = GD.Load<PackedScene>(path: SceneFilePath).Instantiate();
        GD.Print("Wall after a restart: ", level.GetNode<TileMapLayer>(path: "Walls").GetCellSourceId(coords: Bomb));
        level.Free();

        // 5. Give the same walls a winter look
        _walls.TileSet = WinterTileSet();
        await ShowStep($"Winter, the cells are still shared: {_walls.SharedCells == _shadow.SharedCells}");

        // 6. Make one layer differ
        var second = new Vector2I(x: 7, y: 4);
        _walls.SharedCells = _walls.CopyCells(); // Make Unique
        _walls.EraseCell(coords: second);
        await ShowStep($"Only Walls has the second hole: {_walls.GetCellSourceId(coords: second)}, {_shadow.GetCellSourceId(coords: second)}");
        _walls.SharedCells = null; // stop sharing, the cells stay
        GD.Print("Cells of Walls alone: ", _walls.GetUsedCells().Count);

        // 7. Keep the cells in their own file
        ResourceSaver.Save(resource: _shadow.SharedCells, path: "user://my_map_cs.tres");
        _walls.SharedCells = ResourceLoader.Load<TileMapCells>(path: "user://my_map_cs.tres", typeHint: "", cacheMode: ResourceLoader.CacheMode.Ignore);
        GD.Print("Cells of the saved map: ", _walls.GetUsedCells().Count);

        // 8. Find paths
        var options = new TileMapPathGraphOptions
        {
            BlockedDataLayer = "blocked",
            EmptyCellsBlocked = false, // The floor is no part of the walls.
            AutoUpdate = true,
        };
        var graph = TileMapPathGraph.Create(layer: _walls, options: options);
        GD.Print("Cells on the path through the hole: ", graph.GetCellPath(new Vector2I(x: 3, y: 3), new Vector2I(x: 11, y: 3)).Count);

        // 9. Build a map on a loading screen
        ShowMap(cells: await Task.Run(BuildMap)); // The web has no threads: call BuildMap() directly.
        await ShowStep($"Cells of the new map: {_shadow.GetUsedCells().Count}");
        GetTree().Quit();
    }

    private async Task ShowStep(string text)
    {
        GD.Print(text);
        if (DisplayServer.GetName() != "headless")
        {
            await ToSignal(source: GetTree().CreateTimer(timeSec: 1.0), signal: SceneTreeTimer.SignalName.Timeout);
        }
    }

    private void Explode(Vector2I cell)
    {
        _walls.EraseCell(coords: cell);
        _walls.EraseCell(coords: cell + Vector2I.Down);
        GD.Print("Wall in the shadow after the bomb: ", _shadow.GetCellSourceId(coords: cell)); // -1
    }

    /// <summary>The same tiles at the same places, with another color.</summary>
    private TileSet WinterTileSet()
    {
        var winter = (TileSet)_walls.TileSet.Duplicate(deep: true);
        var atlas = (TileSetAtlasSource)winter.GetSource(sourceId: 0);
        atlas.GetTileData(atlasCoords: Wall, alternativeTile: 0).Modulate = new Color(r: 3.0f, g: 2.2f, b: 1.4f);
        return winter;
    }

    private static TileMapCells BuildMap() // runs in a thread
    {
        var cells = new TileMapCells();
        for (int x = 0; x < 16; x++)
        {
            cells.SetCell(coords: new Vector2I(x: x, y: 0), sourceId: 0, atlasCoords: Wall);
        }
        return cells;
    }

    private void ShowMap(TileMapCells cells) // runs on the main thread
    {
        _walls.SharedCells = cells;
        _shadow.SharedCells = cells;
    }
}
