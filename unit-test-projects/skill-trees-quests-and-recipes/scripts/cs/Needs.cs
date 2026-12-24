// Needs.cs
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Every method takes a table: the id of an entry -> the ids it needs.</summary>
public static class Needs
{
    private const int MaxSteps = 300; // Much deeper tables would crash, as the methods call themselves.

    /// <summary>Everything that is missing for the goal, the goal included, in an order that works.</summary>
    public static List<string> GetMissing(Dictionary<string, string[]> needs, string goal, ICollection<string> done)
    {
        var order = new List<string>();
        Collect(needs: needs, id: goal, done: done, seen: [], order: order);
        return order;
    }

    /// <summary>Everything that is not done yet, but has all it needs.</summary>
    public static List<string> GetOpen(Dictionary<string, string[]> needs, ICollection<string> done)
    {
        var open = new List<string>();
        foreach ((string id, string[] itsNeeds) in needs)
        {
            if (!done.Contains(item: id) && itsNeeds.All(predicate: done.Contains))
            {
                open.Add(item: id);
            }
        }
        return open;
    }

    /// <summary>The first mistake in the table as a text: an id that does not exist, or a circle. Empty if all is well.</summary>
    public static string FindMistake(Dictionary<string, string[]> needs)
    {
        var isChecked = new Dictionary<string, int>();
        foreach (string id in needs.Keys)
        {
            string mistake = Check(needs: needs, id: id, way: [], isChecked: isChecked);
            if (mistake != "")
            {
                return mistake;
            }
        }
        return "";
    }

    private static void Collect(Dictionary<string, string[]> needs, string id, ICollection<string> done, HashSet<string> seen, List<string> order)
    {
        if (done.Contains(item: id) || !needs.ContainsKey(key: id) || !seen.Add(item: id))
        {
            return;
        }
        foreach (string need in needs[id])
        {
            Collect(needs: needs, id: need, done: done, seen: seen, order: order);
        }
        order.Add(item: id);
    }

    private static string Check(Dictionary<string, string[]> needs, string id, List<string> way, Dictionary<string, int> isChecked)
    {
        if (way.Contains(item: id))
        {
            return "Circle: " + string.Join(separator: " -> ", values: way.Skip(count: way.IndexOf(item: id)).Append(element: id));
        }
        if (isChecked.ContainsKey(key: id))
        {
            return "";
        }
        if (!needs.ContainsKey(key: id))
        {
            return $"{way.Last()} needs {id}, which does not exist.";
        }
        if (way.Count == MaxSteps)
        {
            return $"{way[0]} is more than {MaxSteps} steps deep.";
        }
        int steps = 1;
        foreach (string need in needs[id])
        {
            string mistake = Check(needs: needs, id: need, way: [.. way, id], isChecked: isChecked);
            if (mistake != "")
            {
                return mistake;
            }
            steps = Math.Max(val1: steps, val2: isChecked[need] + 1);
        }
        if (steps > MaxSteps)
        {
            return $"{id} is more than {MaxSteps} steps deep.";
        }
        isChecked[id] = steps;
        return "";
    }
}
