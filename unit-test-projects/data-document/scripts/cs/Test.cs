using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.DataDocument;

/// <summary>Cases U10, U11 and L1 of the data document (#872): file bytes on disk and loaders against the API result. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Dir = "user://data_document_checks";
    private const int LargeRows = 20000;

    protected override Task RunTests()
    {
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        TestSeveralFilesBytes();
        TestCrlfAndBom();
        TestLoadersCsvJson();
        TestLargeFile();
        Cleanup();
        return Task.CompletedTask;
    }

    private static void WriteBytes(string path, byte[] bytes)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreBuffer(bytes);
    }

    private static Godot.Collections.Array Records(int count)
    {
        var records = new Godot.Collections.Array();
        for (int index = 0; index < count; index++)
        {
            records.Add(new Godot.Collections.Dictionary { { "id", index + 1 }, { "name", $"row{index + 1}" }, { "score", 0.5 * index } });
        }
        return records;
    }

    private void TestSeveralFilesBytes()
    {
        var records = Records(3);
        string jsonPath = Dir + "/a.json";
        string yamlPath = Dir + "/b.yaml";
        string tomlPath = Dir + "/records.toml";
        ExpectEqual(JsonSerializer.SerializeToFile(jsonPath, records), Error.Ok, "U10: write the JSON file");
        ExpectEqual(YamlSerializer.SerializeToFile(yamlPath, records), Error.Ok, "U10: write the YAML file");
        ExpectEqual(TomlSerializer.SerializeToFile(tomlPath, records), Error.Ok, "U10: write the TOML file");
        Expect(FileAccess.GetFileAsBytes(jsonPath).SequenceEqual(JsonSerializer.Serialize(records).ToUtf8Buffer()), "U10: the JSON bytes equal the serialize() text");
        Expect(FileAccess.GetFileAsBytes(yamlPath).SequenceEqual(YamlSerializer.Serialize(records).ToUtf8Buffer()), "U10: the YAML bytes equal the serialize() text");
        Expect(FileAccess.GetFileAsBytes(tomlPath).SequenceEqual(TomlSerializer.Serialize(records).ToUtf8Buffer()), "U10: the TOML bytes equal the serialize() text (the file is named records: the entry name is the file name)");
    }

    private void TestCrlfAndBom()
    {
        string crlfPath = Dir + "/crlf.csv";
        byte[] crlfBytes = Encoding.UTF8.GetBytes("id,name\r\n1,bow\r\n2,axe\r\n");
        WriteBytes(crlfPath, crlfBytes);
        var rows = CsvDeserializer.DeserializeFromFile(crlfPath).AsGodotArray();
        ExpectEqual(rows.Count, 2, "U11: a CRLF CSV gives 2 records");
        if (rows.Count == 2)
        {
            ExpectEqual(rows[1].AsGodotDictionary()["name"].ToString(), "axe", "U11: no carriage return stays in the last value");
        }
        Expect(FileAccess.GetFileAsBytes(crlfPath).SequenceEqual(crlfBytes), "U11: reading leaves the CRLF bytes unchanged");

        string bomPath = Dir + "/bom.json";
        byte[] bomBytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("[\r\n{\"id\": 1},\r\n{\"id\": 2}\r\n]")).ToArray();
        WriteBytes(bomPath, bomBytes);
        var records = JsonDeserializer.DeserializeFromFile(bomPath);
        Expect(records.VariantType == Variant.Type.Array && records.AsGodotArray().Count == 2, "U11: a JSON file with BOM and CRLF loads 2 records");
        Expect(FileAccess.GetFileAsBytes(bomPath).SequenceEqual(bomBytes), "U11: reading leaves the BOM bytes unchanged");

        string textPath = Dir + "/text.json";
        var value = new Godot.Collections.Dictionary { { "text", "line1\r\nline2" } };
        ExpectEqual(JsonSerializer.SerializeToFile(textPath, value), Error.Ok, "U11: write a value with CRLF inside");
        ExpectEqual((string)JsonDeserializer.DeserializeFromFile(textPath).AsGodotDictionary()["text"], "line1\r\nline2", "U11: the CRLF inside a value survives");
    }

    private void TestLoadersCsvJson()
    {
        string csvPath = Dir + "/small.csv";
        WriteBytes(csvPath, Encoding.UTF8.GetBytes("id,name,score\n1,bow,2.5\n2,axe,4\n3,staff,1\n"));
        var csvRows = CsvDeserializer.DeserializeFromFile(csvPath).AsGodotArray();
        ExpectEqual(csvRows.Count, 3, "L1: the CSV loader reads 3 rows");
        var reader = CsvReader.Open(csvPath);
        var streamed = reader.ReadRecords(10);
        reader.Close();
        ExpectEqual(streamed.Count, 3, "L1: the CSV reader streams 3 rows");
        if (streamed.Count == 3 && csvRows.Count == 3)
        {
            ExpectEqual(streamed[2].AsGodotDictionary()["name"].ToString(), csvRows[2].AsGodotDictionary()["name"].ToString(), "L1: reader and deserializer agree");
        }

        string jsonPath = Dir + "/small.json";
        JsonSerializer.SerializeToFile(jsonPath, Records(5));
        var back = JsonDeserializer.DeserializeFromFile(jsonPath).AsGodotArray();
        ExpectEqual(back.Count, 5, "L1: the JSON loader reads 5 records");
        if (back.Count == 5)
        {
            ExpectEqual((long)back[4].AsGodotDictionary()["id"], 5L, "L1: the last id");
            ExpectEqual((string)back[4].AsGodotDictionary()["name"], "row5", "L1: the last name");
        }
    }

    private void TestLargeFile()
    {
        string path = Dir + "/large.json";
        ExpectEqual(JsonSerializer.SerializeToFile(path, Records(LargeRows)), Error.Ok, "L1: write a large JSON file");
        Expect(FileAccess.GetFileAsBytes(path).Length > 500000, "L1: the file is large");
        var back = JsonDeserializer.DeserializeFromFile(path).AsGodotArray();
        ExpectEqual(back.Count, LargeRows, "L1: the loader reads every record of the large file");
        if (back.Count == LargeRows)
        {
            ExpectEqual((string)back[LargeRows - 1].AsGodotDictionary()["name"], $"row{LargeRows}", "L1: the last record of the large file");
        }
        var reader = JsonReader.Open(path);
        int count = 0;
        long lastId = 0;
        while (!reader.IsEof())
        {
            var record = reader.ReadRecord();
            if (record.VariantType == Variant.Type.Nil)
            {
                break;
            }
            lastId = (long)record.AsGodotDictionary()["id"];
            count++;
        }
        reader.Close();
        ExpectEqual(count, LargeRows, "L1: the reader streams every record of the large file");
        ExpectEqual(lastId, (long)LargeRows, "L1: the streamed last id");
    }

    private static void Cleanup()
    {
        using var dir = DirAccess.Open(Dir);
        foreach (string file in dir.GetFiles())
        {
            dir.Remove(file);
        }
        DirAccess.RemoveAbsolute(Dir);
    }
}
