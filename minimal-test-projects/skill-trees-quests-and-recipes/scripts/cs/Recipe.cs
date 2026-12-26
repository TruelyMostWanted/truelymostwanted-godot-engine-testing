// Recipe.cs
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class Recipe : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public Godot.Collections.Dictionary<string, int> Materials { get; set; } = new();

    /// <summary>How much of everything the item takes. The keys of recipes are the ids of the items.</summary>
    public static Dictionary<string, int> GetAmounts(Dictionary<string, Recipe> recipes, string id, int count = 1)
    {
        var amounts = new Dictionary<string, int> { [id] = count };
        List<string> order = Needs.GetMissing(needs: GetNeeds(recipes: recipes), goal: id, done: []);
        order.Reverse();
        foreach (string item in order)
        {
            foreach ((string material, int amount) in recipes[item].Materials)
            {
                amounts[material] = amounts.GetValueOrDefault(key: material) + amounts[item] * amount;
            }
        }
        return amounts;
    }

    public static Dictionary<string, string[]> GetNeeds(Dictionary<string, Recipe> recipes)
    {
        return recipes.ToDictionary(keySelector: pair => pair.Key, elementSelector: pair => pair.Value.Materials.Keys.ToArray());
    }
}
