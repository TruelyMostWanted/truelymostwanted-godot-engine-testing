using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AudioSpeakers;

/// <summary>
/// Full API test of Audio Speakers: the three nodes and the output mode of a bus. Same tests as scripts/gd/Test.gd, without the web.
/// The songs are constant, so their level says exactly what the mixer did. The bus "DJ" goes to the bus "Stage", which is recorded.
/// </summary>
public partial class Test : FeatureTest
{
    private const float BothSides = 0.375f; // Both sides of the song as one signal.
    private const float Tolerance = 0.005f;
    private const double SettleSec = 0.2;
    private const int Frames = 512;
    private const string LayoutPath = "user://audio_speakers_layout_cs.tres";
    private static readonly Vector2 Song = new(0.5f, 0.25f); // Left and right level.

    public partial class MessageCounter : Logger
    {
        private int _errors;
        private int _warnings;

        public int Errors => _errors;

        public int Warnings => _warnings;

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            if (errorType == (int)ErrorType.Warning)
            {
                Interlocked.Increment(ref _warnings);
            }
            else
            {
                Interlocked.Increment(ref _errors);
            }
        }
    }

    private readonly AudioEffectCapture _capture = new();
    private readonly MessageCounter _messages = new();
    private int _expectedErrors;
    private int _expectedWarnings;
    private int _dj;

    protected override async Task RunTests()
    {
        OS.AddLogger(_messages);
        AudioServer.BusCount = 3;
        AudioServer.SetBusName(1, "Stage");
        AudioServer.SetBusName(2, "DJ");
        AudioServer.SetBusSend(2, "Stage");
        AudioServer.AddBusEffect(1, _capture);
        _dj = AudioServer.GetBusIndex("DJ");

        TestApi();
        TestWrongInput();
        await TestManyPlaces();
        await TestWholeBus();
        await TestSameAsPlayer3D();
        await TestSameAsPlayer2D();
        await TestWithoutPlace();
        await TestOutputModes();
        await TestRange();
        await TestSpeakersGone();
        await TestStereo();
        await TestMissingBus();

        ExpectEqual(_messages.Errors, _expectedErrors, "no other error in the console");
        ExpectEqual(_messages.Warnings, _expectedWarnings, "no other warning in the console");
        OS.RemoveLogger(_messages);
    }

    private void TestApi()
    {
        var speaker = new AudioSpeaker();
        ExpectEqual((speaker.Bus.ToString(), speaker.Enabled, speaker.VolumeDb), ("Master", true, 0.0f), "REQ-23: AudioSpeaker, defaults");
        speaker.Bus = "DJ";
        speaker.Enabled = false;
        speaker.VolumeDb = -6.0f;
        ExpectEqual((speaker.Bus.ToString(), speaker.Enabled, speaker.VolumeDb), ("DJ", false, -6.0f), "REQ-23: AudioSpeaker, set");
        speaker.VolumeLinear = 0.5f;
        Expect(Mathf.Abs(speaker.VolumeDb - Mathf.LinearToDb(0.5f)) < 0.001f, "REQ-23: VolumeLinear sets VolumeDb");
        speaker.Free();

        var speaker2D = new AudioSpeaker2D();
        ExpectEqual((speaker2D.Bus.ToString(), speaker2D.Enabled, speaker2D.VolumeDb), ("Master", true, 0.0f), "REQ-23: AudioSpeaker2D, defaults");
        ExpectEqual((speaker2D.StereoSide, speaker2D.MaxDistance, speaker2D.Attenuation, speaker2D.PanningStrength), (AudioServer.StereoSide.Both, 2000.0f, 1.0f, 1.0f), "REQ-23: AudioSpeaker2D, defaults of its place");
        speaker2D.StereoSide = AudioServer.StereoSide.Right;
        speaker2D.MaxDistance = 600.0f;
        speaker2D.Attenuation = 2.0f;
        speaker2D.PanningStrength = 0.5f;
        ExpectEqual((speaker2D.StereoSide, speaker2D.MaxDistance, speaker2D.Attenuation, speaker2D.PanningStrength), (AudioServer.StereoSide.Right, 600.0f, 2.0f, 0.5f), "REQ-23: AudioSpeaker2D, set");
        speaker2D.Free();

        var speaker3D = new AudioSpeaker3D();
        ExpectEqual((speaker3D.Bus.ToString(), speaker3D.Enabled, speaker3D.VolumeDb), ("Master", true, 0.0f), "REQ-23: AudioSpeaker3D, defaults");
        ExpectEqual((speaker3D.StereoSide, speaker3D.MaxDistance, speaker3D.UnitSize, speaker3D.MaxDb, speaker3D.PanningStrength), (AudioServer.StereoSide.Both, 0.0f, 10.0f, 3.0f, 1.0f), "REQ-23: AudioSpeaker3D, defaults of its place");
        ExpectEqual((speaker3D.AttenuationModel, speaker3D.AttenuationFilterCutoffHz, speaker3D.AttenuationFilterDb), (AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance, 5000.0f, -24.0f), "REQ-23: AudioSpeaker3D, defaults of the distance");
        ExpectEqual((speaker3D.EmissionAngleEnabled, speaker3D.EmissionAngleDegrees, speaker3D.EmissionAngleFilterAttenuationDb), (false, 45.0f, -12.0f), "REQ-23: AudioSpeaker3D, defaults of the direction");
        speaker3D.StereoSide = AudioServer.StereoSide.Left;
        speaker3D.MaxDistance = 40.0f;
        speaker3D.UnitSize = 5.0f;
        speaker3D.MaxDb = 0.0f;
        speaker3D.PanningStrength = 0.5f;
        speaker3D.AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Logarithmic;
        speaker3D.AttenuationFilterCutoffHz = 20500.0f;
        speaker3D.AttenuationFilterDb = -12.0f;
        speaker3D.EmissionAngleEnabled = true;
        speaker3D.EmissionAngleDegrees = 30.0f;
        speaker3D.EmissionAngleFilterAttenuationDb = -6.0f;
        ExpectEqual((speaker3D.StereoSide, speaker3D.MaxDistance, speaker3D.UnitSize, speaker3D.MaxDb, speaker3D.PanningStrength), (AudioServer.StereoSide.Left, 40.0f, 5.0f, 0.0f, 0.5f), "REQ-23: AudioSpeaker3D, set its place");
        ExpectEqual((speaker3D.AttenuationModel, speaker3D.AttenuationFilterCutoffHz, speaker3D.AttenuationFilterDb), (AudioStreamPlayer3D.AttenuationModelEnum.Logarithmic, 20500.0f, -12.0f), "REQ-23: AudioSpeaker3D, set the distance");
        ExpectEqual((speaker3D.EmissionAngleEnabled, speaker3D.EmissionAngleDegrees, speaker3D.EmissionAngleFilterAttenuationDb), (true, 30.0f, -6.0f), "REQ-23: AudioSpeaker3D, set the direction");
        speaker3D.Free();

        ExpectEqual(((int)AudioServer.BusOutputMode.Auto, (int)AudioServer.BusOutputMode.DirectAndSpeakers, (int)AudioServer.BusOutputMode.SpeakersOnly), (0, 1, 2), "REQ-23: BusOutputMode");
        ExpectEqual(((int)AudioServer.StereoSide.Both, (int)AudioServer.StereoSide.Left, (int)AudioServer.StereoSide.Right), (0, 1, 2), "REQ-23: StereoSide");
    }

    private void TestWrongInput()
    {
        var speaker2D = new AudioSpeaker2D();
        ExpectRejected(speaker2D, "max_distance", 0.0f);
        ExpectRejected(speaker2D, "attenuation", float.NaN);
        ExpectRejected(speaker2D, "panning_strength", -1.0f);
        speaker2D.Free();

        var speaker = new AudioSpeaker3D();
        ExpectRejected(speaker, "volume_db", float.NaN);
        ExpectRejected(speaker, "volume_linear", -1.0f);
        ExpectRejected(speaker, "stereo_side", 3);
        ExpectRejected(speaker, "max_distance", -1.0f);
        ExpectRejected(speaker, "unit_size", 0.0f);
        ExpectRejected(speaker, "max_db", float.NaN);
        ExpectRejected(speaker, "attenuation_model", 4);
        ExpectRejected(speaker, "panning_strength", -1.0f);
        ExpectRejected(speaker, "attenuation_filter_cutoff_hz", 0.0f);
        ExpectRejected(speaker, "attenuation_filter_db", float.NaN);
        ExpectRejected(speaker, "emission_angle_degrees", 91.0f);
        ExpectRejected(speaker, "emission_angle_filter_attenuation_db", float.NaN);
        speaker.Free();

        ExpectError(() => AudioServer.SetBusOutputMode(_dj, (AudioServer.BusOutputMode)3), "REQ-19: an unknown output mode");
        ExpectError(() => AudioServer.SetBusOutputMode(99, AudioServer.BusOutputMode.SpeakersOnly), "REQ-19: the output mode of a bus that is not there");
        ExpectEqual(AudioServer.GetBusOutputMode(_dj), AudioServer.BusOutputMode.Auto, "REQ-19: the output mode did not change");
        ExpectError(() => AudioServer.GetBusOutputMode(99), "REQ-19: reading the mode of a bus that is not there");
    }

    private async Task TestManyPlaces()
    {
        AudioStreamPlayer song = PlaySong(Song);
        await ExpectLevel(Song, "REQ-7: without a speaker the bus is heard directly");
        AudioSpeaker first = AddSpeaker(0.5f);
        await ExpectLevel(Song * 0.5f, "REQ-7: with a speaker the bus is heard only through it");
        AudioSpeaker second = AddSpeaker(0.25f);
        await ExpectLevel(Song * 0.75f, "REQ-1: one song is heard from two speakers");
        first.Enabled = false;
        await ExpectLevel(Song * 0.25f, "REQ-7: one speaker is switched off");
        second.Enabled = false;
        await ExpectLevel(Song, "REQ-7: all speakers are switched off, the bus is heard directly");
        first.Free();
        second.Free();
        song.Free();
    }

    private async Task TestWholeBus()
    {
        AudioSpeaker speaker = AddSpeaker(1.0f);
        AudioStreamPlayer first = PlaySong(new Vector2(0.25f, 0.125f));
        AudioStreamPlayer second = PlaySong(new Vector2(0.125f, 0.25f));
        await ExpectLevel(new Vector2(0.375f, 0.375f), "REQ-3: a speaker plays two songs of its bus");
        AudioServer.AddBusEffect(_dj, new AudioEffectAmplify { VolumeDb = Mathf.LinearToDb(0.5f) });
        await ExpectLevel(new Vector2(0.1875f, 0.1875f), "REQ-3: a speaker plays its bus behind the effects");
        AudioServer.RemoveBusEffect(_dj, 0);
        first.Free();
        second.Free();
        await ExpectLevel(Vector2.Zero, "REQ-3: nothing plays on the bus");

        var film = new VideoStreamPlayer { Stream = GD.Load<VideoStream>("res://resources/film.webm"), Loop = true, Bus = "DJ" };
        AddChild(film);
        film.Play();
        float peak = 0.0f;
        ulong end = Time.GetTicksMsec() + 3000;
        while (peak < 0.01f && Time.GetTicksMsec() < end)
        {
            Vector2[] frames = await Record();
            peak = frames.Max(frame => Mathf.Abs(frame.X));
        }
        Expect(peak >= 0.01f, $"REQ-3: a speaker plays the sound of a film (peak {peak:F3})");
        film.Free();
        speaker.Free();
    }

    private async Task TestSameAsPlayer3D()
    {
        Camera3D camera = AddCamera();
        foreach (Vector3 place in new[] { new Vector3(12, 0, -16), new Vector3(-30, 5, 10) })
        {
            var player = new AudioStreamPlayer3D
            {
                Stream = ConstantStream(new Vector2(BothSides, BothSides)),
                PlaybackType = AudioServer.PlaybackType.Stream,
                Bus = "Stage",
                Position = place,
            };
            AddChild(player);
            player.Play();
            Vector2 expected = await Level();
            player.Free();
            Expect(expected.Length() > 0.05f, $"REQ-4: the player at {place} is heard");

            AudioStreamPlayer song = PlaySong(Song);
            var speaker = new AudioSpeaker3D { Bus = "DJ", Position = place };
            AddChild(speaker);
            await ExpectLevel(expected, $"REQ-4: AudioSpeaker3D at {place} sounds like a player there");
            speaker.Free();
            song.Free();
        }
        camera.Free();
    }

    private async Task TestSameAsPlayer2D()
    {
        Vector2 place = (GetViewport().GetVisibleRect().Size / 2.0f) + new Vector2(200, 100);
        var player = new AudioStreamPlayer2D
        {
            Stream = ConstantStream(new Vector2(BothSides, BothSides)),
            PlaybackType = AudioServer.PlaybackType.Stream,
            Bus = "Stage",
            Position = place,
        };
        AddChild(player);
        player.Play();
        Vector2 expected = await Level();
        player.Free();
        Expect(expected.Length() > 0.05f, "REQ-4: the player in 2D is heard");

        AudioStreamPlayer song = PlaySong(Song);
        var speaker = new AudioSpeaker2D { Bus = "DJ", Position = place };
        AddChild(speaker);
        await ExpectLevel(expected, "REQ-4: AudioSpeaker2D sounds like a player at its place");
        speaker.Free();
        song.Free();
    }

    private async Task TestWithoutPlace()
    {
        Camera3D camera = AddCamera();
        AudioStreamPlayer song = PlaySong(Song);
        AudioSpeaker speaker = AddSpeaker(1.0f);
        await ExpectLevel(Song, "REQ-5: AudioSpeaker keeps both sides");
        camera.Position = new Vector3(1000, 0, 0);
        await ExpectLevel(Song, "REQ-5: AudioSpeaker is equally loud far away");
        speaker.Free();
        song.Free();
        camera.Free();
    }

    private async Task TestOutputModes()
    {
        AudioStreamPlayer song = PlaySong(Song);
        AudioSpeaker speaker = AddSpeaker(0.5f);
        AudioServer.SetBusOutputMode(_dj, AudioServer.BusOutputMode.DirectAndSpeakers);
        await ExpectLevel(Song * 1.5f, "REQ-8: directly and through the speaker");
        AudioServer.SetBusOutputMode(_dj, AudioServer.BusOutputMode.SpeakersOnly);
        await ExpectLevel(Song * 0.5f, "REQ-8: only through the speaker");

        ExpectEqual(ResourceSaver.Save(AudioServer.GenerateBusLayout(), LayoutPath), Error.Ok, "REQ-8: the layout is saved");
        var layout = ResourceLoader.Load<AudioBusLayout>(LayoutPath, "", ResourceLoader.CacheMode.Ignore);
        ExpectEqual((int)layout.Get($"bus/{_dj}/output_mode"), (int)AudioServer.BusOutputMode.SpeakersOnly, "REQ-8: the mode is in the file");
        Expect(!FileAccess.GetFileAsString(LayoutPath).Contains("bus/1/output_mode"), "REQ-8: an automatic bus writes nothing");
        DirAccess.RemoveAbsolute(LayoutPath);

        AudioServer.SetBusOutputMode(_dj, AudioServer.BusOutputMode.Auto);
        ExpectEqual(AudioServer.GetBusOutputMode(_dj), AudioServer.BusOutputMode.Auto, "REQ-8: automatic again");
        speaker.Free();
        song.Free();
    }

    private async Task TestRange()
    {
        Camera3D camera = AddCamera();
        AudioStreamPlayer song = PlaySong(Song);
        var speaker = new AudioSpeaker3D { Bus = "DJ", MaxDistance = 20.0f, Position = new Vector3(0, 0, -5) };
        AddChild(speaker);
        Vector2 near = await Level();
        Expect(near.Length() > 0.05f, "REQ-9: in range the speaker is heard");
        camera.Position = new Vector3(0, 0, 100);
        await ExpectLevel(Vector2.Zero, "REQ-9: out of range it is silent, the bus is not heard directly");
        camera.Position = Vector3.Zero;
        await ExpectLevel(near, "REQ-9: back in range");
        speaker.Free();
        song.Free();
        camera.Free();
    }

    private async Task TestSpeakersGone()
    {
        AudioStreamPlayer song = PlaySong(Song);
        var level = new Node();
        AddChild(level);
        level.AddChild(new AudioSpeaker { Bus = "DJ", VolumeLinear = 0.5f });
        await ExpectLevel(Song * 0.5f, "REQ-11: the scene with the speaker");
        level.Free();
        await ExpectLevel(Song, "REQ-11: the scene is gone, the bus is heard directly");
        AudioServer.SetBusOutputMode(_dj, AudioServer.BusOutputMode.SpeakersOnly);
        await ExpectLevel(Vector2.Zero, "REQ-11: with speakers only it stays silent");
        AudioServer.SetBusOutputMode(_dj, AudioServer.BusOutputMode.Auto);
        song.Free();
    }

    private async Task TestStereo()
    {
        Camera3D camera = AddCamera();
        AudioStreamPlayer song = PlaySong(Song);
        var speaker = new AudioSpeaker3D { Bus = "DJ", Position = new Vector3(20, 0, 0) };
        AddChild(speaker);
        Vector2 both = await Level();
        Expect(both.Y > 0.05f, "REQ-14: the speaker on the right is heard on the right");
        speaker.StereoSide = AudioServer.StereoSide.Left;
        await ExpectLevel(both * Song.X / BothSides, "REQ-14: only the left side, also on the right");
        speaker.StereoSide = AudioServer.StereoSide.Right;
        await ExpectLevel(both * Song.Y / BothSides, "REQ-14: only the right side");
        speaker.Free();
        song.Free();
        camera.Free();
    }

    private async Task TestMissingBus()
    {
        AudioStreamPlayer song = PlaySong(Song);
        GD.Print("  expected warning: the bus \"Radoi\" does not exist");
        int before = _messages.Warnings;
        var speaker = new AudioSpeaker { Bus = "Radoi" };
        AddChild(speaker);
        await ExpectLevel(Song, "REQ-17: a speaker of a missing bus plays nothing");
        ExpectEqual(_messages.Warnings, before + 1, "REQ-17: one message for the missing bus");
        _expectedWarnings++;
        speaker.Free();
        song.Free();
    }

    private AudioStreamPlayer PlaySong(Vector2 level)
    {
        var song = new AudioStreamPlayer { Stream = ConstantStream(level), PlaybackType = AudioServer.PlaybackType.Stream, Bus = "DJ" };
        AddChild(song);
        song.Play();
        return song;
    }

    /// <summary>Ten seconds that repeat, always at the same level.</summary>
    private static AudioStreamWav ConstantStream(Vector2 level)
    {
        const int Count = 80000;
        var data = new byte[Count * 4];
        for (int i = 0; i < Count; i++)
        {
            BitConverter.TryWriteBytes(data.AsSpan(i * 4), (short)Mathf.RoundToInt(level.X * 32768));
            BitConverter.TryWriteBytes(data.AsSpan((i * 4) + 2), (short)Mathf.RoundToInt(level.Y * 32768));
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            Stereo = true,
            MixRate = 8000,
            Data = data,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopEnd = Count,
        };
    }

    private AudioSpeaker AddSpeaker(float volume)
    {
        var speaker = new AudioSpeaker { Bus = "DJ", VolumeLinear = volume };
        AddChild(speaker);
        return speaker;
    }

    private Camera3D AddCamera()
    {
        var camera = new Camera3D();
        AddChild(camera);
        camera.MakeCurrent();
        return camera;
    }

    private async Task<Vector2[]> Record()
    {
        _capture.ClearBuffer();
        while (_capture.GetFramesAvailable() < Frames)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        return _capture.GetBuffer(Frames);
    }

    /// <summary>What the bus "Stage" gets, after the change before it has settled.</summary>
    private async Task<Vector2> Level()
    {
        await ToSignal(GetTree().CreateTimer(SettleSec), SceneTreeTimer.SignalName.Timeout);
        Vector2[] frames = await Record();
        return frames[Frames - 1];
    }

    private async Task ExpectLevel(Vector2 expected, string message)
    {
        Vector2 level = await Level();
        Vector2 difference = (level - expected).Abs();
        Expect(Mathf.Max(difference.X, difference.Y) < Tolerance, $"{message} (expected {expected}, got {level})");
    }

    private void ExpectError(Action action, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _messages.Errors;
        action();
        ExpectEqual(_messages.Errors, before + 1, $"{message}: one error in the console");
        _expectedErrors++;
    }

    private void ExpectRejected(Node node, string property, Variant value)
    {
        float before = (float)node.Get(property);
        string message = $"REQ-19: {node.GetClass()}.{property} = {value}";
        ExpectError(() => node.Set(property, value), message);
        ExpectEqual((float)node.Get(property), before, $"{message}: nothing changed");
    }
}
