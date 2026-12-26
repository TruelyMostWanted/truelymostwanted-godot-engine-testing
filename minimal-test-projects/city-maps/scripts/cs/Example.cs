using Godot;

namespace TruelyInteractive.CityMaps;

/// <summary>
/// Minimal example of City Maps: the parcel van of the wiki guide, its snippets in order, in the invented town.
/// Same as scripts/gd/Example.gd. With a window: arrows drive, M schools, C credits, O open a map, N night, F flood,
/// Z zoom, Esc close or cancel.
/// </summary>
public partial class Example : Node2D
{
    private OpenStreetMap2D _city;
    private Node2D _van;
    private OpenStreetMapStyle _night = GD.Load<OpenStreetMapStyle>(path: "res://city-maps/maps/night_style.tres");
    private LoadRequest _request;

    // Step 4: start at a real place. The calls after it run the steps below.
    public override void _Ready()
    {
        _city = GetNode<OpenStreetMap2D>(path: "City");
        _van = GetNode<Node2D>(path: "Van");
        Vector2 townHall = _city.Map.GetPosition(latitude: 47.0, longitude: 9.0);
        _van.GlobalPosition = _city.MapToGlobal(mapPosition: townHall);
        PrintPlaceOfVan();
        MarkSchools();
        FollowDarkMode();
        MakeHousesSolid(around: _city.GlobalToMap(globalPosition: _van.GlobalPosition), distance: 200.0f);
        StartGame();
    }

    private void PrintPlaceOfVan()
    {
        Vector2 place = _city.GlobalToMap(globalPosition: _van.GlobalPosition);
        GD.Print($"{_city.Map.GetLatitude(position: place):F4}, {_city.Map.GetLongitude(position: place):F4}");
    }

    // Step 5: find schools, shops and streets.
    private void MarkSchools()
    {
        foreach (int index in _city.Map.FindFeatures(tagKey: "amenity", tagValue: "school"))
        {
            var tags = _city.Map.GetFeatureTags(index: index);
            var label = new Label();
            label.Text = tags.ContainsKey(key: "name") ? tags["name"].AsString() : "School";
            AddChild(node: label);
            label.GlobalPosition = _city.MapToGlobal(mapPosition: _city.Map.GetFeatureCenter(index: index));
        }
    }

    // Step 6: change single colors.
    private void ShowFlood()
    {
        _city.SetColorOverride(category: OpenStreetMap2D.ColorCategory.Water, color: Colors.SaddleBrown);
        _city.SetColorOverride(category: OpenStreetMap2D.ColorCategory.Rivers, color: Colors.SaddleBrown);
    }

    private void EndFlood()
    {
        _city.ClearColorOverride(category: OpenStreetMap2D.ColorCategory.Water);
        _city.ClearColorOverride(category: OpenStreetMap2D.ColorCategory.Rivers);
    }

    // Step 8: change the colors at night. ColorTokenServer is reached by name, so the script also builds for an engine without it.
    private void FollowDarkMode()
    {
        if (Engine.HasSingleton(name: "ColorTokenServer"))
        {
            Engine.GetSingleton(name: "ColorTokenServer").Connect(signal: "tokens_changed", callable: Callable.From(UpdateLook));
        }
        UpdateLook();
    }

    private void UpdateLook()
    {
        bool dark = Engine.HasSingleton(name: "ColorTokenServer") && Engine.GetSingleton(name: "ColorTokenServer").Call(method: "is_dark").AsBool();
        _city.Style = dark ? _night : null;
    }

    // Step 9: make houses solid.
    private void MakeHousesSolid(Vector2 around, float distance)
    {
        var walls = new StaticBody2D();
        _city.AddChild(node: walls);
        Transform2D toPixels = Transform2D.Identity.Scaled(scale: Vector2.One * _city.PixelsPerMeter);
        foreach (int index in _city.Map.FindFeatures(tagKey: "building"))
        {
            if (_city.Map.GetFeatureCenter(index: index).DistanceTo(to: around) < distance)
            {
                var shape = new CollisionPolygon2D();
                shape.Polygon = toPixels * _city.Map.GetFeaturePoints(index: index);
                walls.AddChild(node: shape);
            }
        }
    }

    // Step 10: add a minimap.
    public override void _Process(double delta)
    {
        var small = GetNode<OpenStreetMap2D>(path: "CanvasLayer/Minimap/SmallCity");
        Vector2 place = _city.GlobalToMap(globalPosition: _van.GlobalPosition);
        small.Position = GetNode<Control>(path: "CanvasLayer/Minimap").Size / 2.0f - place * small.PixelsPerMeter;
    }

