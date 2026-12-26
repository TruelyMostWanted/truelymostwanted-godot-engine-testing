using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.CityMaps;

/// <summary>Full API test of City Maps: OpenStreetMap, OpenStreetMap2D, OpenStreetMapStyle, OpenStreetMapStyleRule,
/// OsmDeserializer, OsmOptions and the import. Same tests as scripts/gd/Test.gd. The checks of the picture need a window.</summary>
public partial class Test : FeatureTest
{
    private const string Town = "res://resources/town.osm";
    private const string TownPbf = "res://resources/town.osm.pbf";
    private const string Broken = "res://resources/broken.osm";
    private const string Credit = "© OpenStreetMap contributors, openstreetmap.org/copyright";
    private const double Latitude = 47.0;
    private const double Longitude = 9.0;
    // Meters of one unit of make_town.gd (90e-7 degrees north, 132e-7 degrees east) at 47 degrees on the WGS84 ellipsoid.
    private const float North = (float)(90e-7 * 111170.8);
    private const float East = (float)(132e-7 * 76056.1);
    // The built-in look: one color per category, in the order of the enum.
    private static readonly string[] BuiltIn = ["", "fad473", "ffffff", "c9a27a", "b9b1a3", "c9b7a6", "93806f", "b9b1a3", "8fbfe0", "8fbfe0", "cfe0b0", "9cc487", "e6dfb4", "f3e2ab", "e6e1d5"];

    private OpenStreetMapStyle _night;
    private int _failedCount;
    private int _finishedCount;
    private int _changedCount;

