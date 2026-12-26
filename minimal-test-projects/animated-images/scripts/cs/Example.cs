using System;
using Godot;

namespace TruelyInteractive.AnimatedImages;

/// <summary>Minimal example of Animated Images: the snippets of the wiki guide, in order, in one small game. Enter lets
/// the explosion go off, Escape opens the pause menu. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node
{
    private const string Resources = "res://animated-images/resources/";

    public override async void _Ready()
    {
        // Show it
        GetNode<Sprite2D>(path: "CampFire").Texture = GD.Load<Texture2D>(path: "res://animated-images/resources/fire.gif");
        GetNode<Sprite3D>(path: "Sign/Fire").Texture = GetNode<Sprite2D>(path: "CampFire").Texture;

        // Control it
        AnimatedImageTexture fire = GD.Load<AnimatedImageTexture>(path: "res://animated-images/resources/fire.gif");
        fire.SpeedScale = 0.5f;
        fire.Paused = true;         // holds the frame
        fire.Paused = false;        // goes on
        fire.CurrentFrame = 3;
        fire.Restart();

        // Keep it moving in the pause menu
        AnimatedImageTexture circle = GD.Load<AnimatedImageTexture>(path: "res://animated-images/resources/loading.gif");
        circle.Clock = "always";
        GetNode<TextureRect>(path: "PauseMenu/Panel/Box/Circle").Texture = circle;

        // Many enemies
        AnimatedSprite2D enemy = GetNode<AnimatedSprite2D>(path: "Enemy");
        enemy.SpriteFrames = GD.Load<SpriteFrames>(path: "res://animated-images/resources/enemy_walk.gif");
        enemy.Play(name: "default");

        // Look into it
        AnimatedImage image = GD.Load<AnimatedImageTexture>(path: "res://animated-images/resources/fire.gif").AnimatedImage;
        GD.Print(image.GetSize(), " ", image.GetFrameCount());
        Image still = image.GetFrameImage(frame: 0);
        still.SavePng(path: "user://fire_still.png");

        // Example: the chat gets its pictures, here from the disk instead of a server. The one for Ben is still on its way.
        byte[] wave = FileAccess.GetFileAsBytes(path: Resources + "wave.gif");
        Receive(message: "Ada", body: wave);
        if (DisplayServer.GetName() != "headless")
        {
            Receive(message: "Cleo", body: wave[..100]); // Broken, so it prints an error.
            return;
        }

        Explode();
        await ToSignal(source: GetNode(path: "Explosion"), signal: Node.SignalName.TreeExited);
        GD.Print("The explosion is over.");
        GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(action: "ui_accept") && HasNode(path: "Explosion"))
        {
            Explode();
        }
        else if (@event.IsActionPressed(action: "ui_cancel"))
        {
            GetTree().Paused = !GetTree().Paused;
            GetNode<CanvasLayer>(path: "PauseMenu").Visible = GetTree().Paused;
        }
    }

    // Play it once
    private void Explode()
    {
        Sprite2D sprite = GetNode<Sprite2D>(path: "Explosion");
        AnimatedImageTexture explosion = (AnimatedImageTexture)GD.Load<AnimatedImageTexture>(path: "res://animated-images/resources/explosion.gif").Duplicate();
        explosion.LoopMode = AnimatedImageTexture.LoopModeEnum.Once;
        explosion.Finished += sprite.QueueFree;
        sprite.Texture = explosion;
    }

    /// <summary>What the request of a message does when the picture has arrived.</summary>
    private void Receive(string message, byte[] body)
    {
        HttpRequest request = GetNode<HttpRequest>(path: $"Chat/{message}/Request");
        request.EmitSignal(HttpRequest.SignalName.RequestCompleted, (long)HttpRequest.Result.Success, 200L, Array.Empty<string>(), body);
    }
}
