using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.RecordClips;

/// <summary>Full API test of Record Clips (ClipRecorderServer, ClipRecordingOptions): one check per requirement. Same tests as scripts/gd/Test.gd.
/// Headless there is no picture: the recording checks are skipped. Run them with a window, once per renderer:
/// godot --path unit-test-projects/record-clips --audio-driver Dummy --rendering-method forward_plus|mobile|gl_compatibility res://scenes/test_cs.tscn
/// The clips record a soft tone, or the song that the environment variable CLIP_TEST_SONG names (an MP3 file of your own).</summary>
public partial class Test : FeatureTest
{
    private const string Folder = "user://record-clips-test";
    private const int MixRate = 22050;
    // Where the song starts, in seconds: past a quiet intro.
    private const float SongFrom = 30.0f;

    private readonly List<ClipRecorderServer.State> _states = [];
    private readonly List<string> _savedPaths = [];
    private readonly List<string> _failedPaths = [];
    private double _seconds;
    private AudioEffectCapture _capture;
    private Image _picture;
    private double _length;
    private float _peak;
    private SubViewport _view;
    private ColorRect _shape;
    private VideoStreamPlayer _player;
    private AudioStreamPlayer _tone;

    public override void _Process(double delta)
    {
        Vector2 position = _shape.Position;
        position.X = Mathf.PosMod(position.X + 200.0f * (float)delta, 260.0f);
        _shape.Position = position;
    }

