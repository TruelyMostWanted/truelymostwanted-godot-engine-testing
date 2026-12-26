using Godot;

namespace TruelyInteractive.VideoPlaylists;

/// <summary>
/// Example of Video Playlists: steps 1 and 2 of the wiki guide. Three films play as an intro, any key goes to the next one.
/// Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Control
{
    /// <summary>Turn it on to play the list that the script makes, instead of the file intro.tres.</summary>
    [Export] public bool IsListFromScript { get; set; }

    private VideoStreamPlayer _player;

    // 1. Put the films in a list
    public void PlayExtras()
    {
        var extras = new VideoStreamPlaylist();
        extras.AddStream(stream: GD.Load<VideoStream>(path: "res://video-playlists/resources/studio.webm"));
        extras.AddStream(stream: GD.Load<VideoStream>(path: "res://video-playlists/resources/story.ogv"));
        extras.Loop = false; // Play them once.
        var player = GetNode<VideoStreamPlayer>(path: "Player");
        player.Stream = extras;
        player.Play();
    }

    // 2. Skip a film with a key
    public override void _Ready()
    {
        _player = GetNode<VideoStreamPlayer>(path: "Player");
        _player.Finished += OpenMenu;
        _player.TrackChanged += OnTrackChanged;
        if (IsListFromScript)
        {
            PlayExtras();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event.IsPressed() && !@event.IsEcho())
        {
            _player.PlayNextTrack();
        }
    }

    private void OnTrackChanged(long index, VideoStream stream)
    {
        GetNode<Label>(path: "SkipHint").Visible = index > 0;
    }

    private void OpenMenu()
    {
        GetTree().ChangeSceneToFile(path: "res://video-playlists/scenes/menu.tscn");
    }
}
