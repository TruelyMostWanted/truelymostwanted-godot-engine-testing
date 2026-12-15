using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.TextFilesFormat;

/// <summary>Full API test of Text Files: the TextFile class, Godot's Json as a text file, the extension rule and script-class round trips through the Json module. Same tests as scripts/gd/Test.gd.</summary>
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
        TestScriptClassRoundTrip();
        TestIntAndFloat();
        Cleanup();
        return Task.CompletedTask;
    }

    private void TestClassTree()
    {
        var json = new Json();
        Expect(json is TextFile, "Json is a TextFile");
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
        Expect(j.HasText(), "HasText() of a data file after Data set without parse");
        Expect(j.GetText() != "", "GetText() of a data file after Data set is not empty");
        Variant parsed = Json.ParseString(j.GetText());
        ExpectEqual((double)((Dictionary)parsed)["a"], 1.0, "the text of Data parses back");
    }

    private void TestExtensionRule()
    {
        var j = new Json();
        j.Data = new Dictionary { { "a", 1 } };
        // The console error of this check is expected: ResourceSaver refuses the .tres extension for a text file class.
        ExpectEqual(ResourceSaver.Save(j, Root + "tf_test.tres"), Error.FileUnrecognized, "ResourceSaver.Save() of Json to .tres fails");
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
        DirAccess.RemoveAbsolute(Root + "tf_test.txt");
    }
}