    protected override async Task RunTests()
    {
        _night = GD.Load<OpenStreetMapStyle>(path: "res://resources/night_style.tres");
        TestDefaults();
        TestImport();
        TestReadFiles();
        TestFeatures();
        TestPositions();
        TestOptions();
        TestNode();
        TestColors();
        TestLook();
        TestCredit();
        TestErrors();
        await TestBackground();
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("  SKIP  REQ-7, 8, 9, 12, 15, 29 on the screen: they need a window");
        }
        else
        {
            await TestPicture();
        }
    }

    private static OsmOptions Options(Vector2 size = default)
    {
        return new OsmOptions { CenterLatitude = Latitude, CenterLongitude = Longitude, Size = size };
    }

    private static OpenStreetMap LoadTown()
    {
        return OsmDeserializer.DeserializeFromFile(path: TownPbf, options: Options());
    }

    // Meters on the map of a place of make_town.gd: x to the east, y to the north.
    private static Vector2 Meters(float x, float y)
    {
        return new Vector2(x * East, -y * North);
    }

    private OpenStreetMap2D AddMapNode(OpenStreetMap map)
    {
        var city = new OpenStreetMap2D { Map = map };
        AddChild(node: city);
        return city;
    }

    private static OpenStreetMapStyleRule Rule(OpenStreetMapStyle style, string value)
    {
        foreach (var rule in style.Rules)
        {
            if (System.Array.IndexOf(rule.TagValues, value) >= 0)
            {
                return rule;
            }
        }
        return null;
    }

    private void TestDefaults()
    {
        var rule = new OpenStreetMapStyleRule();
        Expect(rule.TagKey == "" && rule.TagValues.Length == 0, "a new rule has no tag");
        Expect(rule.Color.IsEqualApprox(new Color(0.7f, 0.7f, 0.7f)), "a new rule is gray");
        Expect(rule.OutlineColor.IsEqualApprox(new Color(0.4f, 0.4f, 0.4f)), "its edge is dark gray");
        Expect(rule.Width == 4.0f && rule.OutlineWidth == 0.0f && rule.MinPixelsPerMeter == 0.0f, "width 4, no edge, always");
        var style = new OpenStreetMapStyle();
        Expect(style.Rules.Count == 0, "a new style has no rules");
        Expect(style.BackgroundColor.IsEqualApprox(new Color(0.94f, 0.93f, 0.89f)), "the background of a new style");
        var builtIn = OpenStreetMapStyle.CreateDefault();
        ExpectEqual(builtIn.Rules.Count, 18, "CreateDefault has the 18 rules of the built-in look");
        Expect(Mathf.IsEqualApprox(Rule(builtIn, "footway").MinPixelsPerMeter, 0.6f), "REQ-9: footpaths start at 0.6 pixels per meter");
        var options = new OsmOptions();
        Expect(options.CenterLatitude == 0.0 && options.CenterLongitude == 0.0, "options have no center");
        Expect(options.MaxPoints == 2000000 && options.Size == Vector2.Zero, "options read the whole file, 2,000,000 points");
    }

    private void TestImport()
    {
        var fromOsm = GD.Load<OpenStreetMap>(path: Town);
        var fromPbf = GD.Load<OpenStreetMap>(path: TownPbf);
        Expect(fromOsm != null && fromPbf != null, "the import makes a map of .osm and of .osm.pbf");
        ExpectEqual(fromPbf.GetFeatureCount(), fromOsm.GetFeatureCount(), "both imports have the same features");
        ExpectEqual(fromPbf.FindFeatures(tagKey: "building").Length, 200, "the imported town has its houses");
    }

    private void TestReadFiles()
    {
        // REQ-17: files of the player lie in user://, and nothing is loaded from the internet.
        DirAccess.CopyAbsolute(from: Town, to: "user://town.osm");
        DirAccess.CopyAbsolute(from: TownPbf, to: "user://town.osm.pbf");
        var fromOsm = OsmDeserializer.DeserializeFromFile(path: "user://town.osm", options: Options());
        var fromPbf = OsmDeserializer.DeserializeFromFile(path: "user://town.osm.pbf", options: Options());
        Expect(fromOsm != null && fromPbf != null, "REQ-2, REQ-17: the running game reads both files from user://");
        ExpectEqual(fromPbf.GetFeatureCount(), fromOsm.GetFeatureCount(), "REQ-2: both files have the same features");
        ExpectEqual(fromOsm.FindFeatures(tagKey: "highway").Length, 40, "REQ-2: 40 streets from .osm");
        ExpectEqual(fromPbf.FindFeatures(tagKey: "highway").Length, 40, "REQ-2: 40 streets from .osm.pbf");
        var result = OsmDeserializer.TryDeserializeFromFile(path: "user://town.osm.pbf");
        Expect(result.IsOk() && result.GetValue().As<OpenStreetMap>() != null, "TryDeserializeFromFile gives the map");
        Expect(result.GetWarnings().Length == 0, "nothing is missing in the town");
        DirAccess.RemoveAbsolute(path: "user://town.osm");
        DirAccess.RemoveAbsolute(path: "user://town.osm.pbf");
    }

    private void TestFeatures()
    {
        var town = LoadTown();
        ExpectEqual(town.FindFeatures(tagKey: "building").Length, 200, "REQ-13: every house");
        var schools = town.FindFeatures(tagKey: "amenity", tagValue: "school");
        ExpectEqual(schools.Length, 2, "REQ-13: two schools, a place and an area");
        ExpectEqual(town.GetFeatureType(index: schools[0]), OpenStreetMap.FeatureType.Point, "REQ-13: the first school is a place");
        ExpectEqual(town.GetFeatureType(index: schools[1]), OpenStreetMap.FeatureType.Area, "REQ-13: the second one is an area");
        ExpectEqual(town.GetFeatureTags(index: schools[0])["name"].AsString(), "Hill School", "REQ-13: its name");
        ExpectEqual(town.GetFeatureId(index: schools[0]), "node/402", "the id of a place");
        ExpectEqual(town.GetFeatureId(index: schools[1]), "way/10041", "the id of an area");
        ExpectEqual(town.GetFeaturePoints(index: schools[0]).Length, 1, "REQ-13: a place has one point");
        ExpectEqual(town.GetFeaturePoints(index: schools[1]).Length, 4, "REQ-13: the border does not repeat its first point");
        Expect(town.GetFeatureCenter(index: schools[0]).DistanceTo(Meters(210, 150)) < 2.0f, "REQ-13: the center of a place");
        var tags = town.GetFeatureTags(index: schools[0]);
        tags["name"] = "Changed";
        ExpectEqual(town.GetFeatureTags(index: schools[0])["name"].AsString(), "Hill School", "the tags are a copy");
        int mainStreet = town.FindFeatures(tagKey: "highway", tagValue: "primary")[0];
        ExpectEqual(town.GetFeatureType(index: mainStreet), OpenStreetMap.FeatureType.Line, "REQ-13: a street is a line");
        ExpectEqual(town.GetFeaturePoints(index: mainStreet).Length, 20, "REQ-13: all points of a street");
        ExpectEqual(town.GetFeatureTags(index: mainStreet)["name"].AsString(), "Main Street", "REQ-13: the name of a street");
        int lake = town.FindFeatures(tagKey: "natural", tagValue: "water")[0];
        var holes = town.GetFeatureHoles(index: lake);
        ExpectEqual(town.GetFeatureId(index: lake), "relation/20001", "the lake is a relation");
        Expect(holes.Count == 1 && holes[0].Length == 8, "the lake has one island");
        Vector2 center = town.GetFeatureCenter(index: lake);
        Expect(Geometry2D.IsPointInPolygon(center, town.GetFeaturePoints(index: lake)) && !Geometry2D.IsPointInPolygon(center, holes[0]), "the center of the lake is in its water");
        Expect(town.GetFeatureHoles(index: mainStreet).Count == 0, "a line has no holes");
        Expect(town.FindFeatures(tagKey: "shop", tagValue: "butcher").Length == 0 && town.FindFeatures(tagKey: "Building").Length == 0, "unknown and other case find nothing");
        Rect2 bounds = town.GetBounds();
        Expect(Mathf.Abs(bounds.Size.X - 1500.0f * East) < 15.0f && Mathf.Abs(bounds.Size.Y - 1140.0f * North) < 12.0f, "the bounds of the whole town");
        ExpectEqual(town.Attribution, Credit, "REQ-16: a script gets the text of the credit");
        var own = new OpenStreetMap();
        Expect(own.Attribution == "" && own.GetFeatureCount() == 0 && own.GetBounds() == new Rect2(), "a new map is empty");
        own.Attribution = "My island";
        ExpectEqual(own.Attribution, "My island", "the credit of an own map");
    }

    private void TestPositions()
    {
        var town = LoadTown();
        Expect(town.GetPosition(latitude: Latitude, longitude: Longitude).Length() < 0.1f, "REQ-10: the center is (0, 0)");
        Vector2 school = town.GetPosition(latitude: Latitude + 150 * 90e-7, longitude: Longitude + 210 * 132e-7);
        Expect(school.DistanceTo(Meters(210, 150)) < 2.0f, "REQ-10: north is up, east is right, in meters");
        Vector2[] places = [Vector2.Zero, new(1000, -500), new(-70000, 70000), new(70000, -70000)];
        foreach (var place in places)
        {
            Vector2 back = town.GetPosition(latitude: town.GetLatitude(position: place), longitude: town.GetLongitude(position: place));
            Expect(back.DistanceTo(place) <= 0.1f, $"REQ-10: {place} to degrees and back");
        }
        Vector2 position = town.GetPosition(latitude: 47.5, longitude: 9.7);
        Expect(Mathf.Abs(town.GetLatitude(position: position) - 47.5) < 9e-7 && Mathf.Abs(town.GetLongitude(position: position) - 9.7) < 1.3e-6, "REQ-10: degrees to meters and back");
    }

    private void TestOptions()
    {
        var part = OsmDeserializer.DeserializeFromFile(path: TownPbf, options: Options(size: new Vector2(200, 200)));
        int houses = part.FindFeatures(tagKey: "building").Length;
        Expect(houses > 0 && houses < 200, "a size keeps the part around the center");
        Expect(part.GetBounds().Size.X < 1500.0f * East, "its bounds are smaller");
    }

    private void TestNode()
    {
        var town = LoadTown();
        var city = AddMapNode(null);
        Expect(city.Map == null && city.Style == null && city.PixelsPerMeter == 1.0f && city.AttributionVisible, "a new node");
        city.Map = town;
        city.Position = new Vector2(100, 50);
        city.PixelsPerMeter = 8.0f;
        Vector2 school = town.GetPosition(latitude: Latitude + 150 * 90e-7, longitude: Longitude + 210 * 132e-7);
        Expect(city.MapToGlobal(mapPosition: school).DistanceTo(new Vector2(100, 50) + school * 8.0f) < 0.01f, "REQ-12: 8 pixels for a meter");
        Expect(city.GlobalToMap(globalPosition: city.MapToGlobal(mapPosition: school)).DistanceTo(school) < 0.01f, "REQ-12: and back");
        city.Map = null;
        Expect(city.MapToGlobal(mapPosition: new Vector2(1, 0)).DistanceTo(new Vector2(108, 50)) < 0.01f, "MapToGlobal works without a map");
        city.Free();
    }

    private void TestColors()
    {
        var town = LoadTown();
        var city = AddMapNode(town);
        var other = AddMapNode(town);
        ExpectEqual((int)OpenStreetMap2D.ColorCategory.Max, 15, "15 color categories");
        Expect(city.GetCategoryColor(category: OpenStreetMap2D.ColorCategory.Background).IsEqualApprox(new Color(0.94f, 0.93f, 0.89f)), "the built-in background");
        OpenStreetMap2D.ColorCategory[] categories =
        [
            OpenStreetMap2D.ColorCategory.MainRoads, OpenStreetMap2D.ColorCategory.SideStreets, OpenStreetMap2D.ColorCategory.Paths,
            OpenStreetMap2D.ColorCategory.RoadOutlines, OpenStreetMap2D.ColorCategory.Buildings, OpenStreetMap2D.ColorCategory.BuildingOutlines,
            OpenStreetMap2D.ColorCategory.Rails, OpenStreetMap2D.ColorCategory.Water, OpenStreetMap2D.ColorCategory.Rivers, OpenStreetMap2D.ColorCategory.Grass,
            OpenStreetMap2D.ColorCategory.Forest, OpenStreetMap2D.ColorCategory.Farmland, OpenStreetMap2D.ColorCategory.Sand, OpenStreetMap2D.ColorCategory.BuiltUpArea,
        ];
        for (int i = 0; i < categories.Length; i++)
        {
            ExpectEqual((int)categories[i], i + 1, $"the value of category {i + 1}");
            Expect(city.GetCategoryColor(category: categories[i]).IsEqualApprox(Color.FromHtml(BuiltIn[i + 1])), $"the built-in color of category {i + 1}");
        }
        // REQ-29: a script sets a color and takes it back.
        var water = OpenStreetMap2D.ColorCategory.Water;
        Expect(!city.HasColorOverride(category: water), "REQ-29: no override at first");
        city.SetColorOverride(category: water, color: Colors.Teal);
        Expect(city.HasColorOverride(category: water) && city.GetCategoryColor(category: water).IsEqualApprox(Colors.Teal), "REQ-29: the override counts");
        Expect(city.Get("color_overrides/water").AsColor() == Colors.Teal, "REQ-29: it is a property");
        Expect(other.GetCategoryColor(category: water).IsEqualApprox(Color.FromHtml("8fbfe0")), "REQ-29: the other map keeps its color");
        city.ClearColorOverride(category: water);
        Expect(!city.HasColorOverride(category: water) && city.GetCategoryColor(category: water).IsEqualApprox(Color.FromHtml("8fbfe0")), "REQ-29: taken back");
        Expect(city.Get("color_overrides/water").VariantType == Variant.Type.Nil, "REQ-29: off is null");
        city.Set("color_overrides/main_roads", Colors.Red);
        Expect(city.HasColorOverride(category: OpenStreetMap2D.ColorCategory.MainRoads), "Set() of the property overrides");
        city.Set("color_overrides/main_roads", default);
        Expect(!city.HasColorOverride(category: OpenStreetMap2D.ColorCategory.MainRoads), "Set() of null takes it back");
        city.Free();
        other.Free();
    }

    private void TestLook()
    {
        var town = LoadTown();
        var city = AddMapNode(town);
        var other = AddMapNode(town);
        // REQ-7: one style for two maps, other colors and widths, a hidden kind.
        var style = OpenStreetMapStyle.CreateDefault();
        city.Style = style;
        other.Style = style;
        var mainRoads = OpenStreetMap2D.ColorCategory.MainRoads;
        Rule(style, "primary").Color = Colors.Red;
        Rule(style, "primary").Width = 14.0f;
        Expect(city.GetCategoryColor(category: mainRoads).IsEqualApprox(Colors.Red) && other.GetCategoryColor(category: mainRoads).IsEqualApprox(Colors.Red), "REQ-7: both maps share the style");
        ExpectEqual(Rule(style, "primary").Width, 14.0f, "REQ-7: the width of a kind");
        var rules = style.Rules;
        rules.Remove(Rule(style, "water"));
        rules.Remove(Rule(style, "reservoir"));
        style.Rules = rules;
        Expect(city.GetCategoryColor(category: OpenStreetMap2D.ColorCategory.Water) == Colors.Transparent, "REQ-7: a kind without a rule is hidden");
        style.BackgroundColor = Colors.MidnightBlue;
        Expect(city.GetCategoryColor(category: OpenStreetMap2D.ColorCategory.Background).IsEqualApprox(Colors.MidnightBlue), "REQ-7: the background");
        // REQ-8: the look changes while the game runs.
        city.Style = _night;
        Expect(city.GetCategoryColor(category: mainRoads).IsEqualApprox(Rule(_night, "primary").Color), "REQ-8: the night look");
        Expect(!city.GetCategoryColor(category: mainRoads).IsEqualApprox(Color.FromHtml("fad473")), "REQ-8: it differs from the day");
        city.Style = null;
        Expect(city.GetCategoryColor(category: mainRoads).IsEqualApprox(Color.FromHtml("fad473")), "REQ-8: back to the built-in look");
        city.Free();
        other.Free();
    }

    private void TestCredit()
    {
        var town = LoadTown();
        var city = AddMapNode(town);
        var other = AddMapNode(town);
        Expect(city.AttributionVisible, "REQ-15: the credit is on without any setting");
        city.AttributionVisible = false;
        city.Style = _night;
        city.Map = LoadTown();
        Expect(!city.AttributionVisible && other.AttributionVisible, "REQ-16: only I hide it, and only at this node");
        ExpectEqual(city.Map.Attribution, Credit, "REQ-16: the text for a credits page");
        city.Free();
        other.Free();
    }

    private void TestErrors()
    {
        using (var file = FileAccess.Open(path: "user://no_map.osm", flags: FileAccess.ModeFlags.Write))
        {
            file.StoreString("This is a text file.\n");
        }
        var nowhere = Options(size: new Vector2(100, 100));
        nowhere.CenterLatitude = 10.0;
        var wrong = Options();
        wrong.CenterLatitude = 200.0;
        var small = Options();
        small.MaxPoints = 10;
        (string Path, OsmOptions Options, Error Error, string Message)[] cases =
        [
            ("user://missing.osm", null, Error.FileNotFound, "REQ-18: a missing file"),
            ("user://no_map.osm", null, Error.FileUnrecognized, "REQ-18: a wrong file"),
            (Broken, null, Error.FileCorrupt, "REQ-18: a damaged file"),
            (TownPbf, nowhere, Error.DoesNotExist, "nothing at the center"),
            (TownPbf, wrong, Error.InvalidParameter, "a latitude of 200"),
            (TownPbf, small, Error.OutOfMemory, "REQ-20: a map that is too large"),
        ];
        foreach (var test in cases)
        {
            var result = OsmDeserializer.TryDeserializeFromFile(path: test.Path, options: test.Options);
            ExpectEqual(result.GetError(), test.Error, test.Message);
            Expect(!result.IsOk() && result.GetValue().VariantType == Variant.Type.Nil, $"{test.Message} gives no map");
            if (test.Error == Error.OutOfMemory)
            {
                Expect(result.GetErrorMessage().Contains("size"), "REQ-20: the error says to set size");
            }
        }
        DirAccess.RemoveAbsolute(path: "user://no_map.osm");
    }

    private async Task Frame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Wait(LoadRequest request)
    {
        _failedCount = 0;
        _finishedCount = 0;
        _changedCount = 0;
        request.Failed += _ => _failedCount++;
        request.Finished += () => _finishedCount++;
        while (request.IsRunning())
        {
            await Frame();
        }
        await Frame();
        await Frame();
    }

    private async Task TestBackground()
    {
        // REQ-21: progress, the finished map, cancel.
        var target = new OpenStreetMap();
        var request = OsmDeserializer.RequestDeserializeFromFileInto(path: Town, target: target, options: Options());
        Expect(request.IsRunning(), "REQ-21: the request runs");
        var ratios = new List<double>();
        request.Changed += () => ratios.Add(request.GetRatio());
        target.Changed += () => _changedCount++;
        await Wait(request);
        ExpectEqual(request.GetState(), LoadRequest.State.Finished, "REQ-21: it finishes");
        ExpectEqual(_finishedCount, 1, "REQ-21: finished comes once");
        Expect(_changedCount > 0, "the map emits Changed");
        var sorted = new List<double>(ratios);
        sorted.Sort();
        bool grows = ratios.Count > 0;
        for (int i = 0; i < ratios.Count; i++)
        {
            grows &= ratios[i] == sorted[i];
        }
        Expect(grows && request.GetRatio() == 1.0, "REQ-21: the progress grows to 1.0");
        ExpectEqual(target.FindFeatures(tagKey: "building").Length, 200, "REQ-21: the target holds the town");
        // REQ-18, REQ-20: one error, the old map stays.
        var count = target.GetFeatureCount();
        var small = Options();
        small.MaxPoints = 10;
        (string Path, OsmOptions Options, Error Error, string Requirement)[] cases =
        [
            (Broken, null, Error.FileCorrupt, "REQ-18"),
            (TownPbf, small, Error.OutOfMemory, "REQ-20"),
        ];
        foreach (var test in cases)
        {
            request = OsmDeserializer.RequestDeserializeFromFileInto(path: test.Path, target: target, options: test.Options);
            await Wait(request);
            ExpectEqual(request.GetState(), LoadRequest.State.Failed, $"{test.Requirement}: the request fails");
            ExpectEqual(_failedCount, 1, $"{test.Requirement}: one error");
            ExpectEqual(request.GetResult().GetError(), test.Error, $"{test.Requirement}: the reason");
            Expect(_changedCount == 0 && target.GetFeatureCount() == count, $"{test.Requirement}: the old map stays");
        }
        var empty = new OpenStreetMap();
        request = OsmDeserializer.RequestDeserializeFromFileInto(path: Town, target: empty, options: Options());
        request.Cancel();
        await Wait(request);
        ExpectEqual(request.GetState(), LoadRequest.State.Canceled, "REQ-21: canceled");
        Expect(_finishedCount == 0 && empty.GetFeatureCount() == 0, "REQ-21: a canceled request fills nothing");
    }

    private async Task<Image> Render(SubViewport viewport)
    {
        for (int i = 0; i < 5; i++)
        {
            await Frame();
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return viewport.GetTexture().GetImage();
    }

    // The color of the picture at a place of the map, with the camera on this place.
    private async Task<Color> Pixel(SubViewport viewport, Camera2D camera, OpenStreetMap2D city, Vector2 place)
    {
        camera.Position = city.MapToGlobal(mapPosition: place);
        Image image = await Render(viewport);
        return image.GetPixelv(viewport.Size / 2);
    }

    private static bool Near(Color a, Color b)
    {
        return Mathf.Abs(a.R - b.R) < 0.02f && Mathf.Abs(a.G - b.G) < 0.02f && Mathf.Abs(a.B - b.B) < 0.02f;
    }

    // True if the lower right corner differs with and without the credit.
    private async Task<bool> CreditSeen(SubViewport viewport, OpenStreetMap2D city)
    {
        var corner = new Rect2I(viewport.Size - new Vector2I(120, 16), new Vector2I(120, 16));
        city.AttributionVisible = true;
        byte[] withCredit = (await Render(viewport)).GetRegion(corner).GetData();
        city.AttributionVisible = false;
        byte[] without = (await Render(viewport)).GetRegion(corner).GetData();
        city.AttributionVisible = true;
        return !System.MemoryExtensions.SequenceEqual<byte>(withCredit, without);
    }

    private async Task TestPicture()
    {
        var viewport = new SubViewport { Size = new Vector2I(320, 200), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(node: viewport);
        var city = new OpenStreetMap2D { Map = LoadTown(), PixelsPerMeter = 4.0f };
        viewport.AddChild(node: city);
        var camera = new Camera2D();
        viewport.AddChild(node: camera);
        camera.MakeCurrent();
        Vector2 street = Meters(30, 0);
        Vector2 beside = Meters(30, -6);
        Expect(Near(await Pixel(viewport, camera, city, street), Color.FromHtml("fad473")), "REQ-12: the street lies where its position says");
        city.Style = _night;
        Expect(Near(await Pixel(viewport, camera, city, street), Rule(_night, "primary").Color), "REQ-8: the night look is drawn");
        var style = OpenStreetMapStyle.CreateDefault();
        city.Style = style;
        Expect(!Near(await Pixel(viewport, camera, city, beside), Color.FromHtml("fad473")), "REQ-7: beside the street of 9 m");
        Rule(style, "primary").Width = 14.0f;
        Expect(Near(await Pixel(viewport, camera, city, beside), Color.FromHtml("fad473")), "REQ-7: the wider street is drawn");
        Vector2 water = Meters(680, 0);
        city.SetColorOverride(category: OpenStreetMap2D.ColorCategory.Water, color: Colors.Red);
        Expect(Near(await Pixel(viewport, camera, city, water), Colors.Red), "REQ-29: the override is drawn");
        city.ClearColorOverride(category: OpenStreetMap2D.ColorCategory.Water);
        Expect(Near(await Pixel(viewport, camera, city, water), Color.FromHtml("8fbfe0")), "REQ-29: and taken back");
        // REQ-9: a footpath from 1 pixel per meter.
        var footway = new OpenStreetMapStyleRule { TagKey = "highway", TagValues = ["footway"], Color = Colors.Red, Width = 8.0f, MinPixelsPerMeter = 1.0f };
        city.Style = new OpenStreetMapStyle { Rules = [footway] };
        city.PixelsPerMeter = 1.0f;
        Vector2 path = Meters(30, -420);
        camera.Zoom = new Vector2(4, 4);
        Expect(Near(await Pixel(viewport, camera, city, path), Colors.Red), "REQ-9: the path is drawn when the map is large");
        camera.Zoom = new Vector2(0.5f, 0.5f);
        Expect(!Near(await Pixel(viewport, camera, city, path), Colors.Red), "REQ-9: the path is gone when it is small");
        // REQ-15: the credit lies above everything, in a small window and after the camera moved.
        camera.Zoom = Vector2.One;
        city.Style = null;
        var coverLayer = new CanvasLayer { Layer = 100 };
        coverLayer.AddChild(node: new ColorRect { Color = Colors.Blue, Size = new Vector2(320, 200) });
        viewport.AddChild(node: coverLayer);
        Expect(await CreditSeen(viewport, city), "REQ-15: the credit is in the lower right corner");
        camera.Position += new Vector2(400, 250);
        Expect(await CreditSeen(viewport, city), "REQ-15: and after the camera moved");
        viewport.Size = new Vector2I(160, 100);
        Expect(await CreditSeen(viewport, city), "REQ-15: and in a small window");
        viewport.QueueFree();
    }
}
