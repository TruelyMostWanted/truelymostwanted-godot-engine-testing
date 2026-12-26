// StarMap.cs
using System.Collections.Generic;
using Godot;

/// <summary>Planets without positions. Only the fuel of the jumps counts.</summary>
public partial class StarMap : AStar2D
{
    private readonly List<string> _planets = [];
    private readonly Dictionary<(long, long), float> _fuel = [];

    public void AddJump(string from, string to, float fuel)
    {
        int a = GetOrAdd(planet: from);
        int b = GetOrAdd(planet: to);
        ConnectPoints(id: a, toId: b);
        _fuel[(a, b)] = fuel;
        _fuel[(b, a)] = fuel;
    }

    public void RemoveJump(string from, string to)
    {
        DisconnectPoints(id: _planets.IndexOf(item: from), toId: _planets.IndexOf(item: to));
    }

    /// <summary>The planets on the cheapest way. Empty if there is none.</summary>
    public List<string> GetRoute(string from, string to)
    {
        var route = new List<string>();
        if (_planets.Contains(item: from) && _planets.Contains(item: to))
        {
            foreach (long point in GetIdPath(fromId: _planets.IndexOf(item: from), toId: _planets.IndexOf(item: to)))
            {
                route.Add(item: _planets[(int)point]);
            }
        }
        return route;
    }

    private int GetOrAdd(string planet)
    {
        if (!_planets.Contains(item: planet))
        {
            _planets.Add(item: planet);
            AddPoint(id: _planets.Count - 1, position: Vector2.Zero);
        }
        return _planets.IndexOf(item: planet);
    }

    public override float _ComputeCost(long fromId, long toId)
    {
        return _fuel[(fromId, toId)];
    }

    public override float _EstimateCost(long fromId, long endId)
    {
        return 0.0f;
    }
}
