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
    private const string QuestPath = "user://royal_sword.tres";

    /// <summary>REQ-1: what I want, and what the guide must name for it.</summary>
    private static readonly Dictionary<string, string> Cases = new()
    {
        ["Things that need other things: skills, quests, technologies, recipes"] = "A data file",
        ["A story that goes on step by step, waits and branches"] = "[[Class-FlowGraph]]",
        ["The cheapest way on a map without positions"] = "`AStar2D` with your own costs",
        ["Roads drawn in a 2D scene"] = "[[Class-PathGraph2D]]",
        ["Ways on painted tiles"] = "(Tile-Map-Pathfinding)",
    };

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
        TestWhatToTake();
        TestMissing();
        TestOpen();
        TestQuestList();
        TestRecipe();
        TestCircle();
        TestWrongId();
        TestFields();
        TestFiles();
        TestQuestSteps();
        TestStarMap();
        ExpectEqual(_errors.Take(), "", "no other error in the console");
        OS.RemoveLogger(_errors);
        return Task.CompletedTask;
    }

    // what_to_take.md is the section "What to take" of the guide, unchanged.
    private void TestWhatToTake()
    {
        var rows = new Dictionary<string, string>();
        foreach (string line in FileAccess.GetFileAsString("res://resources/what_to_take.md").Split('\n'))
        {
            if (line.StartsWith("| "))
            {
                string[] cells = line.Split('|');
                rows[cells[1].Trim()] = cells[2].Trim();
            }
        }
        rows.Remove("You want");
        ExpectEqual(Join(rows.Keys), Join(Cases.Keys), "REQ-1: the guide has one row for each case");
        foreach ((string want, string take) in Cases)
        {
            Expect(rows.GetValueOrDefault(want, "").Contains(take), $"REQ-1: {want}: take {take}");
        }
        foreach (string type in new[] { "FlowGraph", "AStar2D", "PathGraph2D" })
        {
            Expect(ClassDB.ClassExists(type), $"REQ-1: the engine has the named class {type}");
        }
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
        ExpectEqual(GetFields<Jump>(), "From: String, To: String, Fuel: Single", "REQ-11: a Jump names its planets by id");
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

    private void TestQuestSteps()
    {
        var steps = new List<string>();
        var ends = new List<long>();
        var playback = new FlowGraphPlayback();
        playback.NodeWaiting += (_, node) => steps.Add($"{((QuestStepCs)node).Text} {Join(((QuestStepCs)node).Exits)}");
        playback.Finished += ends.Add;
        playback.Start(GD.Load<FlowGraph>("res://resources/royal_sword_cs.tres"));
        ExpectEqual(Join(steps), "Find the sword done", "REQ-5: the quest waits at its first step");
        playback.AdvanceToExit("done");
        ExpectEqual(Join(steps), "Find the sword done, Who gets the sword? king, thief", "REQ-5: then at the step with two exits");
        playback.AdvanceToExit("king");
        ExpectEqual(Join(ends), "3", "REQ-5: king leads to the end of the king");

        playback.Start(GD.Load<FlowGraph>("res://resources/royal_sword_cs.tres"));
        playback.AdvanceToExit("done");
        ExpectEqual(ResourceSaver.Save(playback.GetState(), QuestPath), Error.Ok, "REQ-5: save the quest");
        steps.Clear();
        ends.Clear();
        var loaded = new FlowGraphPlayback();
        loaded.NodeWaiting += (_, node) => steps.Add($"{((QuestStepCs)node).Text} {Join(((QuestStepCs)node).Exits)}");
        loaded.Finished += ends.Add;
        ExpectEqual(loaded.SetState(ResourceLoader.Load<FlowGraphState>(QuestPath, "", ResourceLoader.CacheMode.Ignore)), Error.Ok, "REQ-5: load the quest into a new playback");
        ExpectEqual(Join(steps), "Who gets the sword? king, thief", "REQ-5: the loaded quest waits at the same step");
        loaded.AdvanceToExit("thief");
        ExpectEqual(Join(ends), "4", "REQ-5: thief leads to the end of the thief");
        DirAccess.RemoveAbsolute(QuestPath);
    }

    private void TestStarMap()
    {
        var jumps = new Godot.Collections.Array<Jump>();
        JsonDeserializer.DeserializeFromFileInto("res://resources/jumps.json", jumps);
        var map = new StarMap();
        foreach (Jump jump in jumps)
        {
            map.AddJump(jump.From, jump.To, jump.Fuel);
        }
        ExpectEqual(Join(map.GetRoute("Sol", "Deneb")), "Sol, Vega, Rigel, Deneb", "REQ-7: three cheap jumps win against two expensive ones");
        map.RemoveJump("Vega", "Rigel");
        ExpectEqual(Join(map.GetRoute("Sol", "Deneb")), "Sol, Altair, Deneb", "REQ-7: another way after a gate is closed");
        map.RemoveJump("Altair", "Deneb");
        ExpectEqual(Join(map.GetRoute("Sol", "Deneb")), "", "REQ-8: no way is left");
        ExpectEqual(Join(map.GetRoute("Sol", "Mars")), "", "REQ-8: a planet that is not on the map");
        ExpectEqual(_errors.Take(), "", "REQ-8: no error without a way");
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
