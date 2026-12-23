// units/Enemy.cs
using Godot;

[GlobalClass]
public partial class Enemy : RefCounted
{
    public int Health { get; set; } = 10;
}
