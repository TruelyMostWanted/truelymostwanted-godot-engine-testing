using Godot;
using Godot.Collections;

namespace TruelyInteractive.VideoTransitions;

/// <summary>
/// Minimal example of Video Transitions: the snippets of the wiki guide (steps 2, 3 and 6), in order. Same as scripts/gd/Example.gd.
/// Two TVs share one texture. The key E changes the channel.
/// </summary>
public partial class Example : Node3D
{
    // 2. Change the channel
    [Export] public VideoStreamPlayer Player { get; set; }
    [Export] public Array<VideoStream> Channels { get; set; } = [];

    private int _current;

    public override async void _Ready()
    {
        NextChannel();
        await Wait(seconds: 2.0);

        // Another transition in the call
        VideoStream news = Channels[2];
        _current = 2;
        Player.TransitionTo(stream: news, transition: GD.Load<VideoStreamTransition>(path: "res://video-transitions/resources/black.tres"));
        await Wait(seconds: 2.0);

        // 3. A list of its own for this TV
        Player.Transitions = GD.Load<VideoStreamTransitions>(path: "res://video-transitions/resources/tv_channels.tres");
        NextChannel();
        await Wait(seconds: 2.0);

        // 6. Know when it is done
        Player.TransitionFinished += OnTransitionFinished;
        NextChannel();
        await Wait(seconds: 2.0);
        NextChannel();
        await Wait(seconds: 2.0);
        GD.Print("Channel: ", GetNode<Label3D>(path: "ChannelName").Text);

        // In a window, the TV stays and waits for the key
        if (DisplayServer.GetName() == "headless")
            GetTree().Quit();
    }

    public void NextChannel()
    {
        _current = (_current + 1) % Channels.Count;
        Player.TransitionTo(stream: Channels[_current]);
    }

    private void OnTransitionFinished()
    {
        GetNode<Label3D>(path: "ChannelName").Text = Channels[_current].ResourcePath.GetFile();
    }

    private SignalAwaiter Wait(double seconds)
    {
        return ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);
    }
}
