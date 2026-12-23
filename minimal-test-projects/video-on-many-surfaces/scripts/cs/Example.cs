using Godot;

namespace TruelyInteractive.VideoOnManySurfaces;

/// <summary>Minimal example of Video On Many Surfaces: the snippets of the wiki guide (steps 4 to 8), in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Node3D
{
    private VideoStreamPlayer _player;
    private DrawableTexture2D _screen = new();

    public override async void _Ready()
    {
        // 4. The same with a script
        _player = GetNode<VideoStreamPlayer>(path: "Player");
        _player.Stream = GD.Load<VideoStream>(path: "res://video-on-many-surfaces/resources/music.webm");
        _player.TargetTexture = _screen;
        var material = new StandardMaterial3D();
        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        material.AlbedoTexture = _screen;
        foreach (string tv in new[] { "TV1", "TV2", "TV3" })
            GetNode<MeshInstance3D>(path: tv).MaterialOverride = material;
        GetNode<Sprite2D>(path: "Billboard").Texture = _screen;
        GetNode<TextureRect>(path: "Menu/NowPlaying").Texture = _screen;
        _player.Play();
        GetNode<Button>(path: "Menu/NextSong").Pressed += ShowNextFilm;
        await Wait(seconds: 2.0);

        // 5. Show the next film
        ShowNextFilm();
        await Wait(seconds: 2.0);

        // 6. Use a screen with its own shape
        _screen.Setup(width: 1024, height: 1024, format: DrawableTexture2D.DrawableFormat.Rgba8, color: Colors.Transparent);
        await Wait(seconds: 2.0);

        // 7. Change the channel
        var news = GetNode<VideoStreamPlayer>(path: "News");
        news.TargetTexture = _screen;
        news.Play();
        _player.Paused = true;
        await Wait(seconds: 2.0);

        // Back to the music, so that it can come to its end
        news.Stop();
        _player.Paused = false;

        // 8. Far screens, and the end of the film
        _screen.SetUseMipmaps(mipmaps: true);
        _player.Loop = false;
        _player.Finished += () => GetNode<MeshInstance3D>(path: "TV1").Hide();

        // The film is 3 s long
        await Wait(seconds: 4.0);
        GD.Print("TV1 visible after the end: ", GetNode<MeshInstance3D>(path: "TV1").Visible);
        GetTree().Quit();
    }

    private void ShowNextFilm()
    {
        _player.Stream = GD.Load<VideoStream>(path: "res://video-on-many-surfaces/resources/next.webm");
        _player.Play();
    }

    private SignalAwaiter Wait(double seconds)
    {
        return ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);
    }
}
