using Godot;

namespace TruelyInteractive.VideoPlaylists;

/// <summary>
/// Example of Video Playlists: step 3 of the wiki guide. A gallery with the four buttons of a music player.
/// The keys 1, 2 and 3 stand for a click on a title. Same as scripts/gd/Gallery.gd.
/// </summary>
public partial class Gallery : Control
{
    private VideoStreamPlayer _player;

    public override void _Ready() => _player = GetNode<VideoStreamPlayer>(path: "Player");

    // 3. Go forward, back, or to any film
    private void OnNextPressed() => _player.PlayNextTrack();

    private void OnPreviousPressed() => _player.PlayPreviousTrack();

    private void OnRestartPressed() => _player.RestartTrack();

    private void OnFinishPressed() => _player.FinishTrack();

    private void OnTitleSelected(long index) => _player.PlayTrack(index: (int)index);

    // Not in the guide: the title at the top, and the keys.
    private void OnTrackChanged(long index, VideoStream stream)
    {
        var films = (VideoStreamPlaylist)GetNode<VideoStreamPlayer>(path: "Player").Stream; // The first film starts before _Ready().
        GetNode<Label>(path: "Title").Text = $"{index + 1} / {films.Streams.Count} {films.GetStreamName(index: (int)index)}";
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        long index = ((InputEventKey)@event).Keycode - Key.Key1;
        if (@event.IsPressed() && !@event.IsEcho() && index >= 0 && index < ((VideoStreamPlaylist)_player.Stream).Streams.Count)
        {
            OnTitleSelected(index: index);
        }
    }
}
