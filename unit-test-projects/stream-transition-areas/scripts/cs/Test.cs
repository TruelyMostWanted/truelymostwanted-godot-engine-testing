using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.StreamTransitionAreas;

/// <summary>
/// AudioStreamTransitionArea2D and 3D (#3010) from C#: the gate, the API of both nodes and an autoload.
/// All other places are in scripts/gd/Test.gd. The songs are silent: the tests check streams, gains and times.
/// </summary>
public partial class Test : FeatureTest
{
    private readonly AudioStreamWav _city = MakeSong();
    private readonly AudioStreamWav _rainSong = MakeSong();

    protected override async Task RunTests()
    {
        await TestGate3D();
        await TestGate2D();
        await TestAutoload();
    }

    // example_gate_check, set_by_script_check, command_by_script_check
    private async Task TestGate3D()
    {
        Node world = AddWorld();
        var area = new AudioStreamTransitionArea3D();
        area.AddChild(MakeBox3D(width: 10.0f));
        area.SetEnterChange(player: "../Music", stream: _city, transition: MakeTransition(seconds: 1.0f));
        area.SetEnterFadeOut(player: "../Rain", transition: MakeTransition(seconds: 0.5f));
        area.SetExitFadeOut(player: "../Music", transition: MakeTransition(seconds: 0.5f));
        area.SetExitChange(player: "../Rain", stream: _rainSong, transition: MakeTransition(seconds: 0.5f));
        area.SetEnterChange(player: "../Crowd", stream: _city);
        area.SetEnterCommand(player: "../Crowd", command: MakeVolume());
        ExpectEqual(area.EnterChangeCount, 3, "command_by_script_check: 3D, the command replaces the change of its player");
        ExpectEqual(area.GetEnterChangeStream(player: "../Music"), _city, "set_by_script_check: 3D, On Enter reads back its stream");
        ExpectEqual(area.GetExitChangeStream(player: "../Rain"), _rainSong, "set_by_script_check: 3D, On Exit reads back its stream");
        Expect(area.GetEnterChangeStream(player: "../Rain") == null, "set_by_script_check: 3D, a fade out has no stream");
        ExpectEqual((AudioStreamTransitionArea3D.Action)(int)area.Get("enter_changes/2/action"), AudioStreamTransitionArea3D.Action.RunCommand, "command_by_script_check: 3D, the action of the row");
        GD.Print("  expected error: the audio command is null");
        area.SetEnterCommand(player: "../Crowd", command: null);
        ExpectEqual(area.EnterChangeCount, 3, "command_by_script_check: 3D, no command changes nothing");
        world.AddChild(area);

        var body = new CharacterBody3D { Position = new Vector3(-20, 0, 0) };
        body.AddChild(MakeBox3D(width: 1.0f));
        world.AddChild(body);
        await Physics();
        Expect(!Player(world, "Music").Playing, "example_gate_check: 3D, no music outside");
        body.Position = Vector3.Zero;
        await CheckCity(world, "3D");
        body.Position = new Vector3(-20, 0, 0);
        await CheckOutside(world, "3D");

        area.RemoveEnterChange(player: "../Crowd");
        area.RemoveExitChange(player: "../Rain");
        ExpectEqual(area.EnterChangeCount, 2, "set_by_script_check: 3D, a removed change of On Enter");
        ExpectEqual(area.ExitChangeCount, 1, "set_by_script_check: 3D, a removed change of On Exit");
        area.RequiredBodies = 0;
        ExpectEqual(area.RequiredBodies, 1, "set_by_script_check: 3D, RequiredBodies is at least 1");
        world.Free();
    }

    private async Task TestGate2D()
    {
        Node world = AddWorld();
        var area = new AudioStreamTransitionArea2D();
        area.AddChild(MakeBox2D(width: 1000.0f));
        area.SetEnterChange(player: "../Music", stream: _city, transition: MakeTransition(seconds: 1.0f));
        area.SetEnterFadeOut(player: "../Rain", transition: MakeTransition(seconds: 0.5f));
        area.SetEnterCommand(player: "../Crowd", command: MakeVolume());
        area.SetExitFadeOut(player: "../Music", transition: MakeTransition(seconds: 0.5f));
        area.SetExitChange(player: "../Rain", stream: _rainSong, transition: MakeTransition(seconds: 0.5f));
        ExpectEqual(area.GetEnterChangeStream(player: "../Music"), _city, "set_by_script_check: 2D, On Enter reads back its stream");
        world.AddChild(area);

        var body = new CharacterBody2D { Position = new Vector2(-2000, 0) };
        body.AddChild(MakeBox2D(width: 100.0f));
        world.AddChild(body);
        await Physics();
        body.Position = Vector2.Zero;
        await CheckCity(world, "2D");
        body.Position = new Vector2(-2000, 0);
        await CheckOutside(world, "2D");
        world.Free();
    }

