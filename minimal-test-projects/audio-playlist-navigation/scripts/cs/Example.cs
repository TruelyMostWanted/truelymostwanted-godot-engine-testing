using Godot;

namespace TruelyInteractive.AudioPlaylistNavigation;

/// <summary>
/// Minimal example of Audio Playlist Navigation: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// Step 1 is the scene: Music plays resources/radio.tres. With a window the radio stays open.
/// </summary>
public partial class Example : VBoxContainer
{
    private AudioStreamPlayer _music;
    private AudioStreamPlaylist _songs;

    // Step 2: go forward and back.
    public override async void _Ready()
    {
        _music = GetNode<AudioStreamPlayer>(path: "Music");
        _songs = (AudioStreamPlaylist)_music.Stream;
        GetNode<Button>(path: "Next").Pressed += () => _music.PlayNextTrack();
        GetNode<Button>(path: "Previous").Pressed += () => _music.PlayPreviousTrack();
        GetNode<Button>(path: "Restart").Pressed += () => _music.RestartTrack();
        GetNode<Button>(path: "Finish").Pressed += () => _music.FinishTrack();
        _music.TrackChanged += OnTrackChanged;
        FillSongs();

        // Without a window: press Next, click a song, switch all radios, then quit.
        if (DisplayServer.GetName() == "headless")
        {
            await ToSignal(_music, AudioStreamPlayer.SignalName.TrackChanged);
            GD.Print("Playing: ", GetNode<Label>(path: "Title").Text);
            GetNode<Button>(path: "Next").EmitSignal(BaseButton.SignalName.Pressed);
            await ToSignal(_music, AudioStreamPlayer.SignalName.TrackChanged);
            GD.Print("After Next: ", GetNode<Label>(path: "Title").Text);
            GetNode<ItemList>(path: "Songs").EmitSignal(ItemList.SignalName.ItemSelected, 3);
            await ToSignal(_music, AudioStreamPlayer.SignalName.TrackChanged);
            GD.Print("After the click: ", GetNode<Label>(path: "Title").Text);
            OnStationSwitched();
            GetTree().Quit();
        }
    }

    private void OnTrackChanged(long index, AudioStream stream)
    {
        GetNode<Label>(path: "Title").Text = _songs.GetStreamName(index: (int)index);
        GetNode<ItemList>(path: "Songs").Select((int)index);
    }

    // Step 3: let the player choose a song.
    public void FillSongs()
    {
        var list = GetNode<ItemList>(path: "Songs");
        for (int i = 0; i < _songs.Streams.Count; i++)
        {
            list.AddItem(text: _songs.GetStreamName(index: i));
        }
        list.ItemSelected += index => _music.PlayTrack(index: (int)index);
    }

    // Step 6: reach all radios at once.
    private void OnStationSwitched()
    {
        AudioStreamPlayerServer.PlayNextTrack(pattern: "*/Radio");
    }
}
