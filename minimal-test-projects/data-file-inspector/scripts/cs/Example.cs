using Godot;

namespace TruelyInteractive.DataFileInspector;

/// <summary>Minimal example of Data File Inspector: the snippets of the wiki guide, in order, one method per section. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    public override void _Ready()
    {
        // The same data from code
        SameDataFromCode();
        // A data check before the game starts
        DataCheck();
        GetTree().Quit();
    }

    private static void SameDataFromCode()
    {
        var records = CsvDeserializer.DeserializeFromFile("res://data-file-inspector/resources/units.csv").AsGodotArray();
        GD.Print($"{records.Count} rows, {records[0].AsGodotDictionary().Count} columns");
        GD.Print(string.Join(", ", records[0].AsGodotDictionary().Keys));
        var enemies = GD.Load<Json>("res://data-file-inspector/resources/enemies.json");
        GD.Print(enemies.Data.AsGodotDictionary()["enemies"].AsGodotArray().Count);
    }

    private static void DataCheck()
    {
        var records = CsvDeserializer.DeserializeFromFile("res://data-file-inspector/resources/units.csv");
        var table = DataTable.CreateFromRecords(records.AsGodotArray());
        table.Layout = GD.Load<Godot.DataLayout>("res://data-file-inspector/resources/units_schema.tres");
        table.KeyColumn = "name";
        DataResult result = table.Validate();
        string[] warnings = result.GetWarnings();
        GD.Print($"{warnings.Length} issues");
        foreach (string warning in warnings)
        {
            GD.Print(warning);
        }
        var enemies = GD.Load<Json>("res://data-file-inspector/resources/enemies.json");
        foreach (Variant enemy in enemies.Data.AsGodotDictionary()["enemies"].AsGodotArray())
        {
            var e = enemy.AsGodotDictionary();
            GD.Print(e["name"], " ", e["hp"]);
        }
    }
}
