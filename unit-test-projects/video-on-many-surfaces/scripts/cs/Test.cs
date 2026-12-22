using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.VideoOnManySurfaces;

/// <summary>
/// Checks of Video On Many Surfaces (VideoStreamPlayer.TargetTexture and OutputMode). Same tests as scripts/gd/Test.gd.
/// A headless run checks sizes, state and sound, then starts this scene in a window once per renderer to check the pixels.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Res = "res://resources/";
    private const string Scene = "res://scenes/test_cs.tscn";
    private const ulong WaitMs = 5000;
    private const float SilenceDb = -60.0f;
    private const int ByteTolerance = 2;
    private static readonly string[] Renderers = ["gl_compatibility", "mobile", "forward_plus"];
    private static readonly string[] FilmsWithSound = ["testsrc.webm", "vp8_vorbis.webm"];
    private static readonly Color Empty = new(0, 0, 0, 0);

    // A red bar of testsrc.webm and clip.ogv, in every picture.
    private static readonly Vector2I RedPixel = new(48, 16);

    private static readonly Dictionary<string, Vector2> Films = new()
    {
        ["testsrc.webm"] = new Vector2(64, 64),
        ["testsrc_alpha.webm"] = new Vector2(64, 64),
        ["vp8_vorbis.webm"] = new Vector2(64, 64),
        ["clip.ogv"] = new Vector2(64, 48),
    };

    protected override async Task RunTests()
    {
        GD.Print($"  renderer: {RenderingServer.GetCurrentRenderingMethod()}");
        TestProperties();
        await TestSize();
        await TestWrongFormat();
        await TestHiddenAndRemoved();
        await TestTwoPlayers();
        await TestTwoCopiesOfAScene();
        await TestFormatsAndSound();
        if (DisplayServer.GetName() == "headless")
        {
            TestRenderers();
            return;
        }
        await TestClearAndCopy();
        await TestOnlyNewPictures();
        await TestLastPicture();
        await TestSurfaces();
    }

    private void TestProperties()
    {
        VideoStreamPlayer player = AddPlayer("testsrc.webm", null);
        Expect(player.TargetTexture == null, "TargetTexture is null by default");
        ExpectEqual(player.OutputMode, VideoStreamPlayer.OutputModeEnum.Auto, "OutputMode is Auto by default");
        ExpectEqual(player.GetMinimumSize(), new Vector2(64, 64), "REQ-4: without a texture the player has the size of the film");
        var screen = new DrawableTexture2D();
        player.TargetTexture = screen;
        Expect(player.TargetTexture == screen, "TargetTexture keeps the texture");
        ExpectEqual(player.GetMinimumSize(), Vector2.Zero, "Auto with a texture takes no space");
        player.OutputMode = VideoStreamPlayer.OutputModeEnum.DirectAndTexture;
        ExpectEqual(player.GetMinimumSize(), new Vector2(64, 64), "Direct And Texture takes the space of the film");
        player.OutputMode = VideoStreamPlayer.OutputModeEnum.TextureOnly;
        ExpectEqual(player.GetMinimumSize(), Vector2.Zero, "Texture Only takes no space");
        GD.Print("  The next ERROR is expected: output mode 3");
        player.OutputMode = (VideoStreamPlayer.OutputModeEnum)3;
        ExpectEqual(player.OutputMode, VideoStreamPlayer.OutputModeEnum.TextureOnly, "an invalid output mode changes nothing");
        player.Free();
    }

    private async Task TestSize()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = AddPlayer("", screen);
        ExpectEqual(screen.GetSize(), new Vector2(64, 64), "REQ-6: 64 x 64 before any film is chosen");
        player.Stream = GD.Load<VideoStream>(Res + "clip.ogv");
        ExpectEqual(screen.GetSize(), new Vector2(64, 48), "REQ-6: the size of the film before the start");
        player.Play();
        await Wait(0.2);
        player.Stream = GD.Load<VideoStream>(Res + "testsrc.webm");
        player.Play();
        await Wait(0.2);
        ExpectEqual(screen.GetSize(), new Vector2(64, 64), "REQ-5, REQ-6: the size of the next film");
        player.Stream = null;
        ExpectEqual(screen.GetSize(), new Vector2(64, 64), "REQ-5: no film keeps the size");
        screen.Setup(128, 100, DrawableTexture2D.DrawableFormat.Rgba8, Empty);
        player.Stream = GD.Load<VideoStream>(Res + "clip.ogv");
        player.Play();
        await Wait(0.2);
        ExpectEqual(screen.GetSize(), new Vector2(128, 100), "REQ-7: an own size stays");
        player.Free();
    }

    private async Task TestWrongFormat()
    {
        var screen = new DrawableTexture2D();
        screen.Setup(32, 32, DrawableTexture2D.DrawableFormat.Rgbaf, Empty);
        GD.Print("  The next ERROR is expected: a texture that is not RGBA8");
        VideoStreamPlayer player = AddPlayer("testsrc.webm", screen);
        player.Play();
        Expect(await WaitUntil(() => player.StreamPosition > 0.2), "REQ-20: the film goes on with a wrong format");
        ExpectEqual(screen.GetSize(), new Vector2(32, 32), "REQ-20: the texture is not changed");
        ExpectEqual(player.GetMinimumSize(), new Vector2(64, 64), "REQ-20: in Auto the player draws itself");
        player.Free();
    }

    private async Task TestHiddenAndRemoved()
    {
        var screen = new DrawableTexture2D();
        VideoStreamPlayer player = AddPlayer("testsrc.webm", screen);
        player.Hide();
        player.Play();
        Expect(await WaitUntil(() => player.StreamPosition > 0.2), "REQ-14: a hidden player goes on");
        RemoveChild(player);
        Expect(!player.IsPlaying(), "REQ-14: a player that leaves the scene stops");
        ExpectEqual(screen.GetSize(), new Vector2(64, 64), "REQ-14: the texture keeps its size");
        ExpectSamePicture(player, "REQ-14: the texture stays as Stop() left it");
        player.Free();
    }

    private async Task TestTwoPlayers()
    {
        // The films have different sizes, so the size of the texture tells who writes.
        var screen = new DrawableTexture2D();
        VideoStreamPlayer first = AddPlayer("testsrc.webm", screen);
        first.Loop = true;
        first.Play();
        await Wait(0.2);
        VideoStreamPlayer second = AddPlayer("clip.ogv", screen);
        ExpectEqual(screen.GetSize(), new Vector2(64, 64), "REQ-15: a second player that is not started changes nothing");
        second.Play();
        int flickers = 0;
        ulong end = Time.GetTicksMsec() + 500;
        while (Time.GetTicksMsec() < end)
        {
            if (screen.GetSize() != new Vector2(64, 48))
            {
                flickers++;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ExpectEqual(flickers, 0, "REQ-15: only the player that was started last is visible");
        first.Play();
        ExpectEqual(screen.GetSize(), new Vector2(64, 64), "REQ-15: Play() brings the first player back");
        second.Play();
        ExpectEqual(screen.GetSize(), new Vector2(64, 48), "REQ-15: Play() brings the second player back");
        second.Stop();
        Expect(await WaitUntil(() => screen.GetSize() == new Vector2(64, 64)), "REQ-15: the first player takes over when the second stops");
        first.Free();
        second.Free();
    }

    private async Task TestTwoCopiesOfAScene()
    {
        foreach (bool local in new[] { false, true })
        {
            var screen = new DrawableTexture2D { ResourceLocalToScene = local };
            var tv = new Control { Name = "TV" };
            var tvPlayer = new VideoStreamPlayer { Name = "Player", TargetTexture = screen };
            tv.AddChild(tvPlayer);
            tvPlayer.Owner = tv;
            var tvSurface = new TextureRect { Name = "Surface", Texture = screen };
            tv.AddChild(tvSurface);
            tvSurface.Owner = tv;
            var scene = new PackedScene();
            ExpectEqual(scene.Pack(tv), Error.Ok, "the TV scene is packed");
            tv.Free();
            Node first = scene.Instantiate();
            Node second = scene.Instantiate();
            AddChild(first);
            AddChild(second);
            Texture2D firstTexture = first.GetNode<TextureRect>("Surface").Texture;
            Texture2D secondTexture = second.GetNode<TextureRect>("Surface").Texture;
            if (local)
            {
                var firstPlayer = first.GetNode<VideoStreamPlayer>("Player");
                var secondPlayer = second.GetNode<VideoStreamPlayer>("Player");
                firstPlayer.Stream = GD.Load<VideoStream>(Res + "testsrc.webm");
                secondPlayer.Stream = GD.Load<VideoStream>(Res + "clip.ogv");
                firstPlayer.Play();
                secondPlayer.Play();
                await Wait(0.3);
                ExpectEqual(firstTexture.GetSize(), new Vector2(64, 64), "REQ-16: Local to Scene, the first copy shows its film");
                ExpectEqual(secondTexture.GetSize(), new Vector2(64, 48), "REQ-16: Local to Scene, the second copy shows another film");
                ExpectSamePicture(firstPlayer, "REQ-16: the picture of the first copy");
                ExpectSamePicture(secondPlayer, "REQ-16: the picture of the second copy");
            }
            else
            {
                Expect(firstTexture == secondTexture, "REQ-16: without Local to Scene the copies share the texture");
            }
            first.Free();
            second.Free();
        }
    }

    private async Task TestFormatsAndSound()
    {
        foreach (string busName in new[] { "Film", "Other" })
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, busName);
        }
        int filmBus = AudioServer.GetBusIndex("Film");
        int otherBus = AudioServer.GetBusIndex("Other");
        foreach ((string fileName, Vector2 size) in Films)
        {
            var screen = new DrawableTexture2D();
            VideoStreamPlayer player = AddPlayer(fileName, screen);
            player.Bus = "Film";
            player.Play();
            float filmPeak = -200.0f;
            float otherPeak = -200.0f;
            ulong end = Time.GetTicksMsec() + WaitMs;
            while (player.IsPlaying() && Time.GetTicksMsec() < end)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                filmPeak = Math.Max(filmPeak, AudioServer.GetBusPeakVolumeLeftDb(filmBus, 0));
                otherPeak = Math.Max(otherPeak, AudioServer.GetBusPeakVolumeLeftDb(otherBus, 0));
            }
            Expect(!player.IsPlaying(), $"REQ-25: {fileName} plays to its end");
            ExpectEqual(screen.GetSize(), size, $"REQ-25: {fileName} is in the texture");
            ExpectSamePicture(player, $"REQ-25: {fileName}, the picture of the player");
            if (FilmsWithSound.Contains(fileName))
            {
                Expect(filmPeak > SilenceDb, $"REQ-25: {fileName}, the sound is on the bus of the player ({filmPeak:F1} dB)");
                Expect(otherPeak < SilenceDb, $"REQ-25: {fileName}, no sound on another bus");
            }
            player.Free();
        }
        AudioServer.RemoveBus(otherBus);
        AudioServer.RemoveBus(filmBus);
    }

    private void TestRenderers()
    {
        bool noDisplay = OS.GetName() == "Linux" && !OS.HasEnvironment("DISPLAY") && !OS.HasEnvironment("WAYLAND_DISPLAY");
        if (noDisplay || !OS.HasFeature("pc"))
        {
            GD.Print("  SKIP  pixels in the three renderers (needs a desktop with a display)");
            return;
        }
        foreach (string renderer in Renderers)
        {
            string[] args = ["--rendering-method", renderer, "--audio-driver", "Dummy", "--path", ProjectSettings.GlobalizePath("res://"), Scene];
            var output = new Godot.Collections.Array();
            int code = OS.Execute(OS.GetExecutablePath(), args, output, true);
            string text = output[0].AsString();
            bool passed = code == 0 && text.Contains("renderer: " + renderer) && !text.Contains("SCRIPT ERROR");
            if (!Expect(passed, $"REQ-24: all checks pass in a window with {renderer}"))
            {
                GD.Print(text);
            }
        }
    }

    private async Task TestClearAndCopy()
    {
        // The film has colors below its transparent pixels: blending would turn them black.
        var copy = new DrawableTexture2D();
        VideoStreamPlayer player = AddPlayer("vp8_alpha.webm", copy);
        await PauseAt(player, 0.2);
        int hiddenColors = 0;
        Image picture = player.GetVideoTexture().GetImage();
        for (int x = 0; x < picture.GetWidth(); x++)
        {
            Color color = picture.GetPixel(x, 16);
            if (color.A == 0.0f && color.R + color.G + color.B > 0.1f)
            {
                hiddenColors++;
            }
        }
        Expect(hiddenColors > 0, "the film has colors below transparent pixels");
        ExpectSamePicture(player, "REQ-3, REQ-8: cleared and copied, nothing is blended");
        player.Free();

        // 64 x 48 in 128 x 128 is 128 x 96, with 16 empty pixels above and below.
        var square = new DrawableTexture2D();
        square.Setup(128, 128, DrawableTexture2D.DrawableFormat.Rgba8, Colors.White);
        player = AddPlayer("clip.ogv", square);
        await PauseAt(player, 0.2);
        Image fitted = square.GetImage();
        ExpectEqual(fitted.GetPixel(64, 0), Empty, "REQ-7: transparent above the film");
        ExpectEqual(fitted.GetPixel(64, 15), Empty, "REQ-7: transparent up to the film");
        ExpectEqual(fitted.GetPixel(64, 16).A, 1.0f, "REQ-7: the first row of the film");
        ExpectEqual(fitted.GetPixel(64, 111).A, 1.0f, "REQ-7: the last row of the film");
        ExpectEqual(fitted.GetPixel(64, 112), Empty, "REQ-7: transparent below the film");
        Expect(IsRed(fitted, RedPixel * 2 + new Vector2I(0, 16)), "REQ-7: the film is not distorted");
        player.Free();
    }

    private async Task TestOnlyNewPictures()
    {
        var screen = new DrawableTexture2D();
        screen.Setup(128, 128, DrawableTexture2D.DrawableFormat.Rgba8, Empty);
        VideoStreamPlayer player = AddPlayer("clip.ogv", screen);
        await PauseAt(player, 0.2);
        Image white = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        white.Fill(Colors.White);
        screen.BlitRect(new Rect2I(0, 0, 4, 4), ImageTexture.CreateFromImage(white), Colors.Red);
        await Wait(0.3);
        Expect(IsRed(screen.GetImage(), new Vector2I(1, 1)), "REQ-12: a drawn pixel stays while the film is paused");
        player.Paused = false;
        Expect(await WaitUntil(() => screen.GetImage().GetPixel(1, 1) == Empty), "REQ-3: the next picture clears the whole texture");
        player.Free();
    }

    private async Task TestLastPicture()
    {
        foreach (string fileName in new[] { "testsrc.webm", "clip.ogv" })
        {
            var screen = new DrawableTexture2D();
            VideoStreamPlayer player = AddPlayer(fileName, screen);
            player.Play();
            await WaitUntil(() => !player.IsPlaying());
            Expect(IsRed(screen.GetImage(), RedPixel), $"REQ-26: {fileName}, the last picture stays in the texture");
            Expect(IsRed(player.GetVideoTexture().GetImage(), RedPixel), $"REQ-26: {fileName}, the last picture stays in the player");
            ExpectSamePicture(player, $"REQ-12: {fileName}, the same picture at the end");

            player.Play();
            player.StreamPosition = 0.5;
            await PauseAt(player, 0.5);
            ExpectSamePicture(player, $"REQ-12: {fileName}, the same picture after a jump");
            byte[] before = screen.GetImage().GetData();
            player.Stream = null;
            Expect(screen.GetImage().GetData().SequenceEqual(before), $"REQ-5: {fileName}, without a film the last picture stays");

            player.Stream = GD.Load<VideoStream>(Res + fileName);
            player.Paused = false;
            player.Play();
            await WaitUntil(() => player.StreamPosition > 0.2);
            player.Stop();
            ExpectSamePicture(player, $"REQ-12: {fileName}, the same picture after Stop()");

            player.TargetTexture = null;
            player.Play();
            await WaitUntil(() => !player.IsPlaying());
            Expect(IsRed(player.GetVideoTexture().GetImage(), RedPixel), $"REQ-26: {fileName}, the last picture stays without a texture too");
            player.Free();
        }
    }

    private async Task TestSurfaces()
    {
        // Four places of 64 x 64 pixels: a control, a 2D node, a 3D material and the player itself.
        var screen = new DrawableTexture2D();
        var viewport = new SubViewport
        {
            Size = new Vector2I(256, 64),
            OwnWorld3D = true,
            TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);
        viewport.AddChild(new TextureRect { Texture = screen });
        viewport.AddChild(new Sprite2D { Texture = screen, Position = new Vector2(96, 32) });
        var material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = screen };
        var quad = new QuadMesh { Size = new Vector2(64, 64) };
        viewport.AddChild(new MeshInstance3D { Mesh = quad, MaterialOverride = material, Position = new Vector3(32, 0, 0) });
        viewport.AddChild(new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 64, Position = new Vector3(0, 0, 10) });
        var player = new VideoStreamPlayer
        {
            Position = new Vector2(192, 0),
            Stream = GD.Load<VideoStream>(Res + "testsrc.webm"),
            TargetTexture = screen,
        };
        viewport.AddChild(player);
        await PauseAt(player, 0.2);

        Image picture = await Render(viewport);
        Expect(IsRed(picture, RedPixel), "REQ-2: the film on a control");
        Expect(IsRed(picture, RedPixel + new Vector2I(64, 0)), "REQ-2: the film on a 2D node");
        Expect(IsRed(picture, RedPixel + new Vector2I(128, 0)), "REQ-2: the film on a 3D material");
        Expect(!IsRed(picture, RedPixel + new Vector2I(192, 0)), "Auto with a texture: the player does not draw itself");
        player.OutputMode = VideoStreamPlayer.OutputModeEnum.DirectAndTexture;
        picture = await Render(viewport);
        Expect(IsRed(picture, RedPixel + new Vector2I(192, 0)), "Direct And Texture: the player draws itself");
        player.OutputMode = VideoStreamPlayer.OutputModeEnum.Auto;
        player.TargetTexture = null;
        picture = await Render(viewport);
        Expect(IsRed(picture, RedPixel + new Vector2I(192, 0)), "REQ-4: without a texture the player draws itself");
        Expect(IsRed(picture, RedPixel), "the last picture stays on the surfaces when the link ends");
        viewport.Free();
    }

    private VideoStreamPlayer AddPlayer(string fileName, DrawableTexture2D screen)
    {
        var player = new VideoStreamPlayer();
        if (fileName != "")
        {
            player.Stream = GD.Load<VideoStream>(Res + fileName);
        }
        player.TargetTexture = screen;
        AddChild(player);
        return player;
    }

    private async Task PauseAt(VideoStreamPlayer player, double position)
    {
        player.Play();
        await WaitUntil(() => player.StreamPosition > position);
        player.Paused = true;
    }

    private async Task Wait(double seconds)
        => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task<bool> WaitUntil(Func<bool> condition)
    {
        ulong end = Time.GetTicksMsec() + WaitMs;
        while (!condition() && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        return condition();
    }

    private async Task<Image> Render(SubViewport viewport)
    {
        for (int i = 0; i < 2; i++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        return viewport.GetTexture().GetImage();
    }

    private static bool IsRed(Image image, Vector2I pixel)
    {
        Color color = image.GetPixelv(pixel);
        return color.R > 0.8f && color.G < 0.2f && color.B < 0.2f && color.A > 0.8f;
    }

    /// <summary>Compares the target texture with the picture of the player. Without a renderer there are no pixels to compare.</summary>
    private void ExpectSamePicture(VideoStreamPlayer player, string message)
    {
        if (DisplayServer.GetName() == "headless")
        {
            return;
        }
        Image picture = player.GetVideoTexture().GetImage();
        picture.Convert(Image.Format.Rgba8);
        byte[] expected = picture.GetData();
        byte[] actual = player.TargetTexture.GetImage().GetData();
        if (!ExpectEqual(actual.Length, expected.Length, message + ", bytes"))
        {
            return;
        }
        int difference = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            difference = Math.Max(difference, Math.Abs(actual[i] - expected[i]));
        }
        Expect(difference <= ByteTolerance, $"{message} (largest difference {difference} of 255)");
    }
}
