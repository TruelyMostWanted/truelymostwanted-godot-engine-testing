using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AnimatedImages;

/// <summary>Checks of Animated Images (AnimatedImage, AnimatedImageTexture and the two importers). Same tests as
/// scripts/gd/Test.gd. The checks of broken files print engine errors and one warning on purpose.</summary>
public partial class Test : FeatureTest
{
    private const string Fire = "res://resources/fire.gif"; // 24 frames, 2.4 s, forever.
    private const string Enemy = "res://resources/enemy_walk.gif"; // Imported as SpriteFrames, 8 frames of 100 ms.
    private const string Wave = "res://resources/wave.apng"; // 8 frames of 100 ms, forever.
    private const string Emote = "res://resources/emote.png"; // 4 frames of 100 ms, plays twice.
    private const string Still = "res://resources/still.png";

    // Play times are measured on the clock "game", because the animation follows it and it leaves out most of a long frame.
    // One game frame moves it by 0.15 s at most and shows one new picture at most: 4 pictures of 0.1 s end after 0.4 to 0.6 s.
    private const double OnePlayMin = 0.399;
    private const double OnePlayMax = 0.65;

    protected override async Task RunTests()
    {
        TestImport();
        await TestNodes();
        await TestStart();
        await TestPauseAndRestart();
        TestJump();
        await TestSpeed();
        await TestLoopAndEnd();
        await TestPlayTime();
        await TestClock();
        await TestCopy();
        TestMipmaps();
        await TestSlowDevice();
        TestLoadAtRuntime();
        TestQuestions();
        TestSpriteFrames();
        TestBrokenFiles();
    }

    private async Task NextFrame() => await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitUntil(Func<bool> condition, ulong timeoutMsec = 8000)
    {
        ulong start = Time.GetTicksMsec();
        while (!condition())
        {
            if (Time.GetTicksMsec() - start > timeoutMsec)
            {
                return false;
            }

            await NextFrame();
        }

        return true;
    }

    private async Task WaitMsec(int msec)
    {
        SceneTreeTimer timer = GetTree().CreateTimer(timeSec: msec / 1000.0, processAlways: true, processInPhysics: false, ignoreTimeScale: true);
        await ToSignal(source: timer, signal: SceneTreeTimer.SignalName.Timeout);
    }

    /// <summary>An own player of a file.</summary>
    private static AnimatedImageTexture NewPlayer(string path) => (AnimatedImageTexture)GD.Load<AnimatedImageTexture>(path: path).Duplicate();

    private static double GameTime() => TimeServer.ClockGetTime(name: "game");

    private static bool IsOnePlay(double seconds) => seconds >= OnePlayMin && seconds < OnePlayMax;

    /// <summary>Plays the emote once and returns the seconds on the clock "game", or -1 if it does not end.</summary>
    private async Task<double> PlayOnce(float speedScale, int longFrameMsec = 0)
    {
        AnimatedImageTexture emote = NewPlayer(path: Emote);
        emote.LoopMode = AnimatedImageTexture.LoopModeEnum.Once;
        emote.SpeedScale = speedScale;
        double end = -1.0;
        emote.Finished += () => end = GameTime();
        double start = GameTime();
        emote.GetRid();
        if (longFrameMsec > 0)
        {
            await WaitUntil(() => emote.CurrentFrame == 1);
            OS.DelayMsec(msec: longFrameMsec);
        }

        return await WaitUntil(() => end >= 0.0) ? end - start : -1.0;
    }

    private void TestImport()
    {
        Expect(GD.Load(path: Fire) is AnimatedImageTexture, "a GIF is an AnimatedImageTexture");
        Expect(GD.Load(path: Wave) is AnimatedImageTexture, "an APNG is an AnimatedImageTexture");
        Expect(GD.Load(path: Emote) is AnimatedImageTexture, "a PNG with an animation is an AnimatedImageTexture");
        Expect(GD.Load(path: Still) is CompressedTexture2D, "a still PNG is a normal texture");
        Expect(GD.Load(path: Enemy) is SpriteFrames, "a GIF imported as SpriteFrames");
    }

