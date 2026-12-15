using System.Linq;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.TextFilesFormat;

/// <summary>Full API test of Text Files: the TextFile class, Godot's Json (no TextFile since #879), the extension rule, UTF-8 and byte order mark of .md files, the extension rule and script-class round trips through the Json module. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Root = "user://text-files/cs/";

    protected override Task RunTests()
    {
        DirAccess.MakeDirRecursiveAbsolute(Root);
        TestClassTree();
        TestTextFile();
        TestDataFileText();
        TestExtensionRule();
        TestInvalidUtf8();
        TestByteOrderMark();
        TestScriptClassRoundTrip();
        TestIntAndFloat();
        Cleanup();
        return Task.CompletedTask;
    }

    private void TestClassTree()
    {
        var json = new Json();
        Expect(!(((GodotObject)json) is TextFile), "Json is Godot's class again and no TextFile");
        Expect(json is Resource, "Json is a Resource");
        var plain = new TextFile();
        Expect(plain is TextFile, "TextFile is a TextFile");
    }

    private void TestTextFile()
    {
        string path = Root + "tf_test.txt";
        var textFile = new TextFile();
        textFile.SetText("hello");
        Expect(textFile.HasText(), "HasText() after SetText()");
        ExpectEqual(textFile.GetText(), "hello", "GetText() returns the set text");
        ExpectEqual(textFile.Save(path), Error.Ok, "TextFile Save() to .txt");
        var loaded = new TextFile();
        ExpectEqual(loaded.Load(path), Error.Ok, "TextFile Load() of the .txt");
        ExpectEqual(loaded.GetText(), "hello", "Load() reads the saved text");
    }

    private void TestDataFileText()
    {
        var j = new Json();
        j.Data = new Dictionary { { "a", 1 } };
        string text = Json.Stringify(j.Data, "\t");
        Variant parsed = Json.ParseString(text);
        ExpectEqual((double)((Dictionary)parsed)["a"], 1.0, "the text of Json.Stringify() parses back");
        string path = Root + "tf_data.json";
        ExpectEqual(ResourceSaver.Save(j, path), Error.Ok, "ResourceSaver.Save() of Json to .json");
        ExpectEqual(FileAccess.GetFileAsString(path).StripEdges(), "{\n\t\"a\": 1\n}", "a saved .json is indented with tabs");
        var empty = new Json();
        ExpectEqual(ResourceSaver.Save(empty, Root + "tf_null.json"), Error.Ok, "ResourceSaver.Save() of a Json without data");
        ExpectEqual(FileAccess.GetFileAsString(Root + "tf_null.json").StripEdges(), "null", "a Json without data saves null");
        var loaded = GD.Load<Json>(path);
        Expect(loaded != null && !(((GodotObject)loaded) is TextFile), "Load() of a .json gives a Json and no TextFile");
        ExpectEqual((double)loaded.Data.AsGodotDictionary()["a"], 1.0, "the loaded data is read");
        var again = new Json();
        ExpectEqual(again.Parse("{\"a\": ", true), Error.ParseError, "Parse() of broken text returns an error");
        ExpectEqual(again.Parse("{\"b\": 2}", true), Error.Ok, "a later good Parse() returns Ok");
        ExpectEqual(again.GetParsedText(), "{\"b\": 2}", "GetParsedText() returns the kept text");
    }

    private void TestExtensionRule()
    {
        var t = new TextFile();
        t.SetText("x");
        // The console error of this check is expected: ResourceSaver refuses the .tres extension for a text file class.
        ExpectEqual(ResourceSaver.Save(t, Root + "tf_test.tres"), Error.FileUnrecognized, "ResourceSaver.Save() of TextFile to .tres fails");
    }

    private static void WriteBytes(string path, byte[] bytes)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        file.StoreBuffer(bytes);
    }

    // Console errors of this check are expected: the refused load and the two refused saves are reported.
    private void TestInvalidUtf8()
    {
        string path = Root + "tf_latin1.md";
        string other = Root + "tf_latin1_other.md";
        byte[] bytes = { 0x43, 0x61, 0x66, 0xE9, 0x0A }; // "Caf" + 0xE9 (latin-1 e-acute) + newline
        WriteBytes(path, bytes);
        var file = new TextFile();
        Expect(file.Load(path) != Error.Ok, "TextFile.Load() of a .md that is not UTF-8 gives an error");
        Expect(file.GetErrorMessage() != "", "the error message is set");
        ExpectEqual(file.Save(path), Error.FileCantWrite, "Save() to the same path is refused");
        Expect(FileAccess.GetFileAsBytes(path).SequenceEqual(bytes), "the bytes stay after the refused save");
        file.SetText("new");
        ExpectEqual(file.Save(path), Error.FileCantWrite, "Save() after SetText() is refused too");
        Expect(FileAccess.GetFileAsBytes(path).SequenceEqual(bytes), "the bytes stay after the refused save with a text");
        ExpectEqual(file.Save(other), Error.Ok, "Save() to another path works");
        ExpectEqual(FileAccess.GetFileAsString(other), "new", "the other path holds the text");
        WriteBytes(path, "Cafe\n".ToUtf8Buffer());
        ExpectEqual(file.Load(path), Error.Ok, "Load() of the file after it is UTF-8");
        ExpectEqual(file.Save(path), Error.Ok, "Save() works after Load() read the file");
        DirAccess.RemoveAbsolute(path);
        DirAccess.RemoveAbsolute(other);
    }

    private void TestByteOrderMark()
    {
        string path = Root + "tf_bom.md";
        byte[] bytes = { 0xEF, 0xBB, 0xBF, (byte)'#', (byte)' ', (byte)'T', (byte)'\n' };
        WriteBytes(path, bytes);
        var file = new TextFile();
        ExpectEqual(file.Load(path), Error.Ok, "Load() of a .md with a byte order mark");
        ExpectEqual(file.GetText(), "# T\n", "GetText() does not show the byte order mark");
        ExpectEqual(file.Save(path), Error.Ok, "Save() of the .md");
        Expect(FileAccess.GetFileAsBytes(path).SequenceEqual(bytes), "the byte order mark is kept on save");
        DirAccess.RemoveAbsolute(path);
    }

    private void TestScriptClassRoundTrip()
    {
        var item = new TextFilesItemCs { ItemName = "sword", Count = 3, Weight = 2.0f };
        string text = JsonSerializer.Serialize(item, null);
        var copy = JsonDeserializer.Deserialize(text, "TextFilesItemCs").As<TextFilesItemCs>();
        Expect(copy != null, "Deserialize() with the type hint gives a TextFilesItemCs");
        ExpectEqual(copy.ItemName, "sword", "round trip keeps ItemName");
        ExpectEqual(copy.Count, 3, "round trip keeps Count");
        ExpectEqual(copy.Weight, 2.0f, "round trip keeps Weight");
        ExpectEqual(copy.Get(TextFilesItemCs.PropertyName.Count).VariantType, Variant.Type.Int, "Count stays an int");
        ExpectEqual(copy.Get(TextFilesItemCs.PropertyName.Weight).VariantType, Variant.Type.Float, "Weight stays a float");
    }

    private void TestIntAndFloat()
    {
        Variant data = Json.ParseString("{\"n\": 3}");
        ExpectEqual(((Dictionary)data)["n"].VariantType, Variant.Type.Float, "ParseString() without a type hint gives a float");
    }

    private void Cleanup()
    {
        foreach (string name in new[] { "tf_test.txt", "tf_data.json", "tf_null.json" })
        {
            DirAccess.RemoveAbsolute(Root + name);
        }
    }
}
