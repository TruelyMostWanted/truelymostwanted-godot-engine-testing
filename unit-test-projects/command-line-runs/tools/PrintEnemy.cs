// tools/PrintEnemy.cs
using Godot;

public partial class PrintEnemy : SceneTree
{
    public override void _Initialize()
    {
        var enemy = new Enemy();
        GD.Print("Health: ", enemy.Health);
        Quit();
    }
}