    // Step 11: open a map of the player.
    private void OpenMap(string path)
    {
        var options = new OsmOptions
        {
            CenterLatitude = 47.0,
            CenterLongitude = 9.0,
            Size = new Vector2(x: 2000, y: 2000),
        };
        var town = new OpenStreetMap();
        _request = OsmDeserializer.RequestDeserializeFromFileInto(path: path, target: town, options: options);
        _request.Changed += () => GetNode<ProgressBar>(path: "CanvasLayer/Bar").Value = _request.GetRatio() * 100.0;
        _request.Finished += () => _city.Map = town;
        _request.Failed += error => GetNode<Label>(path: "CanvasLayer/Message").Text = _request.GetResult().GetErrorMessage();
    }

    // The game around the snippets: the parcel, the pins, the panels of the MOCKUP and the keys.

    private Node2D _parcelPin;
    private Node2D _townPin;

    private async void StartGame()
    {
        GetWindow().Title = Tr(message: "Parcels for the town");
        int house = _city.Map.FindFeatures(tagKey: "addr:housenumber", tagValue: "120")[0];
        var address = _city.Map.GetFeatureTags(index: house);
        GetNode<Label>(path: "CanvasLayer/Parcel/Text").Text = string.Format(format: Tr(message: "Parcel {0} of {1}: {2} {3}"), 3, 8, address["addr:street"].AsString(), address["addr:housenumber"].AsString());
        _parcelPin = AddPin(parent: this, at: _city.MapToGlobal(mapPosition: _city.Map.GetFeatureCenter(index: house)), text: "");
        _townPin = AddPin(parent: this, at: _city.MapToGlobal(mapPosition: Vector2.Zero), text: Tr(message: "Town hall"));
        _townPin.Hide();
        foreach (Node label in FindChildren(pattern: "*", type: "Label", recursive: false, owned: false))
        {
            StyleLabel(label: (Label)label);
        }
        // The minimap and the school map follow the look of the town, also in dark mode.
        if (Engine.HasSingleton(name: "ColorTokenServer"))
        {
            Engine.GetSingleton(name: "ColorTokenServer").Connect(signal: "tokens_changed", callable: Callable.From(SyncLooks));
        }

        var screenCity = GetNode<OpenStreetMap2D>(path: "CanvasLayer/Screen/Map/ScreenCity");
        screenCity.Position = GetNode<Control>(path: "CanvasLayer/Screen/Map").Size / 2.0f;
        foreach (int index in _city.Map.FindFeatures(tagKey: "amenity", tagValue: "school"))
        {
            var tags = _city.Map.GetFeatureTags(index: index);
            Vector2 at = _city.Map.GetFeatureCenter(index: index) * screenCity.PixelsPerMeter;
            AddPin(parent: screenCity, at: at, text: tags.ContainsKey(key: "name") ? tags["name"].AsString() : "School");
        }
        SyncLooks();

        GetNode<Button>(path: "CanvasLayer/Wrong/Box/Ok").Pressed += () => ShowPanel(panel: "");
        GetNode<FileDialog>(path: "CanvasLayer/FileDialog").FileSelected += OpenFile;
        if (DisplayServer.GetName() == "headless")
        {
            await RunHeadless();
            GetTree().Quit();
        }
    }

    // Without a window: the flood comes and goes, a map of the player is read, then the example ends.
    private async System.Threading.Tasks.Task RunHeadless()
    {
        GD.Print("Houses with walls: ", _city.GetChild(idx: -1).GetChildCount());
        ShowFlood();
        GD.Print("Water has its own color: ", _city.HasColorOverride(category: OpenStreetMap2D.ColorCategory.Water));
        EndFlood();
        DirAccess.CopyAbsolute(from: "res://city-maps/maps/town.osm.pbf", to: "user://town.osm.pbf");
        OpenFile(path: "user://town.osm.pbf");
        await ToSignal(source: _request, signal: LoadRequest.SignalName.Finished);
        GD.Print("Features of the opened map: ", _city.Map.GetFeatureCount());
        GD.Print("Credit: ", _city.Map.Attribution);
    }

    private void OpenFile(string path)
    {
        OpenMap(path: path);
        ShowPanel(panel: "Loading");
        GetNode<Label>(path: "CanvasLayer/Loading/Title").Text = string.Format(format: Tr(message: "Reading {0}"), arg0: path.GetFile());
        GetNode<ProgressBar>(path: "CanvasLayer/Bar").Value = 0.0;
        _request.Finished += OnMapOpened;
        _request.Failed += error => OnMapFailed(path: path);
    }

    private void OnMapOpened()
    {
        GetNode<OpenStreetMap2D>(path: "CanvasLayer/Minimap/SmallCity").Map = _city.Map;
        GetNode<OpenStreetMap2D>(path: "CanvasLayer/Screen/Map/ScreenCity").Map = _city.Map;
        ShowPanel(panel: "");
    }

    private void OnMapFailed(string path)
    {
        if (path.GetExtension() is not ("osm" or "pbf"))
        {
            GetNode<Label>(path: "CanvasLayer/Message").Text = Tr(message: "Choose a file that ends in .osm or .osm.pbf.");
        }
        ShowPanel(panel: "Wrong");
    }

