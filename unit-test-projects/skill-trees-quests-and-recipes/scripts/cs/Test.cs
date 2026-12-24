using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.SkillTreesQuestsAndRecipes;

/// <summary>Test of Skill Trees Quests And Recipes: one check per requirement of #960, with the scripts of the wiki guide. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string EditedPath = "user://skills_edited.json";

    private readonly ErrorLog _errors = new();

    /// <summary>Writes down the errors, so that a test can expect exactly the ones it causes.</summary>
    private partial class ErrorLog : Logger
    {
        private List<string> _lines = [];

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            _lines.Add(rationale == "" ? code : rationale);
        }

        /// <summary>The errors since the last call, one per line.</summary>
        public string Take()
        {
            string taken = string.Join("\n", _lines);
            _lines = [];
            return taken;
        }
    }

    protected override Task RunTests()
    {
        OS.AddLogger(_errors);
        TestMissing();
        TestOpen();
        TestQuestList();
        TestRecipe();
        TestCircle();
        TestWrongId();
        TestFields();
        TestFiles();
        ExpectEqual(_errors.Take(), "", "no other error in the console");
        OS.RemoveLogger(_errors);
        return Task.CompletedTask;
    }

    private void TestMissing()
    {
        Dictionary<string, string[]> skills = LoadNeeds("res://resources/skills.json");
        ExpectEqual(Join(Needs.GetMissing(skills, "fortress", [])), "strike, charge, block, fortress", "REQ-2: everything for Fortress, in an order that works");
        ExpectEqual(Join(Needs.GetMissing(skills, "fortress", ["strike"])), "charge, block, fortress", "REQ-2: without the learned Strike");
        ExpectEqual(Join(Needs.GetMissing(skills, "strike", ["strike"])), "", "REQ-2: nothing is missing for a learned skill");
    }

    private void TestOpen()
    {
        Dictionary<string, string[]> skills = LoadNeeds("res://resources/skills.json");
        ExpectEqual(Join(Needs.GetOpen(skills, [])), "strike, block", "REQ-3: a new player can learn Strike and Block");
        ExpectEqual(Join(Needs.GetOpen(skills, ["strike"])), "block, charge", "REQ-3: Strike opens Charge");
        ExpectEqual(Join(Needs.GetOpen(skills, ["strike", "block", "charge", "fortress"])), "", "REQ-3: nothing is left to learn");
    }

    private void TestQuestList()
    {
        Dictionary<string, string[]> quests = LoadNeeds("res://resources/quests.json");
        ExpectEqual(Join(Needs.GetOpen(quests, ["find_sword"])), "win_tournament", "REQ-4: one of two quests does not open the coronation");
        ExpectEqual(Join(Needs.GetOpen(quests, ["find_sword", "win_tournament"])), "coronation", "REQ-4: both quests open the coronation");
    }

    private void TestRecipe()
    {
        var list = new Godot.Collections.Array<Recipe>();
        JsonDeserializer.DeserializeFromFileInto("res://resources/recipes.json", list);
        Dictionary<string, Recipe> recipes = list.ToDictionary(recipe => recipe.Id);
        Dictionary<string, string[]> needs = Recipe.GetNeeds(recipes);
        ExpectEqual(Needs.FindMistake(needs), "", "REQ-6: the recipes have no mistake");
        ExpectEqual(Join(Recipe.GetAmounts(recipes, "sword")), "[sword, 1], [iron, 2], [wood, 1], [ore, 6]", "REQ-6: one sword, down to the ore");
        ExpectEqual(Join(Recipe.GetAmounts(recipes, "sword", 2)), "[sword, 2], [iron, 4], [wood, 2], [ore, 12]", "REQ-6: two swords take twice as much");
        ExpectEqual(Join(Needs.GetMissing(needs, "sword", [])), "ore, iron, wood, sword", "REQ-6: the order of the work");
    }

    private void TestCircle()
    {
        ExpectEqual(LoadNeeds("res://resources/skills_circle.json").Count, 0, "REQ-9: a file with a circle counts as empty");
        ExpectEqual(_errors.Take(), "res://resources/skills_circle.json: Circle: strike -> charge -> strike", "REQ-9: one error names every entry of the circle");
        ExpectEqual(Needs.FindMistake(new() { ["a"] = ["b"], ["b"] = ["c"], ["c"] = ["b"] }), "Circle: b -> c -> b", "REQ-9: an entry in front of the circle is not named");
        var goalFirst = new Dictionary<string, string[]>();
        for (int i = 999; i > 0; i--)
        {
            goalFirst[$"{i}"] = [$"{i - 1}"];
        }
        goalFirst["0"] = [];
        ExpectEqual(Needs.FindMistake(goalFirst), "999 is more than 300 steps deep.", "REQ-9: 1,000 needs in a row, the goal first");
        var goalLast = new Dictionary<string, string[]> { ["0"] = [] };
        for (int i = 1; i < 1000; i++)
        {
            goalLast[$"{i}"] = [$"{i - 1}"];
        }
        ExpectEqual(Needs.FindMistake(goalLast), "300 is more than 300 steps deep.", "REQ-9: 1,000 needs in a row, the goal last");
        for (int i = 300; i < 1000; i++)
        {
            goalLast.Remove($"{i}");
        }
        ExpectEqual(Needs.FindMistake(goalLast), "", "REQ-9: 300 needs in a row are allowed");
        ExpectEqual(Needs.GetMissing(goalLast, "299", []).Count, 300, "REQ-9: and GetMissing() finds all of them");
    }

    private void TestWrongId()
    {
        ExpectEqual(LoadNeeds("res://resources/skills_wrong_id.json").Count, 0, "REQ-10: a file with a wrong id counts as empty");
        ExpectEqual(_errors.Take(), "res://resources/skills_wrong_id.json: fortress needs chrage, which does not exist.", "REQ-10: one error names the id and who needs it");
    }

    private void TestFields()
    {
        ExpectEqual(GetFields<Unlockable>(), "Id: String, Title: String, Needs: String[]", "REQ-11: an Unlockable needs others by id");
        ExpectEqual(GetFields<Recipe>(), "Id: String, Materials: Dictionary`2", "REQ-11: a Recipe names its materials by id");
        ExpectEqual(new Recipe().Materials.GetType().GetGenericArguments()[0], typeof(string), "REQ-11: the materials are ids");
    }

    private void TestFiles()
    {
        string text = FileAccess.GetFileAsString("res://resources/skills.json");
        string edited = text.Replace("[\"strike\"]", "[\"strike\", \"block\"]");
        using (FileAccess file = FileAccess.Open(EditedPath, FileAccess.ModeFlags.Write))
        {
            file.StoreString(edited);
        }
        ExpectEqual(Join(LoadNeeds(EditedPath)["charge"]), "strike, block", "REQ-12: a changed file changes the skill tree, without code");
        DirAccess.RemoveAbsolute(EditedPath);
    }

    private static string Join<T>(IEnumerable<T> values) => string.Join(", ", values);

    private static string GetFields<T>()
    {
        PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        return Join(properties.Select(property => $"{property.Name}: {property.PropertyType.Name}"));
    }

    // From the guide, "The shared script".
    private static Dictionary<string, string[]> LoadNeeds(string path)
    {
        var entries = new Godot.Collections.Array<Unlockable>();
        JsonDeserializer.DeserializeFromFileInto(path: path, target: entries);
        Dictionary<string, string[]> needs = entries.ToDictionary(keySelector: entry => entry.Id, elementSelector: entry => entry.Needs);
        string mistake = Needs.FindMistake(needs: needs);
        if (mistake != "")
        {
            GD.PushError($"{path}: {mistake}");
            return [];
        }
        return needs;
    }
}
