using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace TruelyInteractive.DataFileInspector;

/// <summary>
/// Test of Data File Inspector. The view is editor UI without an API of its own; this tests what it shows and promises,
/// from the data: the counts of the summary, the parse status, the schema issues, the types of the tree and that Data
/// (and the CSV Header) stay stored, editable properties. Same tests as scripts/gd/Test.gd.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Units = "res://resources/units.csv";
    private const string UnitsSchema = "res://resources/units_schema.tres";
    private const string Broken = "res://resources/broken.json";

    // The output of the wiki section "A data check before the game starts".
    protected override Task RunTests()
    {
        RunPerFormat();
        TestSummaries();
        TestParseStatus();
        TestSchemaStatus();
        TestTreeTypes();
        TestStoredProperties();
        return Task.CompletedTask;
    }

    private static string[] Stored(GodotObject instance)
    {
        return instance.GetPropertyList()
            .Where(property => ((PropertyUsageFlags)(int)property["usage"]).HasFlag(PropertyUsageFlags.Storage | PropertyUsageFlags.Editor))
            .Select(property => (string)property["name"])
            .ToArray();
    }

    private void TestSummaries()
    {
        var units = new Csv();
        units.Load(Units);
        GArray lines = units.Data.AsGodotArray();
        ExpectEqual(lines.Count, 4, "CSV: 4 rows");
        ExpectEqual(lines[0].AsGodotDictionary().Count, 4, "CSV: 4 columns");
        var settings = GD.Load<Ini>("res://resources/settings.ini");
        GDict sections = settings.Data.AsGodotDictionary();
        ExpectEqual(sections.Count, 2, "INI: 2 sections");
        int keys = sections["video"].AsGodotDictionary().Count + sections["audio"].AsGodotDictionary().Count;
        ExpectEqual(keys, 6, "INI: 6 keys");
        var level = GD.Load<Xml>("res://resources/level.xml");
        GDict root = level.Data.AsGodotDictionary();
        ExpectEqual(root["name"].AsString(), "level", "XML: root element <level>");
        ExpectEqual(root["children"].AsGodotArray().Count, 3, "XML: 3 child nodes");
        var enemies = GD.Load<Json>("res://resources/enemies.json");
        ExpectEqual(enemies.Data.AsGodotDictionary().Count, 2, "JSON: Dictionary, 2 keys");
        Expect(enemies != null && !(((GodotObject)enemies) is TextFile), "JSON: Load() gives Godot's Json, no TextFile (#879)");
        var server = GD.Load<Toml>("res://resources/server.toml");
        ExpectEqual(server.Data.AsGodotDictionary().Count, 3, "TOML: Dictionary, 3 keys");
    }

    private void TestParseStatus()
    {
        var json = new Json();
        ExpectEqual(json.Parse(FileAccess.GetFileAsString(Broken)), Error.ParseError, "broken.json does not parse");
        ExpectEqual(json.GetErrorLine() + 1, 4, "the parse error of broken.json is on line 4 (GetErrorLine() counts from 0)");
        ExpectEqual(json.Data.VariantType, Variant.Type.Nil, "broken.json has no data, so the tree stays empty");
    }
    private void TestSchemaStatus()
    {
        // #879: DataTableSchema and DataTableValidation are gone; the layout types the columns and Validate() returns a DataResult.
        var records = CsvDeserializer.DeserializeFromFile(Units, default, null).AsGodotArray();
        var units = DataTable.CreateFromRecords(records);
        units.Layout = GD.Load<DataLayout>(UnitsSchema);
        units.KeyColumn = "name";
        // Expected WARNING in the console: "1 cells do not convert". The row ghost has ranged = maybe on purpose and the column is a bool.
        int ranged = units.FindColumn("ranged");
        ExpectEqual(units.GetCell(3, ranged).VariantType, Variant.Type.Nil, "ghost: the cell ranged = maybe does not convert, it is absent");
        DataResult result = units.Validate();
        Expect(result.IsOk(), "units.csv: the key column name has no empty or repeated key");
        var enemies = GD.Load<Json>("res://resources/enemies.json");
        var slime = enemies.Data.AsGodotDictionary()["enemies"].AsGodotArray()[0].AsGodotDictionary();
        ExpectEqual(slime["hp"].VariantType, Variant.Type.Float, "a JSON number is a float (Slime 12.0)");
    }

    private void TestTreeTypes()
    {
        var settings = GD.Load<Ini>("res://resources/settings.ini");
        GDict video = settings.Data.AsGodotDictionary()["video"].AsGodotDictionary();
        GDict audio = settings.Data.AsGodotDictionary()["audio"].AsGodotDictionary();
        ExpectEqual(video["width"].VariantType, Variant.Type.String, "INI: every value is a String, width too");
        ExpectEqual(video["width"].AsString().ToInt(), 1280, "INI: width reads as 1280 with ToInt()");
        ExpectEqual(video["vsync"].AsString(), "true", "INI: vsync is the text true");
        ExpectEqual(audio["music"].AsString().ToFloat(), 0.8f, "INI: music reads as 0.8 with ToFloat()");
        ExpectEqual(audio["device"].VariantType, Variant.Type.String, "INI: device is a String");
        var server = GD.Load<Toml>("res://resources/server.toml");
        GDict serverData = server.Data.AsGodotDictionary();
        ExpectEqual(serverData["maps"].VariantType, Variant.Type.Array, "TOML: [[maps]] is an Array");
        ExpectEqual(serverData["server"].AsGodotDictionary()["limits"].AsGodotDictionary()["tick_rate"].VariantType, Variant.Type.Float, "TOML: tick_rate is a float");
        var level = GD.Load<Xml>("res://resources/level.xml");
        ExpectEqual(level.Data.AsGodotDictionary()["attributes"].AsGodotDictionary().Count, 2, "XML: <level> has 2 attributes (name, time)");
    }

    private void TestStoredProperties()
    {
        foreach (string formatClass in new[] { "CSV", "TOML", "INI", "XML", "YAML" })
        {
            GodotObject instance = ClassDB.Instantiate(formatClass).AsGodotObject();
            Expect(!Stored(instance).Contains("data"), $"{formatClass}.data is not stored and not in the editor");
            PropertyUsageFlags textUsage = 0;
            foreach (GDict property in instance.GetPropertyList())
            {
                if (property["name"].AsString() == "text")
                {
                    textUsage = (PropertyUsageFlags)(int)property["usage"];
                }
            }
            Expect(textUsage.HasFlag(PropertyUsageFlags.Storage), $"{formatClass}.text is stored");
            Expect(!textUsage.HasFlag(PropertyUsageFlags.Editor), $"{formatClass}.text is hidden in the Inspector");
        }
        GodotObject json = ClassDB.Instantiate("JSON").AsGodotObject();
        Expect(Stored(json).Contains("data"), "JSON.Data is stored and in the editor (Raw Properties), Godot's class");
    }

    private const string IniText = "version=2\n\n[player]\nname=\"knight\"\nhp=100\n\n[audio]\nvolume=0.8\n";
    private const string XmlText = "<units version=\"1\"><unit id=\"knight\" hp=\"100\"/><unit id=\"archer\" hp=\"80\"/></units>\n";
    private const string TomlText = "title = \"Game\"\n\n[server]\nport = 8080\n\n[[unit]]\nname = \"knight\"\n\n[[unit]]\nname = \"archer\"\n";
    private const string CsvText = "name,hp\nknight,100\narcher,80\n";

    private void RunPerFormat()
    {
        TestIni();
        TestXml();
        TestToml();
        TestCsv();
        TestTextDocument();
    }

    private void TestIni()
    {
        var ini = new Ini { Text = IniText };
        ExpectEqual(ini.GetErrorLine(), 0, "INI parses, no error line");
        GDict root = ini.Data.AsGodotDictionary();
        Expect(root.Count == 3, "INI: 3 keys at the top: version and the two sections");
        ExpectEqual(root["version"].AsString(), "2", "INI: a key before the first section is at the top, as text");
        Expect(root["player"].AsGodotDictionary()["hp"].VariantType == Variant.Type.String, "INI: hp is a String");
        ExpectEqual(root["audio"].AsGodotDictionary()["volume"].AsString(), "0.8", "INI: volume is the text 0.8");
    }

    private void TestXml()
    {
        var xml = new Xml { Text = XmlText };
        ExpectEqual(xml.GetErrorLine(), 0, "XML parses, no error line");
        GDict root = xml.Data.AsGodotDictionary();
        Expect(root["name"].AsString() == "units", "XML: root element units");
        GArray children = root["children"].AsGodotArray();
        Expect(children.Count == 2, "XML: 2 child nodes");
        GDict archer = children[1].AsGodotDictionary();
        Expect(archer["attributes"].AsGodotDictionary()["id"].AsString() == "archer", "XML: attribute id of the second unit");
    }

    private void TestToml()
    {
        var toml = new Toml { Text = TomlText };
        ExpectEqual(toml.GetErrorLine(), 0, "TOML parses, no error line");
        GDict root = toml.Data.AsGodotDictionary();
        Expect(root["server"].VariantType == Variant.Type.Dictionary, "TOML: [server] is a table");
        Expect(root["unit"].VariantType == Variant.Type.Array, "TOML: [[unit]] is an array");
        GArray units = root["unit"].AsGodotArray();
        Expect(units.Count == 2, "TOML: 2 units");
        Expect(units[1].VariantType == Variant.Type.Dictionary, "TOML: each unit is a table");
        Expect(root["title"].AsString() == "Game", "TOML: title is a key");
    }

    private void TestCsv()
    {
        var csv = new Csv { Text = CsvText };
        ExpectEqual(csv.GetErrorLine(), 0, "CSV parses, no error line");
        GArray lines = csv.Data.AsGodotArray();
        Expect(lines[0].AsGodotDictionary().Keys.Select(key => key.AsString()).SequenceEqual(new[] { "name", "hp" }), "CSV: the keys of a line are the header");
        Expect(lines.Count == 2, "CSV: 2 rows");
        Expect(lines[1].AsGodotDictionary()["hp"].AsString() == "80", "CSV: a cell is a String");
    }

    private void TestTextDocument()
    {
        var texts = new (string Class, string Text)[]
        {
            ("CSV", CsvText),
            ("INI", IniText),
            ("XML", XmlText),
            ("TOML", TomlText),
        };
        foreach (var (cls, text) in texts)
        {
            var format = ClassDB.Instantiate(cls).As<TextFile>();
            Expect(format != null, cls + " is a TextFile");
            if (format == null)
            {
                continue;
            }
            format.SetText(text);
            Expect(format.GetText() == text, cls + " keeps the text");
            Expect(format.Get("text").AsString() == text, cls + " has the text as property");
            Variant data = format.Get("data");
            Expect(data.VariantType != Variant.Type.Nil, cls + " has data");
        }

        var broken = new (string Class, string Text)[]
        {
            ("INI", "[broken\n"),
            ("XML", "<a>"),
            ("TOML", "[a\n"),
        };
        foreach (var (cls, text) in broken)
        {
            var format = ClassDB.Instantiate(cls).As<TextFile>();
            format.SetText(text);
            Expect(format.GetErrorMessage() != "", cls + " has an error message");
            Expect(format.GetErrorLine() > 0, cls + " has an error line");
            Expect(format.Get("data").AsGodotDictionary().Count == 0, cls + " has no data after an error");
        }
    }
}
