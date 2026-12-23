using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AudioSpectrumTexture;

// The namespace of the folder has the name of the class.
using AudioSpectrumTexture = Godot.AudioSpectrumTexture;

/// <summary>
/// Full API test of Audio Spectrum Texture. Same tests as scripts/gd/Test.gd.
/// The tones are made in code. A headless run draws no frames by itself, so the test asks for them.
/// </summary>
public partial class Test : FeatureTest
{
    private const int MixRate = 44100;

    private readonly MessageRecorder _messages = new MessageRecorder();

    /// <summary>Keeps the errors and warnings, so that expected ones are checked and not ignored.</summary>
    public partial class MessageRecorder : Logger
    {
        private readonly object _lock = new object();

        public List<string> Errors { get; } = new List<string>();

        public List<string> Warnings { get; } = new List<string>();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            string text = string.IsNullOrEmpty(rationale) ? code : rationale;
            lock (_lock)
            {
                (errorType == (int)ErrorType.Warning ? Warnings : Errors).Add(text);
            }
        }
    }

    protected override async Task RunTests()
    {
        OS.AddLogger(_messages);
        AudioServer.AddBus();
        AudioServer.SetBusName(busIdx: 1, name: "Music");
        TestDefaults();
        TestWrongValues();
        TestSave();
        await TestBus();
        await TestPitch();
        await TestPlayers();
        await TestPlayerPath();
        await TestWaveform();
        await TestSides();
        await TestSpeed();
        await TestEveryFrame();
        await TestVolume();
        await TestSilence();
        await TestOtherThreads();
        await TestWrongSource();
        AudioServer.RemoveBus(index: 1);
        ExpectEqual(_messages.Errors.Count, 0, $"no other error: {string.Join(", ", _messages.Errors)}");
        ExpectEqual(_messages.Warnings.Count, 0, $"no other warning: {string.Join(", ", _messages.Warnings)}");
        OS.RemoveLogger(_messages);
    }

    /// <summary>A tone without an end. The frequency is a whole number, so the loop has no click.</summary>
    private static AudioStreamWav CreateTone(int frequency, float left = 1.0f, float right = 1.0f)
    {
        var data = new byte[MixRate * 4];
        for (int i = 0; i < MixRate; i++)
        {
            double wave = Math.Sin(Math.Tau * frequency * i / MixRate) * 32767.0;
            BitConverter.TryWriteBytes(data.AsSpan(i * 4), (short)(wave * left));
            BitConverter.TryWriteBytes(data.AsSpan(i * 4 + 2), (short)(wave * right));
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = MixRate,
            Stereo = true,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopEnd = MixRate,
            Data = data,
        };
    }

    /// <summary>The three players have no common class, so the shared settings go by name.</summary>
    private void PlayTone(Node player, int frequency)
    {
        player.Set("stream", CreateTone(frequency));
        player.Set("bus", "Music");
        AddChild(player);
        player.Call("play");
    }

    private AudioStreamPlayer PlayTone(int frequency)
    {
        var player = new AudioStreamPlayer();
        PlayTone(player, frequency);
        return player;
    }

    private async Task DrawFrame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (DisplayServer.GetName() == "headless")
        {
            RenderingServer.ForceDraw(swapBuffers: false);
        }
    }

    private async Task DrawSeconds(double seconds)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000.0);
        while (Time.GetTicksMsec() < end)
        {
            await DrawFrame();
        }
    }

    private static int GetLoudestPixel(AudioSpectrumTexture texture)
    {
        Image image = texture.GetImage();
        int loudest = 0;
        for (int x = 0; x < image.GetWidth(); x++)
        {
            if (image.GetPixel(x, 0).R > image.GetPixel(loudest, 0).R)
            {
                loudest = x;
            }
        }
        return loudest;
    }

    private static float GetLoudestValue(AudioSpectrumTexture texture)
        => texture.GetImage().GetPixel(GetLoudestPixel(texture), 0).R;

    /// <summary>Expects exactly one new error or warning with this text, and forgets it.</summary>
    private void ExpectMessage(List<string> messages, string text, string message)
    {
        Expect(messages.Count == 1 && messages[0].Contains(text), $"{message} (got {string.Join(", ", messages)})");
        messages.Clear();
    }

    private void TestDefaults()
    {
        var texture = new AudioSpectrumTexture();
        ExpectEqual(texture.Bus.ToString(), "Master", "default Bus");
        Expect(texture.PlayerPath.IsEmpty, "default PlayerPath");
        ExpectEqual(texture.Mode, AudioSpectrumTexture.DataMode.Spectrum, "default Mode");
        ExpectEqual(texture.Width, 64, "default Width");
        ExpectEqual(texture.FftSize, AudioEffectSpectrumAnalyzer.FftSizeEnum.Size1024, "default FftSize");
        ExpectEqual(texture.MinFrequency, 20.0f, "default MinFrequency");
        ExpectEqual(texture.MaxFrequency, 16000.0f, "default MaxFrequency");
        ExpectEqual(texture.MinDb, -60.0f, "default MinDb");
        ExpectEqual(texture.MaxDb, -6.0f, "default MaxDb");
        ExpectEqual(texture.RiseTime, 0.05f, "default RiseTime");
        ExpectEqual(texture.FallTime, 0.3f, "default FallTime");
        ExpectEqual(texture.WaveformLength, 0.02f, "default WaveformLength");
        ExpectEqual(texture.GetPlayer(), null, "no player by default");
        ExpectEqual(texture.GetHeight(), 1, "one pixel high");
        ExpectEqual((int)AudioSpectrumTexture.DataMode.Waveform, 1, "DataMode.Waveform");
        ExpectEqual(texture.GetImage().GetPixel(0, 0), new Color(0, 0, 0, 1), "silence before the first drawn frame");
    }

    private void TestWrongValues()
    {
        // Two wrong values for each setting: one error each, the old value stays.
        var wrongValues = new Dictionary<string, Variant[]>
        {
            ["mode"] = [-1, 2],
            ["width"] = [0, 4097],
            ["fft_size"] = [-1, 5],
            ["min_frequency"] = [0.0f, float.NaN],
            ["max_frequency"] = [-5.0f, float.PositiveInfinity],
            ["min_db"] = [float.NaN, float.PositiveInfinity],
            ["max_db"] = [float.NaN, float.PositiveInfinity],
            ["rise_time"] = [-0.1f, float.NaN],
            ["fall_time"] = [-0.1f, float.NaN],
            ["waveform_length"] = [0.0f, 0.3f],
        };
        var texture = new AudioSpectrumTexture();
        foreach ((string property, Variant[] values) in wrongValues)
        {
            double before = texture.Get(property).AsDouble();
            foreach (Variant value in values)
            {
                texture.Set(property, value);
            }
            ExpectEqual(texture.Get(property).AsDouble(), before, $"wrong values change nothing: {property}");
            ExpectEqual(_messages.Errors.Count, 2, $"one error for each wrong value: {property}");
            _messages.Errors.Clear();
        }

        var node = new Node();
        texture.SetPlayer(player: node);
        ExpectMessage(_messages.Errors, "AudioStreamPlayer", "SetPlayer() with another node gives an error");
        ExpectEqual(texture.GetPlayer(), null, "SetPlayer() with another node changes nothing");
        node.Free();
    }

    private void TestSave()
    {
        const string Path = "user://audio_spectrum_texture_cs.tres";
        var texture = new AudioSpectrumTexture
        {
            Bus = "Music",
            Mode = AudioSpectrumTexture.DataMode.Waveform,
            Width = 32,
            FftSize = AudioEffectSpectrumAnalyzer.FftSizeEnum.Size2048,
            MinFrequency = 40.0f,
            MaxFrequency = 120.0f,
            MinDb = -80.0f,
            MaxDb = -20.0f,
            RiseTime = 0.25f,
            FallTime = 0.5f,
            WaveformLength = 0.125f,
        };
        ExpectEqual(ResourceSaver.Save(texture, Path), Error.Ok, "save");
        var loaded = ResourceLoader.Load<AudioSpectrumTexture>(Path, cacheMode: ResourceLoader.CacheMode.Ignore);
        foreach (string property in new[] { "bus", "mode", "width", "fft_size", "min_frequency", "max_frequency", "min_db", "max_db", "rise_time", "fall_time", "waveform_length" })
        {
            ExpectEqual(loaded.Get(property).ToString(), texture.Get(property).ToString(), $"saved and loaded: {property}");
        }
        Expect(!FileAccess.GetFileAsString(Path).Contains("Image"), "the picture is not saved");
        DirAccess.RemoveAbsolute(Path);
    }

    private async Task TestBus()
    {
        AudioServer.AddBusEffect(busIdx: 1, effect: new AudioEffectCompressor());
        var texture = new AudioSpectrumTexture { Bus = "Music", Width = 32 };
        var other = new AudioSpectrumTexture { Bus = "Other" };
        AudioServer.AddBus();
        AudioServer.SetBusName(busIdx: 2, name: "Other");
        int changes = 0;
        texture.Changed += () => changes++;
        AudioStreamPlayer player = PlayTone(1000);
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.5f, "the bus is shown");
        ExpectEqual(GetLoudestValue(other), 0.0f, "a bus without sound is exactly 0");
        ExpectEqual(changes, 0, "a frame does not emit Changed");
        texture.Width = 16;
        ExpectEqual(changes, 1, "a new setting emits Changed");
        ExpectEqual(texture.GetImage().GetWidth(), 16, "the picture has the new width");
        ExpectEqual(AudioServer.BusCount, 3, "no bus is added");
        ExpectEqual(AudioServer.GetBusEffectCount(busIdx: 1), 1, "no effect is added to the bus");
        player.Free();
        // C# frees a resource later, so the texture must not lose its bus before.
        other.Dispose();
        AudioServer.RemoveBus(index: 2);
        AudioServer.RemoveBusEffect(busIdx: 1, effectIdx: 0);
    }

    private async Task TestPitch()
    {
        var texture = new AudioSpectrumTexture { Bus = "Music" };
        var bass = new AudioSpectrumTexture { Bus = "Music", Width = 1, MinFrequency = 40.0f, MaxFrequency = 120.0f };
        var pixels = new Dictionary<int, int>();
        foreach (int frequency in new[] { 80, 500, 1000, 2000, 8000 })
        {
            AudioStreamPlayer player = PlayTone(frequency);
            await DrawSeconds(0.8);
            pixels[frequency] = GetLoudestPixel(texture);
            if (frequency == 80)
            {
                Expect(GetLoudestValue(bass) > 0.9f, "a lamp can pulse with the bass");
            }
            else if (frequency == 8000)
            {
                Expect(GetLoudestValue(bass) < 0.1f, "a high tone is not in the bass");
            }
            player.Free();
        }
        Expect(pixels[80] < 20, $"a deep tone is left (pixel {pixels[80]})");
        Expect(pixels[8000] > 50, $"a high tone is right (pixel {pixels[8000]})");
        Expect(Math.Abs(pixels[1000] - pixels[500] - 7) <= 1, $"one octave is 6.6 pixels, from 500 Hz ({pixels[1000] - pixels[500]})");
        Expect(Math.Abs(pixels[2000] - pixels[1000] - 7) <= 1, $"one octave is 6.6 pixels, from 1000 Hz ({pixels[2000] - pixels[1000]})");
    }

    private async Task TestPlayers()
    {
        AudioStreamPlayer other = PlayTone(8000);
        var camera = new Camera3D();
        AddChild(camera);
        var farAway = new AudioStreamPlayer3D { Position = new Vector3(0, 0, -200) };
        foreach (Node player in new Node[] { new AudioStreamPlayer(), new AudioStreamPlayer2D(), farAway })
        {
            string name = player.GetClass();
            var texture = new AudioSpectrumTexture();
            texture.SetPlayer(player: player);
            PlayTone(player, 500);
            await DrawSeconds(0.8);
            ExpectEqual(texture.GetPlayer(), player, $"GetPlayer(): {name}");
            Expect(Math.Abs(GetLoudestPixel(texture) - 30) <= 2, $"only the own tone: {name} (pixel {GetLoudestPixel(texture)})");
            Expect(GetLoudestValue(texture) > 0.9f, $"the own tone is loud: {name}");
            Expect(texture.GetImage().GetPixel(57, 0).R < 0.3f, $"the other player is not shown: {name}");
            texture.SetPlayer(player: null);
            ExpectEqual(texture.GetPlayer(), null, $"SetPlayer(null) goes back to the bus: {name}");
            player.Free();
        }
        camera.Free();
        other.Free();
    }

    /// <summary>A radio with a player and a picture that shows it, as a scene.</summary>
    private PackedScene CreateRadio(string path)
    {
        var radio = new Node3D();
        var player = new AudioStreamPlayer3D { Name = "Player", Stream = CreateTone(500) };
        radio.AddChild(player);
        player.Owner = radio;
        var table = new Node3D { Name = "Table" };
        radio.AddChild(table);
        table.Owner = radio;
        var texture = new AudioSpectrumTexture { PlayerPath = path };
        Expect(texture.ResourceLocalToScene, "PlayerPath turns on ResourceLocalToScene");
        var display = new Sprite3D { Name = "Display", Texture = texture };
        radio.AddChild(display);
        display.Owner = radio;
        var scene = new PackedScene();
        scene.Pack(radio);
        radio.Free();
        return scene;
    }

    private async Task TestPlayerPath()
    {
        var camera = new Camera3D();
        AddChild(camera);
        PackedScene scene = CreateRadio("Player");
        Node first = scene.Instantiate();
        Node second = scene.Instantiate();
        AddChild(first);
        AddChild(second);
        var firstTexture = (AudioSpectrumTexture)first.GetNode<Sprite3D>("Display").Texture;
        var secondTexture = (AudioSpectrumTexture)second.GetNode<Sprite3D>("Display").Texture;
        ExpectEqual(firstTexture.GetPlayer(), first.GetNode("Player"), "the first radio shows its own player");
        ExpectEqual(secondTexture.GetPlayer(), second.GetNode("Player"), "the second radio shows its own player");
        first.GetNode<AudioStreamPlayer3D>("Player").Play();
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(firstTexture) > 0.9f, "the radio that plays moves");
        ExpectEqual(GetLoudestValue(secondTexture), 0.0f, "the other radio is silent");
        first.Free();
        second.Free();

        Node broken = CreateRadio("Table").Instantiate();
        AddChild(broken);
        await DrawSeconds(0.2);
        ExpectMessage(_messages.Errors, "Table", "a path to another node gives one error with the path");
        var brokenTexture = (AudioSpectrumTexture)broken.GetNode<Sprite3D>("Display").Texture;
        ExpectEqual(brokenTexture.GetPlayer(), null, "a path to another node gives no player");
        ExpectEqual(GetLoudestValue(brokenTexture), 0.0f, "a path to another node is silence");
        broken.Free();
        camera.Free();
    }

    private async Task TestWaveform()
    {
        var texture = new AudioSpectrumTexture { Bus = "Music", Mode = AudioSpectrumTexture.DataMode.Waveform, Width = 256 };
        await DrawSeconds(0.1);
        ExpectEqual(texture.GetImage().GetPixel(128, 0), new Color(0.5f, 0.5f, 0.5f, 1), "silence is a line in the middle");
        AudioStreamPlayer player = PlayTone(100);
        await DrawSeconds(0.5);
        Image image = texture.GetImage();
        int crossings = 0;
        float lowest = 1.0f;
        for (int x = 1; x < 256; x++)
        {
            float value = image.GetPixel(x, 0).R;
            lowest = Math.Min(lowest, value);
            if ((value > 0.5f) != (image.GetPixel(x - 1, 0).R > 0.5f))
            {
                crossings++;
            }
        }
        Expect(GetLoudestValue(texture) > 0.95f && lowest < 0.05f, "a loud tone goes from 0 to 1");
        Expect(crossings >= 3 && crossings <= 5, $"0.02 seconds show two waves of 100 Hz ({crossings} crossings)");
        player.Free();
    }

    private async Task TestSides()
    {
        var texture = new AudioSpectrumTexture { Bus = "Music" };
        var player = new AudioStreamPlayer { Stream = CreateTone(1000, left: 1.0f, right: 0.0f), Bus = "Music" };
        AddChild(player);
        player.Play();
        await DrawSeconds(0.5);
        Color color = texture.GetImage().GetPixel(GetLoudestPixel(texture), 0);
        Expect(color.G > 0.9f, "green is the left side");
        ExpectEqual(color.B, 0.0f, "blue is the right side");
        ExpectEqual(color.R, color.G, "red is the louder side");
        ExpectEqual(color.A, 1.0f, "alpha is 1");
        player.Free();
    }

    /// <summary>The change of the first pixel per second, measured between 0.2 and 0.8.</summary>
    private async Task<double> MeasureSpeed(AudioSpectrumTexture texture)
    {
        double first = -1.0;
        double seconds = 0.0;
        for (int i = 0; i < 1000; i++)
        {
            await DrawFrame();
            double value = texture.GetImage().GetPixel(0, 0).R;
            if (first >= 0.0)
            {
                seconds += GetProcessDeltaTime();
                if (Math.Abs(value - first) > 0.5)
                {
                    return (value - first) / seconds;
                }
            }
            else if (value > 0.02 && value < 0.98)
            {
                first = value;
            }
        }
        return 0.0;
    }

    private async Task TestSpeed()
    {
        foreach (int fps in new[] { 30, 144 })
        {
            Engine.MaxFps = fps;
            var texture = new AudioSpectrumTexture { Bus = "Music", Width = 1, MaxDb = -20.0f, RiseTime = 1.0f, FallTime = 2.0f };
            AudioStreamPlayer player = PlayTone(1000);
            double rise = await MeasureSpeed(texture);
            Expect(Math.Abs(rise - 1.0) < 0.1, $"RiseTime 1.0 at {fps} frames per second ({rise:F3} per second)");
            await DrawSeconds(0.8);
            player.Free();
            double fall = await MeasureSpeed(texture);
            Expect(Math.Abs(fall + 0.5) < 0.05, $"FallTime 2.0 at {fps} frames per second ({fall:F3} per second)");
        }
        Engine.MaxFps = 0;
    }

    private async Task TestEveryFrame()
    {
        // Without a sound card the mixer makes one step in about 0.09 seconds. 5 frames per second: always a new step between two frames.
        Engine.MaxFps = 5;
        var texture = new AudioSpectrumTexture { Bus = "Music", Mode = AudioSpectrumTexture.DataMode.Waveform };
        AudioStreamPlayer player = PlayTone(441);
        await DrawSeconds(0.8);
        int same = 0;
        byte[] before = texture.GetImage().GetData();
        for (int i = 0; i < 10; i++)
        {
            await DrawFrame();
            byte[] now = texture.GetImage().GetData();
            if (now.SequenceEqual(before))
            {
                same++;
            }
            before = now;
        }
        ExpectEqual(same, 0, "a new picture in every drawn frame");
        player.Free();
        Engine.MaxFps = 0;
    }

    private async Task TestVolume()
    {
        var texture = new AudioSpectrumTexture { Bus = "Music" };
        AudioStreamPlayer player = PlayTone(1000);
        AudioServer.SetBusVolumeDb(busIdx: 1, volumeDb: -60.0f);
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "the volume of the bus does not change its picture");
        AudioServer.SetBusMute(busIdx: 1, enable: true);
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "a muted bus keeps its picture");
        AudioServer.SetBusMute(busIdx: 1, enable: false);
        AudioServer.SetBusVolumeDb(busIdx: 1, volumeDb: 0.0f);
        texture.SetPlayer(player: player);
        player.VolumeDb = -60.0f;
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "the volume of the player does not change its picture");
        player.Free();
    }

    private async Task TestSilence()
    {
        var texture = new AudioSpectrumTexture();
        AudioStreamPlayer player = PlayTone(1000);
        texture.SetPlayer(player: player);
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "the player is shown");
        player.StreamPaused = true;
        await DrawSeconds(1.0);
        ExpectEqual(GetLoudestValue(texture), 0.0f, "a paused player is silence");
        player.StreamPaused = false;
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "the player goes on");
        player.Stop();
        await DrawSeconds(1.0);
        ExpectEqual(GetLoudestValue(texture), 0.0f, "a stopped player is silence");
        player.Play();
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "the player starts again");
        player.Free();
        await DrawSeconds(1.0);
        ExpectEqual(GetLoudestValue(texture), 0.0f, "a deleted player is silence");
        ExpectEqual(texture.GetPlayer(), null, "a deleted player is null");
    }

    /// <summary>The garbage collector frees textures on its own thread, and one is loaded from a file, while frames are drawn.</summary>
    private async Task TestOtherThreads()
    {
        int made = 0;
        for (int frame = 0; frame < 100; frame++)
        {
            for (int i = 0; i < 10; i++)
            {
                _ = new AudioSpectrumTexture
                {
                    Bus = "Music",
                    Width = 1 + made,
                    FftSize = (AudioEffectSpectrumAnalyzer.FftSizeEnum)(made % 5),
                };
                made++;
            }
            await DrawFrame();
            GC.Collect(); // Does not wait, so the textures are freed during the next frame.
            await DrawFrame();
        }
        ExpectEqual(made, 1000, "the garbage collector frees textures while frames are drawn");

        const string Path = "user://audio_spectrum_texture_threads_cs.tres";
        var texture = new AudioSpectrumTexture { Bus = "Music", Width = 500, FftSize = AudioEffectSpectrumAnalyzer.FftSizeEnum.Size4096 };
        ResourceSaver.Save(texture, Path);
        int loadedWell = 0;
        for (int i = 0; i < 20; i++)
        {
            ResourceLoader.LoadThreadedRequest(Path, cacheMode: ResourceLoader.CacheMode.Ignore);
            while (ResourceLoader.LoadThreadedGetStatus(Path) == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                await DrawFrame();
            }
            var loaded = (AudioSpectrumTexture)ResourceLoader.LoadThreadedGet(Path);
            await DrawFrame();
            if (loaded != null && loaded.Width == 500 && loaded.GetImage().GetWidth() == 500)
            {
                loadedWell++;
            }
        }
        ExpectEqual(loadedWell, 20, "loaded in the background while frames are drawn");
        DirAccess.RemoveAbsolute(Path);
    }

    private async Task TestWrongSource()
    {
        var texture = new AudioSpectrumTexture { Bus = "Musik" };
        await DrawSeconds(0.2);
        ExpectMessage(_messages.Warnings, "Musik", "an unknown bus gives one warning with its name");
        ExpectEqual(GetLoudestValue(texture), 0.0f, "an unknown bus is silence");
        // The textures of the other tests may still wait for the garbage collector: keep their bus.
        AudioServer.AddBus();
        AudioServer.SetBusName(busIdx: 2, name: "Musik");
        AudioStreamPlayer player = PlayTone(1000);
        player.Bus = "Musik";
        await DrawSeconds(0.5);
        Expect(GetLoudestValue(texture) > 0.9f, "the picture starts when the bus appears");
        player.Free();
        texture.Dispose();
        AudioServer.RemoveBus(index: 2);
    }
}