    // autoload_player_check
    private async Task TestAutoload()
    {
        var music = GetNode<AudioStreamPlayer>(path: "/root/GameMusic");
        AudioStreamPlayback playback = null;
        for (int i = 0; i < 2; i++)
        {
            var area = new AudioStreamTransitionArea3D();
            area.AddChild(MakeBox3D(width: 10.0f));
            area.SetEnterChange(player: "/root/GameMusic", stream: _city, transition: MakeTransition(seconds: 0.2f));
            var body = new CharacterBody3D();
            body.AddChild(MakeBox3D(width: 1.0f));
            var level = new Node();
            level.AddChild(area);
            level.AddChild(body);
            AddChild(level);
            await Physics();
            await Wait(seconds: 0.4);
            ExpectEqual(music.Stream, _city, $"autoload_player_check: level {i + 1} changes the autoload");
            playback ??= music.GetStreamPlayback();
            level.Free();
            await Physics();
            ExpectEqual(music.GetStreamPlayback(), playback, $"autoload_player_check: the song goes on after level {i + 1}");
            Expect(music.Playing && !music.IsFading(), $"autoload_player_check: it stays loud after level {i + 1}");
        }
        music.Stop();
    }

    private async Task CheckCity(Node world, string dimension)
    {
        await Physics();
        ExpectEqual(Player(world, "Music").Stream, _city, $"example_gate_check: {dimension}, the city music starts");
        await Wait(seconds: 1.05);
        ExpectEqual(Player(world, "Music").GetFadeGain(), 1.0f, $"example_gate_check: {dimension}, at full volume after 1 s");
        Expect(!Player(world, "Rain").Playing, $"set_by_script_check: {dimension}, no rain in the city");
        Expect(Mathf.IsEqualApprox(Player(world, "Crowd").VolumeDb, -6.0f), $"command_by_script_check: {dimension}, the crowd is at -6 dB");
    }

    private async Task CheckOutside(Node world, string dimension)
    {
        await Physics();
        await Wait(seconds: 0.6);
        Expect(!Player(world, "Music").Playing, $"set_by_script_check: {dimension}, no music outside");
        Expect(Player(world, "Rain").Playing, $"set_by_script_check: {dimension}, the rain is back");
    }

    private Node AddWorld()
    {
        var world = new Node { Name = "City" };
        world.AddChild(new AudioStreamPlayer { Name = "Music" });
        world.AddChild(new AudioStreamPlayer { Name = "Rain", Stream = _rainSong, Autoplay = true });
        world.AddChild(new AudioStreamPlayer { Name = "Crowd" });
        AddChild(world);
        return world;
    }

    private static AudioStreamPlayer Player(Node world, string name) => world.GetNode<AudioStreamPlayer>(path: name);

    private static CollisionShape3D MakeBox3D(float width)
    {
        return new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(width, 4, 4) } };
    }

    private static CollisionShape2D MakeBox2D(float width)
    {
        return new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(width, 400) } };
    }

    private static AudioStreamWav MakeSong() => new() { MixRate = 8000, Data = new byte[30 * 8000] };

    private static AudioStreamTransition MakeTransition(float seconds)
    {
        return new AudioStreamTransition { FadeInDuration = seconds, FadeOutDuration = seconds };
    }

    private static AudioCommand MakeVolume()
    {
        return new AudioCommand { Command = AudioCommand.CommandEnum.SetVolume, VolumeDb = -6.0f, FadeTime = 0.5f };
    }

    private async Task Physics()
    {
        for (int i = 0; i < 5; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private async Task Wait(double seconds)
    {
        await ToSignal(GetTree().CreateTimer(timeSec: seconds), SceneTreeTimer.SignalName.Timeout);
    }
}