    // Shows one panel over the game, or none with "". The maps below hide, and their credit with them.
    private void ShowPanel(string panel)
    {
        foreach (string name in new[] { "Screen", "Loading", "Wrong", "Credits" })
        {
            GetNode<CanvasItem>(path: "CanvasLayer/" + name).Visible = name == panel;
        }
        GetNode<ProgressBar>(path: "CanvasLayer/Bar").Visible = panel == "Loading";
        GetNode<Label>(path: "CanvasLayer/Message").Visible = panel == "Wrong";
        GetNode<Control>(path: "CanvasLayer/Minimap").Visible = panel == "";
        GetNode<Control>(path: "CanvasLayer/Parcel").Visible = panel == "";
        _city.Visible = panel == "";
        // The credits page names the source, so the map does not have to.
        _city.AttributionVisible = panel != "Credits";
    }

    private void ShowCredits()
    {
        GetNode<Label>(path: "CanvasLayer/Credits/Lines/Source").Text = _city.Map.Attribution.Replace(oldValue: ", ", newValue: "\n");
        ShowPanel(panel: "Credits");
    }

    private void SyncLooks()
    {
        GetNode<OpenStreetMap2D>(path: "CanvasLayer/Minimap/SmallCity").Style = _city.Style;
        GetNode<OpenStreetMap2D>(path: "CanvasLayer/Screen/Map/ScreenCity").Style = _city.Style;
    }

    public override void _PhysicsProcess(double delta)
    {
        var van = (CharacterBody2D)_van;
        van.Rotation += Input.GetAxis(negativeAction: "ui_left", positiveAction: "ui_right") * 2.5f * (float)delta;
        van.Velocity = Vector2.Up.Rotated(angle: van.Rotation) * Input.GetAxis(negativeAction: "ui_down", positiveAction: "ui_up") * 80.0f;
        van.MoveAndSlide();
        GetNode<Node2D>(path: "CanvasLayer/Minimap/VanMark").Rotation = van.Rotation;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!@event.IsPressed() || @event.IsEcho())
        {
            return;
        }
        switch (((InputEventKey)@event).Keycode)
        {
            case Key.M:
                ShowPanel(panel: "Screen");
                break;
            case Key.C:
                ShowCredits();
                break;
            case Key.O:
                GetNode<FileDialog>(path: "CanvasLayer/FileDialog").PopupCentered();
                break;
            case Key.N:
                _city.Style = _city.Style == _night ? null : _night;
                SyncLooks();
                break;
            case Key.F:
                if (_city.HasColorOverride(category: OpenStreetMap2D.ColorCategory.Water))
                {
                    EndFlood();
                }
                else
                {
                    ShowFlood();
                }
                break;
            case Key.Z:
                Zoom();
                break;
            case Key.Escape:
                if (_request != null && _request.IsRunning())
                {
                    _request.Cancel();
                }
                ShowPanel(panel: "");
                break;
        }
    }

    // The same town, farther away: the pins keep their size on the screen.
    private void Zoom()
    {
        var camera = GetNode<Camera2D>(path: "Van/Camera2D");
        camera.Zoom = Vector2.One * (camera.Zoom.X == 1.0f ? 0.12f : 1.0f);
        _parcelPin.Scale = Vector2.One / camera.Zoom;
        _townPin.Scale = Vector2.One / camera.Zoom;
        _townPin.Visible = camera.Zoom.X < 1.0f;
    }

    private Node2D AddPin(Node parent, Vector2 at, string text)
    {
        var drop = new Vector2[14];
        for (int step = 0; step < 13; step++)
        {
            drop[step + 1] = new Vector2(x: 0, y: -18) + Vector2.FromAngle(angle: Mathf.DegToRad(150.0f + step * 20.0f)) * 10.0f;
        }
        var dot = new Vector2[12];
        for (int step = 0; step < 12; step++)
        {
            dot[step] = new Vector2(x: 0, y: -18) + Vector2.FromAngle(angle: Mathf.DegToRad(step * 30.0f)) * 4.0f;
        }
        var pin = new Polygon2D { Polygon = drop, Color = new Color("d8433b"), Position = at };
        pin.AddChild(node: new Polygon2D { Polygon = dot });
        var label = new Label { Text = text, Position = new Vector2(x: 12, y: -30) };
        StyleLabel(label: label);
        pin.AddChild(node: label);
        parent.AddChild(node: pin);
        return pin;
    }

    // Dark letters with a white edge, readable on every map.
    private void StyleLabel(Label label)
    {
        label.AddThemeColorOverride(name: "font_color", color: new Color("1f2430"));
        label.AddThemeColorOverride(name: "font_outline_color", color: Colors.White);
        label.AddThemeConstantOverride(name: "outline_size", constant: 4);
    }
}
