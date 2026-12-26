using System.Collections.Generic;
using System.Linq;
using Godot;

namespace TruelyInteractive.SkillTreesQuestsAndRecipes;

// The folder flow-graph-playback has a namespace with the same name.
using FlowGraphPlayback = Godot.FlowGraphPlayback;

/// <summary>Minimal example of Skill Trees Quests And Recipes: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    private readonly FlowGraphPlayback _playback = new();

    public override void _Ready()
    {
        // Skill tree
        Dictionary<string, string[]> skills = LoadNeeds(path: "res://skill-trees-quests-and-recipes/data/skills.json");
        List<string> learned = ["strike"];
        GD.Print("Missing for Fortress: ", string.Join(separator: ", ", values: Needs.GetMissing(needs: skills, goal: "fortress", done: learned)));
        GD.Print("Skills to learn now: ", string.Join(separator: ", ", values: Needs.GetOpen(needs: skills, done: learned)));

        // Which quests are open
        Dictionary<string, string[]> quests = LoadNeeds(path: "res://skill-trees-quests-and-recipes/data/quests.json");
        GD.Print("Open after the sword: ", string.Join(separator: ", ", values: Needs.GetOpen(needs: quests, done: ["find_sword"])));
        GD.Print("Open after sword and tournament: ", string.Join(separator: ", ", values: Needs.GetOpen(needs: quests, done: ["find_sword", "win_tournament"])));

        // Steps inside one quest
        _playback.NodeWaiting += OnStep;
        _playback.Finished += OnFinished;
        _playback.Start(graph: GD.Load<FlowGraph>(path: "res://skill-trees-quests-and-recipes/data/royal_sword_cs.tres"));
        _playback.AdvanceToExit(port: "done"); // The sword is found.

        // Save the quest
        ResourceSaver.Save(resource: _playback.GetState(), path: "user://royal_sword.tres");
        _playback.SetState(state: GD.Load<FlowGraphState>(path: "user://royal_sword.tres"));
        _playback.AdvanceToExit(port: "thief");
        DirAccess.RemoveAbsolute(path: "user://royal_sword.tres");

        // Crafting recipe
        var list = new Godot.Collections.Array<Recipe>();
        JsonDeserializer.DeserializeFromFileInto(path: "res://skill-trees-quests-and-recipes/data/recipes.json", target: list);
        Dictionary<string, Recipe> recipes = list.ToDictionary(keySelector: recipe => recipe.Id);
        GD.Print("Mistake in the recipes: ", Needs.FindMistake(needs: Recipe.GetNeeds(recipes: recipes))); // Nothing, all is well.
        foreach ((string item, int amount) in Recipe.GetAmounts(recipes: recipes, id: "sword", count: 2))
        {
            GD.Print("Two swords take ", item, ": ", amount);
        }
        GD.Print("Order of the work: ", string.Join(separator: ", ", values: Needs.GetMissing(needs: Recipe.GetNeeds(recipes: recipes), goal: "sword", done: [])));

        // Star map
        var jumps = new Godot.Collections.Array<Jump>();
        JsonDeserializer.DeserializeFromFileInto(path: "res://skill-trees-quests-and-recipes/data/jumps.json", target: jumps);
        var map = new StarMap();
        foreach (Jump jump in jumps)
        {
            map.AddJump(from: jump.From, to: jump.To, fuel: jump.Fuel);
        }
        GD.Print("Cheapest way: ", string.Join(separator: ", ", values: map.GetRoute(from: "Sol", to: "Deneb")));
        map.RemoveJump(from: "Vega", to: "Rigel"); // A closed gate, the file stays as it is.
        GD.Print("Way with the closed gate: ", string.Join(separator: ", ", values: map.GetRoute(from: "Sol", to: "Deneb")));

        // When something goes wrong
        GD.Print("A circle: ", Needs.FindMistake(needs: new() { ["strike"] = ["charge"], ["charge"] = ["strike"] }));
        GD.Print("A wrong id: ", Needs.FindMistake(needs: new() { ["fortress"] = ["chrage"] }));
        GetTree().Quit();
    }

    // The shared script: load a file and check it at once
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

    private void OnStep(long nodeId, FlowNode node)
    {
        var step = (QuestStepCs)node;
        GD.Print("Quest step: ", step.Text, " ", string.Join(separator: ", ", value: step.Exits));
    }

    private void OnFinished(long endNodeId)
    {
        GD.Print("The quest is over.");
    }
}
