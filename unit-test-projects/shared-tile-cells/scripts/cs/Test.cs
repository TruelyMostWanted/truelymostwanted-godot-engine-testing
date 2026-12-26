using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using Dictionary = Godot.Collections.Dictionary;

namespace TruelyInteractive.SharedTileCells;

/// <summary>
/// Test of Shared Tile Cells (TileMapCells, TileMapLayer.SharedCells, CopyCells()), one method for each requirement.
/// Same tests as scripts/gd/Test.gd. The names for C++ are only checked there.
/// </summary>
public partial class Test : FeatureTest
{
    private const string WallsPath = "res://resources/walls.tres";
    // The cells of walls.tres: a wall at (0, 0) and at (1, 0).
    private const string WallData = "PackedByteArray(\"AAAAAAAAAAABAAAAAAABAAAAAAABAAAAAAACAAAAAAABAAAAAAADAAAAAAABAAAAAAAEAAAAAAABAAAAAAAFAAAAAAABAAAAAAA=\")";
    private static readonly Vector2I Floor = new(0, 0);
    private static readonly Vector2I Wall = new(1, 0);

    private TileSet _ground;

    /// <summary>Collects the messages of the errors and warnings, from any thread.</summary>
    private partial class ErrorCatcher : Logger
    {
        public List<string> Messages { get; } = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (Messages)
            {
                Messages.Add(string.IsNullOrEmpty(rationale) ? code : rationale); // A warning has its text in code.
            }
        }
    }

    protected override async Task RunTests()
    {
        _ground = GD.Load<TileSet>("res://resources/ground.tres");
        TestSameCells();
        TestChangeInTheGame();
        await TestOwnProperties();
        TestOldScene();
        TestPaths();
        TestRestart();
        TestOwnFile();
        TestWrongData();
        await TestWithoutALayer();
    }

    /// <summary>A level with Walls and WallShadow, which share the cells. Not in the scene tree yet.</summary>
    private Node2D Level(TileMapCells cells)
    {
        var level = new Node2D { Name = "Level" };
        foreach (string layerName in new[] { "Walls", "WallShadow" })
        {
            var layer = new TileMapLayer { Name = layerName, TileSet = _ground, SharedCells = cells };
            level.AddChild(layer);
            layer.Owner = level;
        }
        return level;
    }

    private static T LoadFresh<T>(string path) where T : Resource
        => ResourceLoader.Load<T>(path, "", ResourceLoader.CacheMode.Ignore);

    /// <summary>Saves the level as a scene file and returns the text of the file.</summary>
    private string Save(Node level, string path)
    {
        var scene = new PackedScene();
        ExpectEqual(scene.Pack(level), Error.Ok, "pack " + path);
        ExpectEqual(ResourceSaver.Save(scene, path), Error.Ok, "save " + path);
        return FileAccess.GetFileAsString(path);
    }

    private async Task WaitForFrameEnd()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void ExpectExits(TileMapCells cells, string message)
        => Expect(cells.PathGraphNeighbors.Count == 1 && (int)cells.PathGraphNeighbors[new Vector2I(1, 0)] == 11, message);

    private void TestSameCells()
    {
        var walls = new TileMapLayer();
        walls.SetCell(new Vector2I(0, 0), 0, Wall);
        walls.SetCell(new Vector2I(1, 0), 0, Wall, 0);
        Expect(walls.SharedCells == null, "REQ-1: a layer has its own cells at first");
        walls.SharedCells = walls.CopyCells();
        var shadow = new TileMapLayer();
        shadow.SetCell(new Vector2I(9, 9), 0, Floor);
        shadow.SharedCells = walls.SharedCells;
        Expect(shadow.SharedCells == walls.SharedCells, "REQ-1: one resource");
        ExpectEqual(shadow.GetUsedCells().Count, 2, "REQ-1: the same cells, the own ones are replaced");
        ExpectEqual(shadow.GetCellAtlasCoords(new Vector2I(1, 0)), Wall, "REQ-1: the same tile");
        ExpectEqual(shadow.TileMapData.HexEncode(), walls.TileMapData.HexEncode(), "REQ-1: the same bytes");

        // Make unique, then stop sharing.
        shadow.SharedCells = shadow.CopyCells();
        walls.EraseCell(new Vector2I(0, 0));
        ExpectEqual(shadow.GetUsedCells().Count, 2, "a unique copy stays as it is");
        walls.SharedCells = null;
        ExpectEqual(walls.GetUsedCells().Count, 1, "a layer that stops sharing keeps its cells");
        ExpectEqual(walls.GetCellSourceId(new Vector2I(1, 0)), 0, "and they are the ones it showed");
        walls.Free();
        shadow.Free();
    }

    private void TestChangeInTheGame()
    {
        Node2D level = Level(LoadFresh<TileMapCells>(WallsPath));
        AddChild(level);
        var walls = level.GetNode<TileMapLayer>("Walls");
        var shadow = level.GetNode<TileMapLayer>("WallShadow");
        walls.EraseCell(new Vector2I(0, 0));
        ExpectEqual(shadow.GetCellSourceId(new Vector2I(0, 0)), -1, "REQ-3: a hole in one layer is in the other");
        shadow.SetCell(new Vector2I(3, 2), 0, Floor);
        ExpectEqual(walls.GetCellAtlasCoords(new Vector2I(3, 2)), Floor, "REQ-3: also the other way round");
        walls.SharedCells.SetCell(new Vector2I(4, 2), 0, Wall);
        ExpectEqual(walls.GetCellSourceId(new Vector2I(4, 2)), 0, "REQ-3: a change of the cells reaches the first layer");
        ExpectEqual(shadow.GetCellSourceId(new Vector2I(4, 2)), 0, "REQ-3: and the second");
        walls.Clear();
        ExpectEqual(shadow.GetUsedCells().Count, 0, "REQ-3: Clear() empties both layers");
        level.Free();
    }

    private async Task TestOwnProperties()
    {
        // A TileSet with a scene tile: each layer gets its own node of it.
        var lamp = new PackedScene();
        var lampNode = new Node2D();
        ExpectEqual(lamp.Pack(lampNode), Error.Ok, "REQ-4: pack the scene tile");
        lampNode.Free();
        var lamps = new TileSetScenesCollectionSource();
        int lampId = lamps.CreateSceneTile(lamp);
        var tileSet = (TileSet)_ground.Duplicate(true);
        int lampsId = tileSet.AddSource(lamps);

        Node2D level = Level(LoadFresh<TileMapCells>(WallsPath));
        var walls = level.GetNode<TileMapLayer>("Walls");
        var shadow = level.GetNode<TileMapLayer>("WallShadow");
        walls.TileSet = tileSet;
        shadow.TileSet = tileSet;
        walls.SetCell(new Vector2I(5, 5), lampsId, new Vector2I(0, 0), lampId);
        shadow.Position = new Vector2(5, 5);
        shadow.SelfModulate = new Color(0, 0, 0, 0.42f);
        shadow.CollisionEnabled = false;
        shadow.NavigationEnabled = false;
        AddChild(level);
        await WaitForFrameEnd();
        ExpectEqual(walls.GetChildCount(), 1, "REQ-4: Walls has its scene tile");
        ExpectEqual(shadow.GetChildCount(), 1, "REQ-4: WallShadow has its own");
        ExpectEqual(walls.Position, Vector2.Zero, "REQ-4: own position");
        ExpectEqual(walls.SelfModulate, Colors.White, "REQ-4: own color");
        Expect(walls.CollisionEnabled, "REQ-4: own collision");
        Expect(walls.NavigationEnabled, "REQ-4: own navigation");

        // A TileSet without the tile shows nothing and loses nothing.
        shadow.TileSet = new TileSet();
        Expect(shadow.GetCellTileData(new Vector2I(0, 0)) == null, "REQ-4: a TileSet without the tile shows nothing");
        Expect(walls.GetCellTileData(new Vector2I(0, 0)) != null, "REQ-4: the other layer still shows it");
        ExpectEqual(shadow.GetUsedCells().Count, 3, "REQ-4: the cell is not lost");
        level.Free();
    }

    private void TestOldScene()
    {
        const string path = "user://shared_tile_cells_old_cs.tscn";
        using (FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
        {
            file.StoreString($"[gd_scene format=4]\n\n[node name=\"Level\" type=\"Node2D\"]\n\n[node name=\"Walls\" type=\"TileMapLayer\" parent=\".\"]\ntile_map_data = {WallData}\n");
        }
        Node level = LoadFresh<PackedScene>(path).Instantiate();
        var walls = level.GetNode<TileMapLayer>("Walls");
        Expect(walls.SharedCells == null, "REQ-5: an old layer does not share");
        ExpectEqual(walls.GetUsedCells().Count, 6, "REQ-5: it has its cells");
        string text = Save(level, path);
        Expect(text.Contains($"\ntile_map_data = {WallData}\n"), "REQ-5: saved again, the cells look the same");
        Expect(!text.Contains("shared_cells"), "REQ-5: and nothing new is in the file");
        level.Free();
        DirAccess.RemoveAbsolute(path);
    }

    private void TestPaths()
    {
        var cells = new TileMapCells();
        for (int x = 0; x < 5; x++)
        {
            cells.SetCell(new Vector2I(x, 0), 0, Floor);
        }
        Node2D level = Level(cells);
        AddChild(level);
        var options = new TileMapPathGraphOptions { AutoUpdate = true };
        TileMapLayer[] layers = [level.GetNode<TileMapLayer>("Walls"), level.GetNode<TileMapLayer>("WallShadow")];
        var graphs = new List<TileMapPathGraph>();
        foreach (TileMapLayer layer in layers)
        {
            layer.UpdateInternals();
            graphs.Add(TileMapPathGraph.Create(layer, options));
        }
        ExpectPathSizes(layers, graphs, 5, "an open row");
        TileMapPathGraph.Neighbors closed = TileMapPathGraph.Neighbors.NeighborsAll & ~TileMapPathGraph.Neighbors.Neighbor0;
        cells.PathGraphNeighbors = new Dictionary { { new Vector2I(2, 0), (int)closed } };
        ExpectPathSizes(layers, graphs, 0, "a closed exit");
        cells.PathGraphNeighbors = new Dictionary();
        ExpectPathSizes(layers, graphs, 5, "the exit is open again");
        layers[0].EraseCell(new Vector2I(3, 0));
        ExpectPathSizes(layers, graphs, 0, "a missing cell");
        level.Free();
    }

    private void ExpectPathSizes(TileMapLayer[] layers, List<TileMapPathGraph> graphs, int size, string message)
    {
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i].UpdateInternals();
            ExpectEqual(graphs[i].GetCellPath(new Vector2I(0, 0), new Vector2I(4, 0)).Count, size, $"REQ-12: {message}, path on {layers[i].Name}");
        }
    }

    private void TestRestart()
    {
        const string path = "user://shared_tile_cells_level_cs.tscn";
        var cells = (TileMapCells)LoadFresh<TileMapCells>(WallsPath).Duplicate();
        Node2D level = Level(cells);
        string text = Save(level, path);
        level.Free();
        Expect(cells.ResourceLocalToScene, "REQ-14: ResourceLocalToScene is on by default");
        ExpectEqual(text.Split("tile_map_data = ").Length - 1, 1, "REQ-14: the file has the cells once");
        ExpectEqual(text.Split("shared_cells = SubResource(").Length - 1, 2, "REQ-14: both layers point to them");

        var scene = LoadFresh<PackedScene>(path);
        Node first = scene.Instantiate();
        var firstWalls = first.GetNode<TileMapLayer>("Walls");
        firstWalls.EraseCell(new Vector2I(0, 0));
        ExpectEqual(first.GetNode<TileMapLayer>("WallShadow").GetCellSourceId(new Vector2I(0, 0)), -1, "REQ-14: the first start has the hole");
        Node second = scene.Instantiate();
        var secondWalls = second.GetNode<TileMapLayer>("Walls");
        ExpectEqual(secondWalls.GetCellSourceId(new Vector2I(0, 0)), 0, "REQ-14: the next start has the wall again");
        Expect(second.GetNode<TileMapLayer>("WallShadow").SharedCells == secondWalls.SharedCells, "REQ-14: its layers share");
        Expect(secondWalls.SharedCells != firstWalls.SharedCells, "REQ-14: each start has its own copy");
        first.Free();
        second.Free();
        DirAccess.RemoveAbsolute(path);
    }

    private void TestOwnFile()
    {
        // Several scenes use one file.
        var walls = GD.Load<TileMapCells>(WallsPath);
        ExpectExits(walls, "REQ-15: the exits are in the file");
        foreach (string path in new[] { "user://shared_tile_cells_a_cs.tscn", "user://shared_tile_cells_b_cs.tscn" })
        {
            Node2D level = Level(walls);
            string text = Save(level, path);
            level.Free();
            Expect(text.Contains($"path=\"{WallsPath}\""), "REQ-15: the scene points to the file");
            Expect(!text.Contains("tile_map_data"), "REQ-15: and has no cells of its own");
            Node loaded = LoadFresh<PackedScene>(path).Instantiate();
            ExpectEqual(loaded.GetNode<TileMapLayer>("WallShadow").GetUsedCells().Count, 2, "REQ-15: the scene shows the cells of the file");
            loaded.Free();
            DirAccess.RemoveAbsolute(path);
        }

        // The game saves and loads a map of its own.
        const string mapPath = "user://shared_tile_cells_map_cs.tres";
        var cells = new TileMapCells();
        cells.SetCell(new Vector2I(-3, 7), 0, Wall);
        cells.PathGraphNeighbors = new Dictionary { { new Vector2I(1, 0), 11 } };
        ExpectEqual(ResourceSaver.Save(cells, mapPath), Error.Ok, "REQ-15: save the map");
        var map = LoadFresh<TileMapCells>(mapPath);
        ExpectEqual(map.TileMapData.HexEncode(), cells.TileMapData.HexEncode(), "REQ-15: loaded, the cells are the same");
        ExpectExits(map, "REQ-15: and the exits");
        DirAccess.RemoveAbsolute(mapPath);
    }

    private void TestWrongData()
    {
        var cells = LoadFresh<TileMapCells>(WallsPath);
        Node2D level = Level(cells);
        var walls = level.GetNode<TileMapLayer>("Walls");
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);

        cells.SetCell(new Vector2I(40000, 0), 0, Wall);
        ExpectError(catcher, "Cannot set the cell at (40000, 0)");
        walls.SetCell(new Vector2I(0, -32769), 0, Wall);
        ExpectError(catcher, "Cannot set the cell at (0, -32769)");
        cells.TileMapData = [0];
        ExpectError(catcher, "Corrupted tile map data");
        cells.PathGraphNeighbors = new Dictionary { { new Vector2I(0, 0), 256 } };
        ExpectError(catcher, "Cannot set the exits of the cell at (0, 0)");
        ExpectEqual(cells.GetUsedCells().Count, 2, "REQ-17: the cells from before stay");
        ExpectExits(cells, "REQ-17: the exits from before stay");

        cells.EraseCell(new Vector2I(40000, 0));
        ExpectEqual(cells.GetCellSourceId(new Vector2I(40000, 0)), -1, "REQ-17: no cell is out of range");
        ExpectEqual(catcher.Messages.Count, 0, "REQ-17: reading and erasing out of range is no error");

        // Outside the scene tree, own cells win over the shared ones, with a warning.
        walls.TileMapData = cells.TileMapData;
        ExpectError(catcher, "\"tile_map_data\" was assigned");
        Expect(walls.SharedCells == null, "REQ-5: the layer no longer shares");
        ExpectEqual(walls.GetUsedCells().Count, 2, "REQ-5: it has its own cells");

        OS.RemoveLogger(catcher);
        level.Free();
    }

    /// <summary>Exactly one error or warning since the last call, with this beginning.</summary>
    private void ExpectError(ErrorCatcher catcher, string beginning)
    {
        Expect(catcher.Messages.Count == 1 && catcher.Messages[0].StartsWith(beginning), $"REQ-17: one message \"{beginning}\"");
        catcher.Messages.Clear();
    }

    /// <summary>Runs in a thread.</summary>
    private static TileMapCells BuildMap()
    {
        var cells = new TileMapCells();
        for (int x = 0; x < 100; x++)
        {
            cells.SetCell(new Vector2I(x, 0), 0, Wall);
        }
        return cells;
    }

    private async Task TestWithoutALayer()
    {
        TileMapCells cells = Task.Run(BuildMap).GetAwaiter().GetResult();
        ExpectEqual(cells.GetUsedCells().Count, 100, "REQ-21: all cells are there");
        ExpectEqual(cells.GetUsedRect(), new Rect2I(0, 0, 100, 1), "REQ-21: used rect");
        ExpectEqual(cells.GetCellAtlasCoords(new Vector2I(99, 0)), Wall, "REQ-21: atlas position");
        ExpectEqual(cells.GetCellAlternativeTile(new Vector2I(99, 0)), 0, "REQ-21: alternative tile");
        Node2D level = Level(cells);
        AddChild(level);
        var shadow = level.GetNode<TileMapLayer>("WallShadow");
        ExpectEqual(shadow.GetUsedCells().Count, 100, "REQ-21: a layer shows them");
        await WaitForFrameEnd();

        int emissions = 0;
        cells.Changed += () => emissions++;
        for (int x = 0; x < 10; x++)
        {
            cells.EraseCell(new Vector2I(x, 0));
        }
        ExpectEqual(emissions, 0, "REQ-21: Changed waits for the end of the frame");
        await WaitForFrameEnd();
        ExpectEqual(emissions, 1, "REQ-21: Changed comes once for ten cells");
        cells.Clear();
        ExpectEqual(shadow.GetUsedCells().Count, 0, "REQ-21: Clear() empties the layer");
        level.Free();
    }
}
