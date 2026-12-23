// units/Enemy.cs
using Godot;

// The guide has [GlobalClass] here. In this project enemy.gd already has the global name Enemy, and a name can be used only once.
public partial class Enemy : RefCounted
{
    public int Health { get; set; } = 10;
}
