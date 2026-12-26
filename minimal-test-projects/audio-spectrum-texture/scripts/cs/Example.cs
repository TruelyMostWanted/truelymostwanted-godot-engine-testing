using Godot;

namespace TruelyInteractive.AudioSpectrumTexture;

// The namespace of the folder has the name of the class.
using AudioSpectrumTexture = Godot.AudioSpectrumTexture;

/// <summary>
/// Minimal example of Audio Spectrum Texture: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// A menu, a radio with bars and an electric line, and a lamp. Step 1 stands in the scene.
/// A headless run draws no frames, so all pictures stay silent there.
/// </summary>
public partial class Example : Node3D
{
    private readonly AudioSpectrumTexture _bass = new AudioSpectrumTexture();
    private OmniLight3D _lamp;

    public override async void _Ready()
    {
        _lamp = GetNode<OmniLight3D>(path: "Lamp");

        // Step 2: The same in code
        var menuTexture = new AudioSpectrumTexture();
        menuTexture.Bus = "Music";
        menuTexture.Width = 32;
        var barsMaterial = (ShaderMaterial)GetNode<ColorRect>(path: "MainMenu/Bars").Material;
        barsMaterial.SetShaderParameter(param: "audio_texture", value: menuTexture);

        // The example presses Play by itself.
        var menu = GetNode<Control>(path: "MainMenu");
        var play = GetNode<Button>(path: "MainMenu/Buttons/Play");
        GetNode<Button>(path: "MainMenu/Buttons/Quit").Pressed += () => GetTree().Quit();
        GetTree().CreateTimer(timeSec: 3.0).Timeout += () => play.EmitSignal(signal: BaseButton.SignalName.Pressed);
        await ToSignal(source: play, signal: BaseButton.SignalName.Pressed);
        menu.Hide();

        // Step 3: A radio that shows only its own sound. It is still off: no bars, although the music plays.
        await Wait(seconds: 2.0);
        var radio = GetNode<AudioStreamPlayer3D>(path: "Radio/Player");
        radio.PlaybackType = AudioServer.PlaybackType.Stream; // On the web, samples give no data.
        radio.Play();
        await Wait(seconds: 3.0);

        // The listener goes 200 m away. The display moves the same.
        var farAway = GetNode<AudioListener3D>(path: "FarAway");
        farAway.MakeCurrent();
        await Wait(seconds: 3.0);
        farAway.ClearCurrent();

        // Step 4: An electric line for a voice
        var audioTexture = new AudioSpectrumTexture();
        audioTexture.SetPlayer(player: radio);
        audioTexture.Mode = AudioSpectrumTexture.DataMode.Waveform;
        audioTexture.Width = 256;
        audioTexture.WaveformLength = 0.02f;
        var line = GetNode<ColorRect>(path: "Radio/Screen/Line");
        ((ShaderMaterial)line.Material).SetShaderParameter(param: "audio_texture", value: audioTexture);
        GetNode<ColorRect>(path: "Radio/Screen/Bars").Hide();
        line.Show();
        GD.Print("The line shows the player: ", audioTexture.GetPlayer().Name);
        await Wait(seconds: 3.0);

        // Step 5: Tune the bars. They fall more slowly.
        menuTexture.FallTime = 0.8f;
        menu.Show();
        await Wait(seconds: 3.0);
        menu.Hide();

        // Step 6: A lamp that pulses with the bass
        _bass.Bus = "Music";
        _bass.Width = 1;
        _bass.MinFrequency = 40.0f;
        _bass.MaxFrequency = 120.0f;
        await Wait(seconds: 3.0);
        GD.Print("Energy of the lamp: ", _lamp.LightEnergy);
        GetTree().Quit();
    }

    public override void _Process(double delta)
    {
        _lamp.LightEnergy = 1.0f + 4.0f * _bass.GetImage().GetPixel(x: 0, y: 0).R;
    }

    private SignalAwaiter Wait(double seconds) => ToSignal(source: GetTree().CreateTimer(timeSec: seconds), signal: SceneTreeTimer.SignalName.Timeout);
}