    protected override async Task RunTests()
    {
        _view = GetNode<SubViewport>("View");
        _shape = GetNode<ColorRect>("View/Shape");
        _player = GetNode<VideoStreamPlayer>("Player");
        _tone = GetNode<AudioStreamPlayer>("Tone");
        ProjectSettings.SetSetting("display/screenshots/folder", Folder);
        RemoveClips();
        DirAccess.MakeDirRecursiveAbsolute(Folder);
        ClipRecorderServer.StateChanged += OnStateChanged;
        ClipRecorderServer.RecordingSaved += OnRecordingSaved;
        ClipRecorderServer.RecordingFailed += OnRecordingFailed;
        TestApi();
        TestOptions();
        TestPath();
        if (DisplayServer.GetName() == "headless")
        {
            ExpectEqual(ClipRecorderServer.StartRecording(), Error.Unavailable, "REQ-19: without a picture a start is unavailable");
            ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Idle, "REQ-19: a failed start leaves the recorder ready");
        }
        else
        {
            await TestClips();
        }
        ClipRecorderServer.StateChanged -= OnStateChanged;
        ClipRecorderServer.RecordingSaved -= OnRecordingSaved;
        ClipRecorderServer.RecordingFailed -= OnRecordingFailed;
        RemoveClips();
    }

    private async Task TestClips()
    {
        AudioServer.AddBus();
        int bus = AudioServer.BusCount - 1;
        AudioServer.SetBusName(bus, "ClipCheck");
        _capture = new AudioEffectCapture();
        AudioServer.AddBusEffect(bus, _capture);
        // The sound of a played clip is only measured, not heard: the capture sits before the mute.
        AudioServer.SetBusMute(bus, true);
        _player.Bus = "ClipCheck";
        _tone.Stream = MakeTone();
        _tone.Play(_tone.Stream is AudioStreamMP3 ? SongFrom : 0.0f);
        await TestWindowClip();
        await TestViewClip();
        await TestLastPictures();
        await TestSilentClip();
        await TestChosenOptions();
        await TestLongestTime();
        await TestCancel();
        await TestSlowGame();
        await TestPauseAndSlowMotion();
        await TestWindowSize();
        TestUnwritableFile();
        await TestRemovedView();
        await TestQuit();
        await TestWrongStart();
        await TestRecordKey();
        Expect(_failedPaths.Count == 0, "REQ-11: no clip failed");
        _tone.Stop();
        AudioServer.RemoveBus(bus);
    }

    private void TestApi()
    {
        Expect(Engine.HasSingleton("ClipRecorderServer"), "ClipRecorderServer is a singleton");
        ExpectEqual((long)ClipRecorderServer.State.Idle, 0L, "STATE_IDLE is 0");
        ExpectEqual((long)ClipRecorderServer.State.Recording, 1L, "STATE_RECORDING is 1");
        ExpectEqual((long)ClipRecorderServer.State.Saving, 2L, "STATE_SAVING is 2");
        ExpectEqual((long)ClipRecorderServer.State.Max, 3L, "STATE_MAX is 3");
        ExpectEqual((long)ClipRecordingOptions.FormatEnum.Webm, 0L, "FORMAT_WEBM is 0");
        ExpectEqual((long)ClipRecordingOptions.FormatEnum.Gif, 1L, "FORMAT_GIF is 1");
        ExpectEqual((long)ClipRecordingOptions.FormatEnum.Max, 2L, "FORMAT_MAX is 2");
        ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Idle, "REQ-11: the recorder is ready");
        Expect(!ClipRecorderServer.IsRecording(), "REQ-11: nothing is recorded before a start");
        ExpectEqual((double)ClipRecorderServer.GetRecordingLength(), 0.0, "REQ-11: the length is 0 before the first clip");
        ClipRecorderServer.StopRecording();
        ClipRecorderServer.CancelRecording();
        Expect(_states.Count == 0, "REQ-19: stop and cancel without a clip do nothing");
        Expect(!ClipRecorderServer.IsFormatSupported((ClipRecordingOptions.FormatEnum)7), "REQ-19: an unknown format is not supported");
        ExpectEqual((int)ProjectSettings.GetSetting("display/clips/frames_per_second"), 0, "REQ-6: start value of display/clips/frames_per_second");
        ExpectEqual((int)ProjectSettings.GetSetting("display/clips/max_height"), 0, "REQ-6: start value of display/clips/max_height");
        ExpectEqual((double)ProjectSettings.GetSetting("display/clips/max_length"), 60.0, "REQ-6: start value of display/clips/max_length");
        ExpectEqual((double)ProjectSettings.GetSetting("display/clips/quality"), 0.75, "REQ-6: start value of display/clips/quality");
        ExpectEqual((bool)ProjectSettings.GetSetting("display/clips/record_audio"), true, "REQ-6: start value of display/clips/record_audio");
    }

    private void TestOptions()
    {
        var options = new ClipRecordingOptions();
        ExpectEqual(options.Format, ClipRecordingOptions.FormatEnum.Webm, "REQ-6: new options are a WebM");
        ExpectEqual((long)options.FramesPerSecond, 0L, "REQ-6: new options have automatic pictures per second");
        ExpectEqual((long)options.MaxHeight, 0L, "REQ-6: new options have an automatic height");
        ExpectEqual((double)options.MaxLength, 60.0, "REQ-6: new options stop after 60 s");
        ExpectEqual((double)options.Quality, 0.75, "REQ-6: new options have the quality 0.75");
        Expect(options.RecordAudio, "REQ-6: new options have sound");
        options.Format = ClipRecordingOptions.FormatEnum.Gif;
        options.FramesPerSecond = 10;
        options.MaxHeight = 90;
        options.MaxLength = 2.0f;
        options.Quality = 0.5f;
        options.RecordAudio = false;
        ExpectEqual(options.Format, ClipRecordingOptions.FormatEnum.Gif, "REQ-6: the format is chosen");
        ExpectEqual((long)options.FramesPerSecond, 10L, "REQ-6: the pictures per second are chosen");
        ExpectEqual((long)options.MaxHeight, 90L, "REQ-6: the height is chosen");
        ExpectEqual((double)options.MaxLength, 2.0, "REQ-6: the longest time is chosen");
        ExpectEqual((double)options.Quality, 0.5, "REQ-6: the quality is chosen");
        Expect(!options.RecordAudio, "REQ-4: the sound is off");
        options.Format = (ClipRecordingOptions.FormatEnum)7;
        options.FramesPerSecond = 61;
        options.MaxHeight = 15;
        options.MaxLength = 0.5f;
        options.Quality = 0.0f;
        ExpectEqual(options.Format, ClipRecordingOptions.FormatEnum.Gif, "REQ-19: an unknown format changes nothing");
        ExpectEqual((long)options.FramesPerSecond, 10L, "REQ-19: 61 pictures per second change nothing");
        ExpectEqual((long)options.MaxHeight, 90L, "REQ-19: a height of 15 changes nothing");
        ExpectEqual((double)options.MaxLength, 2.0, "REQ-19: a longest time of 0.5 s changes nothing");
        ExpectEqual((double)options.Quality, 0.5, "REQ-19: the quality 0 changes nothing");
        options.MaxHeight = 4321;
        options.MaxLength = 3601.0f;
        options.Quality = 1.5f;
        ExpectEqual((long)options.MaxHeight, 90L, "REQ-19: a height of 4321 changes nothing");
        ExpectEqual((double)options.MaxLength, 2.0, "REQ-19: a longest time of 3601 s changes nothing");
        ExpectEqual((double)options.Quality, 0.5, "REQ-19: the quality 1.5 changes nothing");
        var chatGif = GD.Load<ClipRecordingOptions>("res://resources/chat_gif.tres");
        ExpectEqual(chatGif.Format, ClipRecordingOptions.FormatEnum.Gif, "REQ-6: chat_gif.tres is a GIF");
        var silent = GD.Load<ClipRecordingOptions>("res://resources/silent_webm.tres");
        Expect(silent.Format == ClipRecordingOptions.FormatEnum.Webm && !silent.RecordAudio, "REQ-4: silent_webm.tres is a WebM without sound");
    }

    private void TestPath()
    {
        string startPath = ClipRecorderServer.MakeRecordingPath(ClipRecordingOptions.FormatEnum.Webm);
        Expect(startPath.StartsWith(Folder.PathJoin("Clip ")) && startPath.EndsWith(".webm"), "REQ-7: a clip is named Clip in the folder of the screenshots");
        var fileName = (string)ProjectSettings.GetSetting("display/clips/file_name");
        ProjectSettings.SetSetting("display/clips/file_name", "{project} check {year}");
        long year = (long)Time.GetDateDictFromSystem()["year"];
        string expected = Folder.PathJoin($"record-clips check {year}");
        string path = ClipRecorderServer.MakeRecordingPath(ClipRecordingOptions.FormatEnum.Webm);
        ExpectEqual(path, expected + ".webm", "REQ-7: the name has the placeholders of a screenshot");
        ExpectEqual(ClipRecorderServer.MakeRecordingPath(ClipRecordingOptions.FormatEnum.Gif), expected + ".gif", "REQ-7: a GIF gets the ending .gif");
        Expect(!FileAccess.FileExists(path), "REQ-7: asking for a path creates no file");
        FileAccess.Open(path, FileAccess.ModeFlags.Write).Close();
        ExpectEqual(ClipRecorderServer.MakeRecordingPath(ClipRecordingOptions.FormatEnum.Webm), expected + " (2).webm", "REQ-8: an existing file is not taken again");
        DirAccess.RemoveAbsolute(path);
        ProjectSettings.SetSetting("display/clips/file_name", fileName);
        ExpectEqual(ClipRecorderServer.MakeRecordingPath((ClipRecordingOptions.FormatEnum)7), "", "REQ-19: an unknown format gives no path");
    }

    private async Task TestWindowClip()
    {
        Expect(ClipRecorderServer.IsFormatSupported(ClipRecordingOptions.FormatEnum.Webm), "REQ-1: a WebM can be recorded");
        Expect(ClipRecorderServer.IsFormatSupported(ClipRecordingOptions.FormatEnum.Gif), "REQ-6: a GIF can be recorded");
        _states.Clear();
        int count = _savedPaths.Count;
        ExpectEqual(ClipRecorderServer.StartRecording(), Error.Ok, "REQ-1: one call starts a clip of the window");
        Expect(ClipRecorderServer.IsRecording(), "REQ-11: a clip is running");
        ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Recording, "REQ-11: the state says recording");
        await Wait(0.5);
        double early = ClipRecorderServer.GetRecordingLength();
        await Wait(0.5);
        Expect(early > 0.0 && ClipRecorderServer.GetRecordingLength() > early, "REQ-11: the length so far grows");
        ClipRecorderServer.StopRecording();
        Expect(!ClipRecorderServer.IsRecording(), "REQ-1: one call stops the clip");
        string path = await WaitSaved(count);
        Expect(FileAccess.FileExists(path), "REQ-1: the file is there");
        Expect(path.StartsWith(Folder) && path.EndsWith(".webm"), "REQ-7: the clip lands in the folder of the screenshots");
        Expect(!HasPartFile(), "REQ-1: no .part file is left");
        Expect(_states is [ClipRecorderServer.State.Recording, ClipRecorderServer.State.Saving, ClipRecorderServer.State.Idle], "REQ-11: the states are recording, saving, ready");
        ExpectEqual(_savedPaths.Count, count + 1, "REQ-11: saved is told once");
        await Play(path);
        Expect(_picture != null && HasRed(_picture), "REQ-1: the clip shows the window");
    }

    private async Task TestViewClip()
    {
        string path = await Record(_view);
        await Play(path);
        string method = RenderingServer.GetCurrentRenderingMethod();
        Expect(_picture != null && _picture.GetSize() == _view.Size, "REQ-2: the clip has the size of the view");
        Expect(_picture != null && !HasRed(_picture), "REQ-2: what is outside of the view is not in the clip");
        Expect(_picture != null && IsBlue(_picture), $"REQ-26: the view is in the clip with the renderer {method}");
        Expect(_length > 0.5 && _length < 2.0, "REQ-3: the clip is about 1 s long");
        Expect(_peak > 0.05f, "REQ-3: the clip has sound");
        Expect(_picture != null, "REQ-22: the WebM plays in the engine");
    }

    private async Task TestLastPictures()
    {
        for (int frames = 0; frames < 3; frames++)
        {
            string shortPath = Folder.PathJoin($"short {frames}.gif");
            int count = _savedPaths.Count;
            ClipRecorderServer.StartRecording(viewport: _view, path: shortPath);
            for (int i = 0; i < frames; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ClipRecorderServer.StopRecording();
            ExpectEqual(await WaitSaved(count), shortPath, $"REQ-1: a clip that stops after {frames} frames is saved");
            Expect(CountGifPictures(shortPath) >= 1, $"REQ-1: a clip that stops after {frames} frames has a picture");
        }
        var options = new ClipRecordingOptions { Format = ClipRecordingOptions.FormatEnum.Gif, FramesPerSecond = 10 };
        int maxFps = Engine.MaxFps;
        Engine.MaxFps = 5;
        string path = await Record(_view, options);
        Engine.MaxFps = maxFps;
        // 5 frames in 1 s, each with another picture. The graphics card gives a picture back 2 to 3 frames later.
        Expect(CountGifPictures(path) >= 4, "REQ-1: the pictures before the stop are in the clip");
    }

    private async Task TestSilentClip()
    {
        string path = await Record(_view, GD.Load<ClipRecordingOptions>("res://resources/silent_webm.tres"));
        await Play(path);
        Expect(_picture != null && _length > 0.5, "REQ-4: a WebM without sound plays");
        Expect(_peak < 0.001f, "REQ-4: it has no sound");
    }

    private async Task TestChosenOptions()
    {
        var options = (ClipRecordingOptions)GD.Load<ClipRecordingOptions>("res://resources/chat_gif.tres").Duplicate();
        options.FramesPerSecond = 5;
        options.MaxHeight = 90;
        string path = await Record(_view, options);
        byte[] bytes = FileAccess.GetFileAsBytes(path);
        Expect(path.EndsWith(".gif"), "REQ-6: the format of the options picks the ending");
        Expect(IsGif(bytes), "REQ-6: the file is a GIF");
        Expect(bytes.Length > 10 && BitConverter.ToUInt16(bytes, 6) == 160 && BitConverter.ToUInt16(bytes, 8) == 90, "REQ-6: the GIF is 160 x 90");
        int frames = Regex.Matches(Convert.ToHexString(bytes), "21F904").Count;
        Expect(frames >= 3 && frames <= 7, "REQ-6: the GIF has about 5 pictures per second");
        string ownPath = Folder.PathJoin("own/clip.gif");
        path = await Record(_view, null, ownPath);
        Expect(path == ownPath && IsGif(FileAccess.GetFileAsBytes(ownPath)), "REQ-6: the ending of an own path picks the format");
        ProjectSettings.SetSetting("display/clips/max_height", 90);
        path = await Record(_view);
        ProjectSettings.SetSetting("display/clips/max_height", 0);
        await Play(path);
        Expect(_picture != null && _picture.GetSize() == new Vector2I(160, 90), "REQ-6: without options the project settings count");
    }

    private async Task TestLongestTime()
    {
        var options = new ClipRecordingOptions { MaxLength = 1.0f };
        int count = _savedPaths.Count;
        ClipRecorderServer.StartRecording(viewport: _view, options: options);
        string path = await WaitSaved(count);
        Expect(FileAccess.FileExists(path), "REQ-9: at the longest time the clip is saved by itself");
        ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Idle, "REQ-9: the recording has stopped");
        double length = ClipRecorderServer.GetRecordingLength();
        Expect(length > 0.8 && length < 1.2, "REQ-9: the clip is 1 s long");
        ClipRecorderServer.CancelRecording();
    }

    private async Task TestCancel()
    {
        string path = Folder.PathJoin("cancelled.webm");
        int count = _savedPaths.Count;
        foreach (bool whileSaving in new[] { false, true })
        {
            string moment = whileSaving ? " while saving" : " while recording";
            ClipRecorderServer.StartRecording(viewport: _view, path: path);
            await Wait(0.5);
            Expect(HasPartFile() && !FileAccess.FileExists(path), "REQ-10: a running clip is a .part file" + moment);
            if (whileSaving)
            {
                ClipRecorderServer.StopRecording();
            }
            ClipRecorderServer.CancelRecording();
            ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Idle, "REQ-10: ready after a cancel" + moment);
            await Wait(0.5);
            Expect(!FileAccess.FileExists(path) && !HasPartFile(), "REQ-10: no file stays" + moment);
        }
        Expect(_savedPaths.Count == count && _failedPaths.Count == 0, "REQ-10: a thrown away clip is neither saved nor failed");
    }

    private async Task TestSlowGame()
    {
        int maxFps = Engine.MaxFps;
        Engine.MaxFps = 5;
        string path = await Record(_view);
        Engine.MaxFps = maxFps;
        double length = ClipRecorderServer.GetRecordingLength();
        Expect(Math.Abs(length - _seconds) < 0.4, "REQ-13: a slow game gives a clip of the real time");
        ExpectEqual(ClipRecorderServer.GetDroppedFrameCount(), 0, "REQ-13: a slow game alone leaves no picture out");
        await Play(path);
        Expect(Math.Abs(_length - length) < 0.4, "REQ-13: the saved clip keeps its speed");
        Expect(_peak > 0.05f, "REQ-13: the sound is in the clip");
    }

    private async Task TestPauseAndSlowMotion()
    {
        GetTree().Paused = true;
        Engine.TimeScale = 0.25;
        string path = await Record(_view);
        GetTree().Paused = false;
        Engine.TimeScale = 1.0;
        Expect(Math.Abs(ClipRecorderServer.GetRecordingLength() - _seconds) < 0.4, "REQ-15: paused and in slow motion the clip has real time");
        await Play(path);
        Expect(Math.Abs(_length - _seconds) < 0.4, "REQ-15: the saved clip has real time");
    }

    private async Task TestWindowSize()
    {
        Window window = GetWindow();
        Vector2I sizeBefore = window.Size;
        var options = new ClipRecordingOptions { MaxHeight = 4320 };
        var square = new ColorRect { Position = new Vector2(270.0f, 200.0f), Size = new Vector2(100.0f, 100.0f) };
        AddChild(square);
        window.Size = new Vector2I(640, 360);
        await Wait(0.2);
        Vector2I clipSize = window.Size;
        int count = _savedPaths.Count;
        ClipRecorderServer.StartRecording(options: options);
        await Wait(0.2);
        window.Size = new Vector2I(640, 640);
        await Wait(1.0);
        ClipRecorderServer.StopRecording();
        string path = await WaitSaved(count);
        window.Size = sizeBefore;
        square.QueueFree();
        await Play(path);
        Expect(_picture != null && (_picture.GetSize() - clipSize).Length() <= 2.0, "REQ-16: the clip keeps its own size");
        Rect2I white = FindWhite(_picture);
        Expect(white.Size.X > 80 && Math.Abs(white.Size.X - white.Size.Y) <= 4, $"REQ-16: the picture is cut, not stretched: a square stays a square ({white.Size})");
    }

    private void TestUnwritableFile()
    {
        string blocker = Folder.PathJoin("blocker");
        FileAccess.Open(blocker, FileAccess.ModeFlags.Write).Close();
        string path = blocker.PathJoin("clip.webm");
        ExpectEqual(ClipRecorderServer.StartRecording(viewport: _view, path: path), Error.FileCantWrite, "REQ-17: a file that cannot be written gives an error");
        ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Idle, "REQ-17: the game goes on and the recorder is ready");
        Expect(!FileAccess.FileExists(path) && !HasPartFile(), "REQ-17: no half file stays");
    }

    private async Task TestRemovedView()
    {
        var view = (SubViewport)_view.Duplicate();
        AddChild(view);
        int count = _savedPaths.Count;
        ClipRecorderServer.StartRecording(viewport: view);
        await Wait(1.0);
        view.QueueFree();
        string path = await WaitSaved(count);
        ExpectEqual(ClipRecorderServer.GetState(), ClipRecorderServer.State.Idle, "REQ-18: the recorder is ready again");
        await Play(path);
        Expect(_length > 0.5, "REQ-18: the clip up to the removed view is saved");
        ClipRecorderServer.CancelRecording();
    }

    private async Task TestQuit()
    {
        string path = Folder.PathJoin("quit.webm");
        string method = RenderingServer.GetCurrentRenderingMethod();
        string[] arguments = ["--path", ProjectSettings.GlobalizePath("res://"), "--rendering-method", method, "res://scenes/quit_while_recording.tscn"];
        int process = OS.CreateProcess(OS.GetExecutablePath(), arguments);
        Expect(process > 0, "REQ-18: a second game starts");
        if (process <= 0)
        {
            return;
        }
        ulong end = Time.GetTicksMsec() + 30000;
        while (OS.IsProcessRunning(process) && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        if (OS.IsProcessRunning(process))
        {
            OS.Kill(process);
        }
        ExpectEqual(OS.GetProcessExitCode(process), 0, "REQ-18: the game quits during a clip");
        Expect(FileAccess.FileExists(path) && !HasPartFile(), "REQ-18: the clip up to there is saved");
        if (FileAccess.FileExists(path))
        {
            await Play(path);
            Expect(_picture != null && _length > 0.5, "REQ-18: the clip of the game that quit plays");
        }
    }

    private async Task TestWrongStart()
    {
        string first = Folder.PathJoin("first.webm");
        int count = _savedPaths.Count;
        ExpectEqual(ClipRecorderServer.StartRecording(viewport: _view, path: first), Error.Ok, "REQ-19: a clip with an own path starts");
        ExpectEqual(ClipRecorderServer.StartRecording(viewport: _view), Error.Busy, "REQ-19: starting twice gives an error");
        Expect(ClipRecorderServer.IsRecording(), "REQ-19: the running clip goes on");
        await Wait(0.5);
        ClipRecorderServer.StopRecording();
        string path = await WaitSaved(count);
        ExpectEqual(path, first, "REQ-19: the running clip is saved");
        string wrong = Folder.PathJoin("clip.mp4");
        ExpectEqual(ClipRecorderServer.StartRecording(viewport: _view, path: wrong), Error.FileUnrecognized, "REQ-19: another file ending gives an error");
        Expect(ClipRecorderServer.GetState() == ClipRecorderServer.State.Idle && !FileAccess.FileExists(wrong), "REQ-19: a wrong ending breaks nothing");
    }

    private async Task TestRecordKey()
    {
        int count = _savedPaths.Count;
        for (int press = 0; press < 2; press++)
        {
            if (ClipRecorderServer.IsRecording())
            {
                ClipRecorderServer.StopRecording();
            }
            else
            {
                ClipRecorderServer.StartRecording();
            }
            ExpectEqual(ClipRecorderServer.IsRecording(), press == 0, $"REQ-25: press {press + 1} of the record key");
            await Wait(0.5);
        }
        string path = await WaitSaved(count);
        Expect(FileAccess.FileExists(path), "REQ-25: the steps of the guide save a clip");
    }

    /// <summary>Waits in real time, also in a paused game, in slow motion and with few frames.</summary>
    private async Task Wait(double seconds)
    {
        ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000.0);
        while (Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>The path of the next saved clip after <paramref name="count"/> saved ones, or "" after 10 s.</summary>
    private async Task<string> WaitSaved(int count)
    {
        ulong end = Time.GetTicksMsec() + 10000;
        while (_savedPaths.Count == count && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        return _savedPaths.Count > count ? _savedPaths[^1] : "";
    }

    /// <summary>Records one clip of 1 s and returns the path of the saved file, or "".</summary>
    private async Task<string> Record(Viewport viewport, ClipRecordingOptions options = null, string path = "")
    {
        int count = _savedPaths.Count;
        if (ClipRecorderServer.StartRecording(viewport: viewport, options: options, path: path) != Error.Ok)
        {
            return "";
        }
        ulong start = Time.GetTicksMsec();
        await Wait(1.0);
        _seconds = (Time.GetTicksMsec() - start) / 1000.0;
        ClipRecorderServer.StopRecording();
        return await WaitSaved(count);
    }

    /// <summary>Plays a saved WebM: its length, one picture of it and its loudest sound.</summary>
    private async Task Play(string path)
    {
        _picture = null;
        _length = 0.0;
        _peak = 0.0f;
        if (path == "")
        {
            return;
        }
        _player.Stream = GD.Load<VideoStream>(path);
        _length = _player.GetStreamLength();
        _capture.ClearBuffer();
        _player.Play();
        ulong end = Time.GetTicksMsec() + 600;
        while (Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            foreach (Vector2 frame in _capture.GetBuffer(_capture.GetFramesAvailable()))
            {
                _peak = Mathf.Max(_peak, Mathf.Abs(frame.X));
            }
        }
        _picture = _player.GetVideoTexture()?.GetImage();
        _player.Stop();
        _player.Stream = null;
    }

    /// <summary>Every picture of a GIF starts with the same three bytes.</summary>
    private static int CountGifPictures(string path)
    {
        return Regex.Matches(Convert.ToHexString(FileAccess.GetFileAsBytes(path)), "21F904").Count;
    }

    /// <summary>The area of the white pixels.</summary>
    private static Rect2I FindWhite(Image picture)
    {
        var area = new Rect2I();
        if (picture == null)
        {
            return area;
        }
        for (int y = 0; y < picture.GetHeight(); y++)
        {
            for (int x = 0; x < picture.GetWidth(); x++)
            {
                Color color = picture.GetPixel(x, y);
                if (color.R > 0.8f && color.G > 0.8f && color.B > 0.8f)
                {
                    var pixel = new Rect2I(x, y, 1, 1);
                    area = area.HasArea() ? area.Merge(pixel) : pixel;
                }
            }
        }
        return area;
    }

    /// <summary>A clip that is being written ends with .part.</summary>
    private static bool HasPartFile()
    {
        foreach (string file in DirAccess.GetFilesAt(Folder))
        {
            if (file.EndsWith(".part"))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The shape outside of the view and the window background are red.</summary>
    private static bool HasRed(Image picture)
    {
        for (int y = 0; y < picture.GetHeight(); y += 10)
        {
            for (int x = 0; x < picture.GetWidth(); x += 10)
            {
                Color color = picture.GetPixel(x, y);
                if (color.R > 0.6f && color.G < 0.4f && color.B < 0.4f)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>The background of the view is blue, checked near its lower right corner.</summary>
    private static bool IsBlue(Image picture)
    {
        Color color = picture.GetPixel(picture.GetWidth() - 10, picture.GetHeight() - 10);
        return color.B > 0.6f && color.R < 0.4f;
    }

    private static bool IsGif(byte[] bytes)
    {
        return bytes.Length > 6 && Encoding.ASCII.GetString(bytes, 0, 6) == "GIF89a";
    }

    // The song of CLIP_TEST_SONG, read from its file, else a soft low tone. The player Tone makes both quiet (-20 dB).
    private static AudioStream MakeTone()
    {
        string path = OS.GetEnvironment("CLIP_TEST_SONG");
        if (FileAccess.FileExists(path))
        {
            var song = AudioStreamMP3.LoadFromFile(path);
            song.Loop = true;
            song.LoopOffset = SongFrom;
            return song;
        }
        byte[] data = new byte[MixRate * 2];
        for (int i = 0; i < MixRate; i++)
        {
            short sample = (short)(Math.Sin(Math.Tau * 220.0 * i / MixRate) * 32000.0);
            data[i * 2] = (byte)sample;
            data[i * 2 + 1] = (byte)(sample >> 8);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = MixRate, LoopMode = AudioStreamWav.LoopModeEnum.Forward, LoopEnd = MixRate, Data = data };
    }

    private static void RemoveClips()
    {
        foreach (string folder in new[] { Folder.PathJoin("own"), Folder })
        {
            if (!DirAccess.DirExistsAbsolute(folder))
            {
                continue;
            }
            foreach (string file in DirAccess.GetFilesAt(folder))
            {
                DirAccess.RemoveAbsolute(folder.PathJoin(file));
            }
            DirAccess.RemoveAbsolute(folder);
        }
    }

    private void OnStateChanged(ClipRecorderServer.State state)
    {
        _states.Add(state);
    }

    private void OnRecordingSaved(string path)
    {
        _savedPaths.Add(path);
    }

    private void OnRecordingFailed(string path, Error error)
    {
        _failedPaths.Add(path);
    }
}
