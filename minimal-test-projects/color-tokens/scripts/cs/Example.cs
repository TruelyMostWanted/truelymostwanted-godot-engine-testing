using Godot;

namespace TruelyInteractive.ColorTokens;

/// <summary>Minimal example of Color Tokens: the map of the wiki guide. Same as scripts/gd/Example.gd.
/// 1. Create the colors: resources/color_tokens.tres. 5. Let the menu follow: resources/game_theme.tres on the menu.</summary>
public partial class Example : Node2D
{
    private const string File = "user://color-tokens-example/game_cs.ini";
    private const string Guide = "https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Color-Tokens";
    private const int TreeCount = 5000;
    private static readonly Vector2 MapSize = new(x: 640, y: 348);
    private static readonly Vector2 Mill = new(x: 329, y: 91);
    private static readonly Vector2[] Forests =
    [
        new(x: 73, y: 110),
        new(x: 106, y: 88),
        new(x: 139, y: 117),
        new(x: 95, y: 135),
        new(x: 490, y: 95),
        new(x: 520, y: 66),
        new(x: 549, y: 110),
        new(x: 604, y: 95),
        new(x: 479, y: 135),
        new(x: 198, y: 304),
        new(x: 220, y: 275),
        new(x: 253, y: 293),
        new(x: 531, y: 275),
        new(x: 560, y: 253),
    ];

    private readonly Curve2D _roadCurve = new();
    private GameSettings _game;
    private Node2D _road;
    private MultiMesh _trees;
    private OptionButton _look;
    private Label _count;
    private Label _status;

    public override void _Ready()
    {
        _road = GetNode<Node2D>(path: "Road");
        _trees = GetNode<MultiMeshInstance2D>(path: "Trees").Multimesh;
        _look = GetNode<OptionButton>(path: "%Look");
        _count = GetNode<Label>(path: "%Count");
        _status = GetNode<Label>(path: "%Status");

        // 7. Save the choice (a game lists the script in settings/general/custom_servers, here the example registers it).
        _game = new GameSettings();
        _game.FilePath = File;
        SettingsServerManager.RegisterServer(server: _game);
        _game.Saved += () => _status.Text = "Saved";

        // 2. Draw with a name
        _roadCurve.AddPoint(position: new Vector2(x: 56, y: MapSize.Y), @out: new Vector2(x: 50, y: -90));
        _roadCurve.AddPoint(position: Mill, @in: new Vector2(x: -90, y: 75), @out: new Vector2(x: 70, y: -45));
        _roadCurve.AddPoint(position: new Vector2(x: MapSize.X, y: 37), @in: new Vector2(x: -130, y: 0));
        _road.Draw += DrawRoad; // A node of its own, because the road lies over the river.
        ColorTokenServer.Singleton.TokensChanged += QueueRedraw;
        ColorTokenServer.Singleton.TokensChanged += _road.QueueRedraw;

        // 3. Color trees, a river and the background
        PlantTrees();
        ColorTokenServer.Singleton.TokensChanged += UpdateColors;
        UpdateColors();

        // 4. Let the player choose
        _look.Selected = _game.GetValue(name: "Look").AsInt32();
        _look.ItemSelected += OnItemSelected;

        _count.Text = $"{TreeCount} trees, 1 river";
        Label millName = GetNode<Label>(path: "MillName");
        GetNode<LineEdit>(path: "%Marker").TextChanged += text => millName.Text = text;
        GetNode<Button>(path: "%Back").Pressed += () => GetTree().Quit();
        GetNode<Button>(path: "%Help").Pressed += () => OS.ShellOpen(uri: Guide);
        GetNode<Button>(path: "%Save").Pressed += () => _game.Save();

        if (DisplayServer.GetName() == "headless")
        {
            ShowAllLooks();
        }
    }

    public override void _ExitTree()
    {
        ColorTokenServer.Singleton.TokensChanged -= QueueRedraw;
        ColorTokenServer.Singleton.TokensChanged -= _road.QueueRedraw;
        ColorTokenServer.Singleton.TokensChanged -= UpdateColors;
        if (_game.HasUnsavedChanges())
        {
            _game.Save();
        }
        _game.Free();
    }

    // 2. Draw with a name
    public override void _Draw()
    {
        DrawRect(rect: new Rect2(position: Vector2.Zero, size: MapSize), color: ColorTokenServer.GetColor(token: "paper"));
        var gridColor = new Color(c: ColorTokenServer.GetColor(token: "ink"), a: 0.12f);
        for (int x = 45; x < MapSize.X; x += 90)
        {
            DrawLine(from: new Vector2(x: x, y: 0), to: new Vector2(x: x, y: MapSize.Y), color: gridColor, width: 2.0f);
        }
        for (int y = 35; y < MapSize.Y; y += 90)
        {
            DrawLine(from: new Vector2(x: 0, y: y), to: new Vector2(x: MapSize.X, y: y), color: gridColor, width: 2.0f);
        }
    }

    private void DrawRoad()
    {
        Color ink = ColorTokenServer.GetColor(token: "ink");
        for (int start = 0; start < (int)_roadCurve.GetBakedLength(); start += 20)
        {
            _road.DrawLine(from: _roadCurve.SampleBaked(offset: start), to: _roadCurve.SampleBaked(offset: start + 12), color: ink, width: 5.0f);
        }
        _road.DrawCircle(position: Mill, radius: 14.0f, color: ink);
        _road.DrawCircle(position: Mill, radius: 9.0f, color: ColorTokenServer.GetColor(token: "paper"));
    }

    // 3. Color trees, a river and the background
    private void UpdateColors()
    {
        Color color = ColorTokenServer.GetColor(token: "ok");
        for (int i = 0; i < _trees.InstanceCount; i++)
        {
            _trees.SetInstanceColor(instance: i, color: color);
        }
        RenderingServer.SetDefaultClearColor(color: ColorTokenServer.GetColor(token: "background"));
        _status.AddThemeColorOverride(name: "font_color", color: color);
        _count.AddThemeColorOverride(name: "font_color", color: ColorTokenServer.GetColor(token: "text_muted"));
    }

    // 7. Save the choice: the setting instead of ColorTokenServer.Mode
    private void OnItemSelected(long index)
    {
        _game.SetValue(name: "Look", value: index);
    }

    private void PlantTrees()
    {
        var random = new RandomNumberGenerator();
        random.Seed = 938; // The same map at every start.
        _trees.InstanceCount = TreeCount;
        for (int i = 0; i < TreeCount; i++)
        {
            Vector2 offset = Vector2.FromAngle(angle: random.Randf() * Mathf.Tau) * Mathf.Sqrt(random.Randf()) * 9.0f;
            _trees.SetInstanceTransform2D(instance: i, transform: new Transform2D(rotation: 0.0f, origin: Forests[i % Forests.Length] + offset));
        }
    }

    private async void ShowAllLooks()
    {
        int choice = _game.GetValue(name: "Look").AsInt32();
        for (int index = 0; index < _look.ItemCount; index++)
        {
            OnItemSelected(index: index);
            // The colors are new at once, everything on the screen at the end of the frame.
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
            string paper = ColorTokenServer.GetColor(token: "paper").ToHtml(includeAlpha: false);
            string trees = ColorTokenServer.GetColor(token: "ok").ToHtml(includeAlpha: false);
            string menuText = _look.GetThemeColor(name: "font_color").ToHtml(includeAlpha: false);
            GD.Print($"{_look.GetItemText(idx: index)}: paper #{paper}, trees #{trees}, menu text #{menuText}");
        }
        _game.SetValue(name: "Look", value: choice);
        GetTree().Quit();
    }
}