    private async Task TestNodes()
    {
        AnimatedImageTexture[] fires = [NewPlayer(path: Fire), NewPlayer(path: Fire), NewPlayer(path: Fire)];
        Node[] nodes =
        [
            new TextureRect { Texture = fires[0] },
            new Sprite2D { Texture = fires[1] },
            new Sprite3D { Texture = fires[2] },
        ];
        for (int i = 0; i < nodes.Length; i++)
        {
            AnimatedImageTexture fire = fires[i];
            AddChild(node: nodes[i]);
            Expect(await WaitUntil(() => fire.CurrentFrame > 0), $"it moves on a {nodes[i].GetClass()}");
            nodes[i].QueueFree();
        }
    }

    private async Task TestStart()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        await WaitMsec(150);
        Expect(!fire.IsPlaying(), "it does not play before the first use");
        ExpectEqual(fire.CurrentFrame, 0, "it waits at frame 0");
        fire.GetRid();
        Expect(fire.IsPlaying(), "it plays after the first use");
    }

    private async Task TestPauseAndRestart()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        fire.GetRid();
        await WaitUntil(() => fire.CurrentFrame == 2);
        fire.Paused = true;
        await WaitMsec(200);
        ExpectEqual(fire.CurrentFrame, 2, "paused holds the frame");
        Expect(!fire.IsPlaying(), "paused does not play");
        fire.Paused = false;
        Expect(await WaitUntil(() => fire.CurrentFrame == 3), "it goes on from there");
        fire.Restart();
        ExpectEqual(fire.CurrentFrame, 0, "restart goes back to frame 0");
    }

    private void TestJump()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        fire.CurrentFrame = 20;
        ExpectEqual(fire.CurrentFrame, 20, "jump ahead");
        Expect(fire.GetImage().GetData().SequenceEqual(fire.AnimatedImage.GetFrameImage(frame: 20).GetData()), "the picture of the frame");
        fire.CurrentFrame = 3;
        Expect(fire.GetImage().GetData().SequenceEqual(fire.AnimatedImage.GetFrameImage(frame: 3).GetData()), "the picture after a jump back");
    }

    private async Task TestSpeed()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        fire.SpeedScale = 0.0f;
        fire.GetRid();
        await WaitMsec(200);
        ExpectEqual(fire.CurrentFrame, 0, "speed 0 stands still");
        await NextFrame(); // The animation has just looked at the clock, so both count from the same time.
        fire.SpeedScale = 4.0f;
        double start = GameTime();
        await WaitUntil(() => fire.CurrentFrame == 16);
        double seconds = GameTime() - start;
        Expect(seconds >= 0.399 && seconds < 1.2, $"16 frames of 100 ms at speed 4 in about 0.4 s: {seconds:F3}");
    }

    private async Task TestLoopAndEnd()
    {
        int ends = 0;
        double endTime = 0.0;
        AnimatedImageTexture emote = NewPlayer(path: Emote);
        ExpectEqual(emote.LoopMode, AnimatedImageTexture.LoopModeEnum.FromFile, "the loop mode is LOOP_FROM_FILE");
        emote.Finished += () =>
        {
            ends++;
            endTime = GameTime();
        };
        double start = GameTime();
        emote.GetRid();
        Expect(await WaitUntil(() => ends == 1), "finished comes");
        double seconds = endTime - start;
        Expect(seconds >= 2.0 * OnePlayMin && seconds < 2.0 * OnePlayMax, $"after two plays of 0.4 s: {seconds:F3}");
        ExpectEqual(emote.CurrentFrame, 3, "the last frame stays");
        Expect(!emote.IsPlaying(), "it does not play after the end");

        emote.LoopMode = AnimatedImageTexture.LoopModeEnum.Once;
        emote.Restart();
        start = GameTime();
        Expect(await WaitUntil(() => ends == 2), "finished comes after one play");
        seconds = endTime - start;
        Expect(IsOnePlay(seconds: seconds), $"one play of 0.4 s: {seconds:F3}");

        emote.LoopMode = AnimatedImageTexture.LoopModeEnum.Forever;
        emote.Restart();
        await WaitMsec(1000);
        Expect(emote.IsPlaying(), "LOOP_FOREVER does not end");
        ExpectEqual(ends, 2, "finished does not come");
    }

    private async Task TestPlayTime()
    {
        ulong start = Time.GetTicksMsec();
        double seconds = await PlayOnce(speedScale: 1.0f, longFrameMsec: 600);
        ulong msec = Time.GetTicksMsec() - start;
        Expect(msec >= 600, $"a play with a long frame of 600 ms, real time: {msec}");
        Expect(IsOnePlay(seconds: seconds), $"it is still one play of 0.4 s: {seconds:F3}");

        // The check itself: it has to see a wrong play time.
        seconds = await PlayOnce(speedScale: 4.0f);
        Expect(seconds >= 0.0 && !IsOnePlay(seconds: seconds), $"a play that is too short is seen: {seconds:F3}");
        seconds = await PlayOnce(speedScale: 0.5f);
        Expect(seconds >= 0.0 && !IsOnePlay(seconds: seconds), $"a play that is too long is seen: {seconds:F3}");
    }

    private async Task TestClock()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        AnimatedImageTexture circle = NewPlayer(path: Fire);
        ExpectEqual(fire.Clock.ToString(), "game", "the clock is game");
        circle.Clock = "always";
        fire.GetRid();
        circle.GetRid();
        GetTree().Paused = true;
        await WaitMsec(50);
        int frame = fire.CurrentFrame;
        Expect(await WaitUntil(() => circle.CurrentFrame > 2), "always goes on while the game is paused");
        ExpectEqual(fire.CurrentFrame, frame, "game stops with the game");
        GetTree().Paused = false;
        Expect(await WaitUntil(() => fire.CurrentFrame > frame), "game goes on with the game");
    }

    private async Task TestCopy()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        fire.GetRid();
        fire.CurrentFrame = 10;
        AnimatedImageTexture copy = (AnimatedImageTexture)fire.Duplicate();
        ExpectEqual(copy.CurrentFrame, 0, "the copy starts at frame 0");
        Expect(copy.AnimatedImage == fire.AnimatedImage, "both share the file");
        copy.GetRid();
        fire.Paused = true;
        Expect(await WaitUntil(() => copy.CurrentFrame == 1), "the copy has its own time");
        ExpectEqual(fire.CurrentFrame, 10, "the first one stays");
    }

    private void TestMipmaps()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        Rid rid = fire.GetRid();
        Expect(!fire.Mipmaps, "mipmaps are off");
        fire.Mipmaps = true;
        Expect(fire.GetImage().HasMipmaps(), "the picture has mipmaps");
        ExpectEqual(fire.GetRid(), rid, "the texture stays the same");
        fire.Mipmaps = false;
        Expect(!fire.GetImage().HasMipmaps(), "the picture has no mipmaps");
    }

    private async Task TestSlowDevice()
    {
        AnimatedImageTexture fire = NewPlayer(path: Fire);
        fire.GetRid();
        int skipped = 0;
        int before = 0;
        for (int i = 0; i < 12; i++)
        {
            OS.DelayMsec(msec: 150);
            await NextFrame();
            if (fire.CurrentFrame > before + 1)
            {
                skipped++;
            }

            before = fire.CurrentFrame;
        }

        ExpectEqual(skipped, 0, "no frame is skipped");
        Expect(before > 3, $"it goes on: frame {before}");
    }

    private void TestLoadAtRuntime()
    {
        byte[] data = GD.Load<AnimatedImageTexture>(path: Fire).AnimatedImage.Data;
        AnimatedImage fromBytes = AnimatedImage.LoadFromBuffer(buffer: data);
        ExpectEqual(fromBytes.GetFrameCount(), 24, "from bytes");
        using (FileAccess file = FileAccess.Open(path: "user://fire.gif", flags: FileAccess.ModeFlags.Write))
        {
            file.StoreBuffer(buffer: data);
        }

        AnimatedImage fromFile = AnimatedImage.LoadFromFile(path: "user://fire.gif");
        Expect(fromFile.Data.SequenceEqual(data), "from user://");
        DirAccess.RemoveAbsolute(path: "user://fire.gif");
        AnimatedImageTexture texture = AnimatedImageTexture.CreateFromAnimatedImage(animatedImage: fromFile);
        Expect(texture.AnimatedImage == fromFile, "a texture from it");
        ExpectEqual(texture.GetSize(), new Vector2(96, 96), "the texture has the size of the file");
    }

    private void TestQuestions()
    {
        AnimatedImage fire = GD.Load<AnimatedImageTexture>(path: Fire).AnimatedImage;
        ExpectEqual(fire.GetSize(), new Vector2I(96, 96), "size");
        ExpectEqual(fire.GetFrameCount(), 24, "number of frames");
        Expect(Mathf.IsEqualApprox(fire.GetFrameDuration(frame: 0), 0.1f), "time of a frame");
        Expect(Mathf.Abs(fire.GetLength() - 2.4f) < 0.001f, "length");
        ExpectEqual(fire.GetLoopCount(), 0, "plays forever");
        ExpectEqual(GD.Load<AnimatedImageTexture>(path: Emote).AnimatedImage.GetLoopCount(), 2, "plays twice");
        Image picture = fire.GetFrameImage(frame: 5);
        ExpectEqual(picture.GetSize(), new Vector2I(96, 96), "a still picture");
        ExpectEqual(picture.GetFormat(), Image.Format.Rgba8, "a still picture is RGBA8");
    }

    private void TestSpriteFrames()
    {
        SpriteFrames imported = GD.Load<SpriteFrames>(path: Enemy);
        ExpectEqual(imported.GetFrameCount(anim: "default"), 8, "the imported frames");
        Expect(Mathf.IsEqualApprox(imported.GetFrameDuration(anim: "default", idx: 0) / (float)imported.GetAnimationSpeed(anim: "default"), 0.1f), "the imported times");
        AnimatedImage once = AnimatedImage.LoadFromBuffer(buffer: GD.Load<AnimatedImageTexture>(path: Emote).AnimatedImage.Data);
        SpriteFrames made = once.CreateSpriteFrames();
        ExpectEqual(made.GetFrameCount(anim: "default"), 4, "the frames made in code");
        ExpectEqual(made.GetAnimationLoopMode(anim: "default"), SpriteFrames.LoopMode.Linear, "two plays loop");
        Expect(made.GetFrameTexture(anim: "default", idx: 2).GetImage().GetData().SequenceEqual(once.GetFrameImage(frame: 2).GetData()), "the picture of a frame");
    }

    private void TestBrokenFiles()
    {
        Expect(AnimatedImage.LoadFromBuffer(buffer: []) == null, "empty bytes give null");
        Expect(AnimatedImage.LoadFromBuffer(buffer: "hello".ToAsciiBuffer()) == null, "a text gives null");
        Expect(AnimatedImage.LoadFromFile(path: "user://missing.gif") == null, "a missing file gives null");
        Expect(AnimatedImageTexture.CreateFromAnimatedImage(animatedImage: null) == null, "no image gives null");
        Expect(new AnimatedImage().CreateSpriteFrames() == null, "an empty object gives no sprite frames");
        byte[] data = GD.Load<AnimatedImageTexture>(path: Fire).AnimatedImage.Data;
        AnimatedImage cut = AnimatedImage.LoadFromBuffer(buffer: data[..(data.Length / 2)]);
        Expect(cut != null && cut.GetFrameCount() > 0 && cut.GetFrameCount() < 24, "the good frames of a cut file stay");
    }
}
