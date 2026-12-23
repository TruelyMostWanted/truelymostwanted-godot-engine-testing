using Godot;

namespace TruelyInteractive.AudioBusMuteButton;

using AudioBusMuteButton = Godot.AudioBusMuteButton; // The namespace has the same name.

/// <summary>Minimal example of Audio Bus Mute Button: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.</summary>
public partial class Example : VBoxContainer
{
    // The bus layout of this project has no bus "Effects": added before the nodes of the menu enter the tree.
    public override void _EnterTree()
    {
        if (AudioServer.GetBusIndex("Effects") < 0)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, "Effects");
        }
    }

    public override void _Ready()
    {
        // 1. One button for all sound: the button in the corner of the scene, without a script

        // 2. A button next to a slider
        var volume = GetNode<AudioBusHSlider>(path: "Music/Volume");
        volume.BusName = "Music";
        volume.MuteOnZero = true;
        GetNode<AudioBusMuteButton>(path: "Music/Mute").BusName = "Music";

        // 3. React to a click
        GetNode<AudioBusMuteButton>(path: "Music/Mute").Toggled += OnMusicToggled;

        // 4. A key for it
        var key = new InputEventKey();
        key.Keycode = Key.M;
        var shortcut = new Shortcut();
        shortcut.Events = new Godot.Collections.Array { key };
        GetNode<AudioBusMuteButton>(path: "Music/Mute").Shortcut = shortcut;

        // 5. Own pictures and touch
        var mute = GetNode<AudioBusMuteButton>(path: "Music/Mute");
        mute.AddThemeIconOverride(name: "muted", texture: GD.Load<Texture2D>(path: "res://audio-bus-mute-button/ui/note_off.svg"));
        mute.AddThemeIconOverride(name: "unmuted", texture: GD.Load<Texture2D>(path: "res://audio-bus-mute-button/ui/note_on.svg"));
        mute.CustomMinimumSize = new Vector2(x: 44, y: 44);
        mute.ExpandIcon = true;

        // 6. Do not save it
        GetNode<AudioBusMuteButton>(path: "Music/Mute").Store = false;

        GD.Print("Music muted: ", mute.ButtonPressed);
        // With a window the menu stays open to try it.
        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
    }

    private void OnMusicToggled(bool muted)
    {
        GetNode<Label>(path: "Music/Title").Text = muted ? "Music (off)" : "Music";
    }
}
