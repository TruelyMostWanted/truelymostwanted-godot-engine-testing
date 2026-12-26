using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AudioCommandsOnPlayers;

/// <summary>
/// Test of Audio Commands On Players (#1589): Execute() and ExecuteCommands() of the three players and the three speakers,
/// and the playlist moves through AudioStreamPlayerServer. Same tests as scripts/gd/Test.gd.
/// Runs headless with the dummy audio driver: it checks signals and values, not sound. A check waits for a signal, not for a fixed time.
/// </summary>
public partial class Test : FeatureTest
{
    private const string CommandsPath = "res://resources/jukebox_commands.tres";
    private const string RadioPath = "res://resources/radio.tres";
    private const string TonePath = "res://resources/tone.tres";
    private const string RockPath = "res://resources/station_rock.tres";
    private const string ChangePath = "res://resources/station_change.tres";
    // Longest wait for a change.
    private const ulong TimeoutMsec = 5000;

    /// <summary>One player in the tree and the songs that it named. The three players share only Node.</summary>
    private sealed class Radio
    {
        public Node Node;
        public Func<AudioCommand, Error> Execute;
        public Func<AudioCommands, Error> ExecuteCommands;
        public Action Play;
        public Func<bool> Playing;
        public Func<float> VolumeDb;
        public Func<float> PitchScale;
        public Func<string> StreamPath;
        public Func<bool> IsFading;
        public Func<float> FadeGain;
        public Func<AudioStreamPlayback> Playback;
        public Func<float> Position;
        public readonly List<long> Tracks = [];

        public void OnTrackChanged(long index, AudioStream stream) => Tracks.Add(index);
    }

    /// <summary>One speaker in the tree. The three speakers share only Node.</summary>
    private sealed class Speaker
    {
        public Node Node;
        public Func<AudioCommand, Error> Execute;
        public Func<AudioCommands, Error> ExecuteCommands;
        public Func<float> VolumeDb;
    }

    protected override async Task RunTests()
    {
        TestApi();
        TestSavedList();
        foreach (Func<AudioStream, string, Radio> add in new Func<AudioStream, string, Radio>[] { Plain, In2D, In3D })
        {
            TestOnePlayer(add);
            TestList(add);
            await TestPlaylistMoves(add);
            await TestUseTransition(add);
        }
        await TestCoin();
        await TestSameList();
        await TestServer();
        await TestSpeaker(PlainSpeaker());
        await TestSpeaker(Speaker2D());
        await TestSpeaker(Speaker3D());
    }

    private void TestApi()
    {
        foreach (string type in new[] { "AudioStreamPlayer", "AudioStreamPlayer2D", "AudioStreamPlayer3D", "AudioSpeaker", "AudioSpeaker2D", "AudioSpeaker3D" })
        {
            Expect(ClassDB.ClassHasMethod(type, "execute"), $"REQ-22: {type} has execute()");
            Expect(ClassDB.ClassHasMethod(type, "execute_commands"), $"REQ-22: {type} has execute_commands()");
        }
        ExpectEqual((int)AudioCommand.CommandEnum.RestartTrack, 20, "REQ-22: the value of RestartTrack");
        ExpectEqual((int)AudioCommand.CommandEnum.FinishTrack, 21, "REQ-22: the value of FinishTrack");
        ExpectEqual((int)AudioCommand.CommandEnum.UseTransition, 22, "REQ-22: the value of UseTransition");
        ExpectEqual(new AudioCommand().TransitionPath, "", "REQ-22: TransitionPath is empty at first");
    }

    private void TestSavedList()
    {
        var commands = GD.Load<AudioCommands>(CommandsPath);
        ExpectEqual(commands.Commands.Count, 6, "REQ-22: the list of the guide has six commands");
        ExpectEqual(commands.FindCommand(name: "next").Command, AudioCommand.CommandEnum.PlayNext, "REQ-22: next is Play Next");
        ExpectEqual(commands.FindCommand(name: "restart").Command, AudioCommand.CommandEnum.RestartTrack, "REQ-22: restart is Restart Track");
        ExpectEqual(commands.FindCommand(name: "speaker_down").VolumeDb, -80.0f, "REQ-22: speaker_down goes to -80 dB");
        ExpectEqual(commands.FindCommand(name: "speaker_up").FadeTime, 0.5f, "REQ-22: speaker_up takes half a second");
        ExpectEqual(commands.FindCommand(name: "loud").VolumeDb, 0.0f, "REQ-22: loud goes to 0 dB");
        AudioCommand station = commands.FindCommand(name: "station_rock");
        ExpectEqual(station.Command, AudioCommand.CommandEnum.UseTransition, "REQ-22: station_rock is Use Transition");
        ExpectEqual(station.StreamPath, RockPath, "REQ-22: station_rock names its playlist");
        ExpectEqual(station.TransitionPath, ChangePath, "REQ-22: station_rock names its transition");
        ExpectEqual(GD.Load<AudioStreamTransition>(ChangePath).Mode, AudioStreamTransition.ModeEnum.FadeOutIn, "REQ-22: the station changes with Fade Out In");
        ExpectEqual(GD.Load<AudioStreamPlaylist>(RadioPath).Streams.Count, 4, "REQ-22: the playlist of the example has four songs");
    }

    // REQ-1: the same command on the player and through the server gives the same result.
    private void TestOnePlayer(Func<AudioStream, string, Radio> add)
    {
        Radio direct = add(Silence(), "Direct");
        Radio served = add(Silence(), "Served");
        string type = direct.Node.GetClass();
        AudioCommand volume = Command(AudioCommand.CommandEnum.SetVolume, "Served");
        volume.VolumeDb = -6.0f;
        AudioCommand pitch = Command(AudioCommand.CommandEnum.SetPitch, "Served");
        pitch.PitchScale = 1.5f;
        foreach (AudioCommand command in new[] { volume, pitch, Command(AudioCommand.CommandEnum.Play, "Served") })
        {
            ExpectEqual(direct.Execute(command), Error.Ok, $"REQ-1: {type} runs {command.Command}");
            ExpectEqual(AudioStreamPlayerServer.Execute(command: command), Error.Ok, $"REQ-1: the server runs {command.Command} on {type}");
        }
        foreach (Radio player in new[] { direct, served })
        {
            ExpectEqual(player.VolumeDb(), -6.0f, $"REQ-1: {type} {player.Node.Name} has the volume");
            ExpectEqual(player.PitchScale(), 1.5f, $"REQ-1: {type} {player.Node.Name} has the pitch");
            Expect(player.Playing(), $"REQ-1: {type} {player.Node.Name} plays");
        }
        ExpectEqual(direct.Execute(Command(AudioCommand.CommandEnum.Stop)), Error.Ok, $"REQ-1: {type} runs Stop");
        Expect(!direct.Playing(), $"REQ-1: {type} stopped");
        Expect(served.Playing(), $"REQ-1: the other {type} still plays");
        direct.Node.Free();
        served.Node.Free();
    }

    // REQ-2: the second command fails, the third one still runs.
    private void TestList(Func<AudioStream, string, Radio> add)
    {
        Radio player = add(GD.Load<AudioStream>(TonePath), "Jukebox");
        string type = player.Node.GetClass();
        AudioCommand pitch = Command(AudioCommand.CommandEnum.SetPitch);
        pitch.PitchScale = 0.5f;
        AudioCommand volume = Command(AudioCommand.CommandEnum.SetVolume);
        volume.VolumeDb = -3.0f;
        AudioCommand lastVolume = Command(AudioCommand.CommandEnum.SetVolume);
        lastVolume.VolumeDb = -12.0f;
        var commands = new AudioCommands();
        foreach (AudioCommand command in new[] { pitch, Command(AudioCommand.CommandEnum.PlayNext), volume, lastVolume })
        {
            commands.AddCommand(command: command);
        }
        Engine.PrintErrorMessages = false; // Play Next needs a playlist: this error is expected.
        Error error = player.ExecuteCommands(commands);
        Engine.PrintErrorMessages = true;
        ExpectEqual(error, Error.Unavailable, $"REQ-2: {type} returns the first error of the list");
        ExpectEqual(player.PitchScale(), 0.5f, $"REQ-2: {type} ran the command before the error");
        ExpectEqual(player.VolumeDb(), -12.0f, $"REQ-2: {type} ran the commands behind the error in their order");
        player.Node.Free();
    }

    // REQ-4, REQ-5, REQ-6
    private async Task TestPlaylistMoves(Func<AudioStream, string, Radio> add)
    {
        Radio radio = add(Playlist(4), "Radio");
        string type = radio.Node.GetClass();
        radio.Play();
        await WaitChange(radio, 0);
        AudioCommand third = Command(AudioCommand.CommandEnum.SetQueueIndex);
        third.QueueIndex = 2;
        await ExpectMove(radio, Command(AudioCommand.CommandEnum.PlayNext), 1, $"REQ-4: {type}, Play Next goes one song forward");
        await ExpectMove(radio, Command(AudioCommand.CommandEnum.PlayPrevious), 0, $"REQ-4: {type}, Play Previous goes one song back");
        await ExpectMove(radio, third, 2, $"REQ-5: {type}, Set Queue Index goes to the song with this number");
        await ExpectMove(radio, Command(AudioCommand.CommandEnum.RestartTrack), 2, $"REQ-6: {type}, Restart Track starts the song again");
        await ExpectMove(radio, Command(AudioCommand.CommandEnum.FinishTrack), 3, $"REQ-6: {type}, Finish Track ends the song, the next one comes");
        radio.Node.Free();
    }

    // REQ-2: the coin of step 3 of the guide. The jukebox gets loud, and the next song plays.
    private async Task TestCoin()
    {
        var player = new AudioStreamPlayer3D { Name = "Jukebox", Stream = Playlist(4), VolumeDb = -12.0f };
        List<long> tracks = [];
        player.TrackChanged += (index, _) => tracks.Add(index);
        AddChild(player);
        player.Play();
        await WaitUntil(() => tracks.Count > 0);
        var commands = GD.Load<AudioCommands>(CommandsPath);
        var start = new AudioCommands();
        start.AddCommand(command: commands.FindCommand(name: "loud"));
        start.AddCommand(command: commands.FindCommand(name: "next"));
        ExpectEqual(player.ExecuteCommands(commands: start), Error.Ok, "REQ-2: the coin runs loud and next as one list");
        await WaitUntil(() => tracks.Count > 1 && player.VolumeDb == 0.0f);
        Expect(tracks.SequenceEqual([0L, 1L]), "REQ-2: the coin starts the next song");
        ExpectEqual(player.VolumeDb, 0.0f, "REQ-2: the coin makes the jukebox loud");
        player.Free();
    }

    // REQ-24, REQ-26, REQ-32: step 6 of the guide, on the player itself and through the server.
    private async Task TestUseTransition(Func<AudioStream, string, Radio> add)
    {
        var station = (AudioCommand)GD.Load<AudioCommands>(CommandsPath).FindCommand(name: "station_rock").Duplicate();
        station.Channel = "Served*";
        var stream = GD.Load<AudioStream>(RadioPath);
        Radio[] radios = [add(stream, "Direct"), add(stream, "Served1"), add(stream, "Served2")];
        string type = radios[0].Node.GetClass();
        foreach (Radio radio in radios)
        {
            radio.Play();
        }
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await Frame();
        ulong start = Time.GetTicksMsec();
        ExpectEqual(radios[0].Execute(station), Error.Ok, $"REQ-32: {type} runs Use Transition");
        ExpectEqual(AudioStreamPlayerServer.Execute(command: station), Error.Ok, $"REQ-32: the server runs Use Transition on {type}");
        foreach (Radio radio in radios)
        {
            ExpectEqual(radio.StreamPath(), RadioPath, $"REQ-24: {type} {radio.Node.Name} fades the old station out first");
        }
        await WaitUntil(() => radios.All(radio => radio.StreamPath() == RockPath));
        Expect(Time.GetTicksMsec() - start > 700, $"REQ-24: {type} waits for the fade out of the transition file");
        await WaitUntil(() => radios.All(radio => !radio.IsFading()));
        foreach (Radio radio in radios)
        {
            ExpectEqual(radio.StreamPath(), RockPath, $"REQ-24: {type} {radio.Node.Name} plays the new station");
            ExpectEqual(radio.FadeGain(), 1.0f, $"REQ-24: {type} {radio.Node.Name} is loud again");
        }

        // The station that plays goes on.
        AudioStreamPlayback playback = radios[0].Playback();
        float position = radios[0].Position();
        Expect(position > 0.0f, $"REQ-26: {type}, the station has a position");
        ExpectEqual(radios[0].Execute(station), Error.Ok, $"REQ-26: {type}, the same station again is no error");
        Expect(!radios[0].IsFading(), $"REQ-26: {type}, the same station again starts no fade");
        await WaitUntil(() => radios[0].Position() > position);
        Expect(radios[0].Position() > position, $"REQ-26: {type}, the position goes on");
        Expect(radios[0].Playback() == playback, $"REQ-26: {type}, the station did not start again");
        foreach (Radio radio in radios)
        {
            radio.Node.Free();
        }
    }

    // REQ-3: a player does not read the channel, so one list works on the node and through the server.
    private async Task TestSameList()
    {
        Radio radio = Plain(Playlist(4), "Jukebox");
        radio.Play();
        await WaitChange(radio, 0);
        var next = (AudioCommand)GD.Load<AudioCommands>(CommandsPath).FindCommand(name: "next").Duplicate();
        await ExpectMove(radio, next, 1, "REQ-3: the player needs no channel");
        next.Channel = "Radio*";
        await ExpectMove(radio, next, 2, "REQ-3: the player does not read a channel that fits another name");
        next.Channel = "Jukebox";
        int count = radio.Tracks.Count;
        ExpectEqual(AudioStreamPlayerServer.Execute(command: next), Error.Ok, "REQ-3: the same command runs through the server");
        await WaitChange(radio, count);
        ExpectEqual(radio.Tracks[^1], 3L, "REQ-3: the server moves the same player");
        radio.Node.Free();
    }

    // REQ-7: every player that fits, the ones without a playlist are passed over.
    private async Task TestServer()
    {
        List<Radio> radios = [];
        for (int i = 0; i < 2; i++)
        {
            Radio radio = In3D(Playlist(4), $"Radio{i}");
            radio.Play();
            await WaitChange(radio, 0);
            radios.Add(radio);
        }
        Radio single = Plain(Silence(), "RadioSong");
        Radio other = Plain(Playlist(4), "Jukebox");
        other.Play();
        await WaitChange(other, 0);

        AudioCommand third = Command(AudioCommand.CommandEnum.SetQueueIndex, "Radio*");
        third.QueueIndex = 2;
        await ExpectServerMove(radios, Command(AudioCommand.CommandEnum.PlayNext, "Radio*"), 1);
        await ExpectServerMove(radios, Command(AudioCommand.CommandEnum.PlayPrevious, "Radio*"), 0);
        await ExpectServerMove(radios, third, 2);
        await ExpectServerMove(radios, Command(AudioCommand.CommandEnum.RestartTrack, "Radio*"), 2);
        await ExpectServerMove(radios, Command(AudioCommand.CommandEnum.FinishTrack, "Radio*"), 3);
        Expect(!single.Playing(), "REQ-7: a player without a playlist is passed over");
        Expect(other.Tracks.SequenceEqual([0L]), "REQ-7: a player with another name does not move");
        foreach (Radio radio in new[] { radios[0], radios[1], single, other })
        {
            radio.Node.Free();
        }
    }

    // REQ-13, REQ-23
    private async Task TestSpeaker(Speaker speaker)
    {
        string type = speaker.Node.GetClass();
        Expect(!speaker.Node.IsProcessingInternal(), $"REQ-23: {type} costs no time per frame while nothing moves");
        AudioCommand volume = Command(AudioCommand.CommandEnum.SetVolume);
        volume.VolumeDb = -10.0f;
        ExpectEqual(speaker.Execute(volume), Error.Ok, $"REQ-13: {type} runs Set Volume");
        ExpectEqual(speaker.VolumeDb(), -10.0f, $"REQ-13: {type}, a negative time sets the volume at once");

        volume.VolumeDb = -40.0f;
        volume.FadeTime = 0.3f;
        ExpectEqual(speaker.Execute(volume), Error.Ok, $"REQ-13: {type} runs Set Volume with a time");
        ExpectEqual(speaker.VolumeDb(), -10.0f, $"REQ-13: {type}, the move starts where the volume stands");
        bool between = false;
        ulong deadline = Time.GetTicksMsec() + TimeoutMsec;
        while (speaker.VolumeDb() != -40.0f && Time.GetTicksMsec() < deadline)
        {
            await Frame();
            between |= speaker.VolumeDb() is < -10.0f and > -40.0f;
        }
        Expect(between, $"REQ-13: {type}, the volume goes over the values in between");
        ExpectEqual(speaker.VolumeDb(), -40.0f, $"REQ-13: {type}, the move ends at the volume of the command");
        Expect(!speaker.Node.IsProcessingInternal(), $"REQ-23: {type} costs no time per frame after the move");

        volume.VolumeDb = 0.0f;
        volume.FadeTime = -1.0f;
        var commands = new AudioCommands();
        commands.AddCommand(command: volume);
        ExpectEqual(speaker.ExecuteCommands(commands), Error.Ok, $"REQ-13: {type} runs a list");
        ExpectEqual(speaker.VolumeDb(), 0.0f, $"REQ-13: {type} has the volume of the list");
        speaker.Node.Free();
    }

    private async Task ExpectMove(Radio radio, AudioCommand command, long index, string message)
    {
        int count = radio.Tracks.Count;
        ExpectEqual(radio.Execute(command), Error.Ok, message + ", returns Ok");
        await WaitChange(radio, count);
        Expect(radio.Tracks.Skip(count).SequenceEqual([index]), message);
    }

    private async Task ExpectServerMove(List<Radio> radios, AudioCommand command, long index)
    {
        int count = radios[0].Tracks.Count;
        ExpectEqual(AudioStreamPlayerServer.Execute(command: command), Error.Ok, $"REQ-7: the server runs {command.Command}");
        foreach (Radio radio in radios)
        {
            await WaitChange(radio, count);
            Expect(radio.Tracks.Skip(count).SequenceEqual([index]), $"REQ-7: {command.Command} moves {radio.Node.Name}");
        }
    }

    private Radio Plain(AudioStream stream, string name)
    {
        var player = new AudioStreamPlayer { Name = name, Stream = stream };
        AddChild(player);
        var radio = new Radio
        {
            Node = player,
            Execute = command => player.Execute(command: command),
            ExecuteCommands = commands => player.ExecuteCommands(commands: commands),
            Play = () => player.Play(),
            Playing = () => player.Playing,
            VolumeDb = () => player.VolumeDb,
            PitchScale = () => player.PitchScale,
            StreamPath = () => player.Stream.ResourcePath,
            IsFading = () => player.IsFading(),
            FadeGain = () => player.GetFadeGain(),
            Playback = () => player.GetStreamPlayback(),
            Position = () => player.GetPlaybackPosition(),
        };
        player.TrackChanged += radio.OnTrackChanged;
        return radio;
    }

    private Radio In2D(AudioStream stream, string name)
    {
        var player = new AudioStreamPlayer2D { Name = name, Stream = stream };
        AddChild(player);
        var radio = new Radio
        {
            Node = player,
            Execute = command => player.Execute(command: command),
            ExecuteCommands = commands => player.ExecuteCommands(commands: commands),
            Play = () => player.Play(),
            Playing = () => player.Playing,
            VolumeDb = () => player.VolumeDb,
            PitchScale = () => player.PitchScale,
            StreamPath = () => player.Stream.ResourcePath,
            IsFading = () => player.IsFading(),
            FadeGain = () => player.GetFadeGain(),
            Playback = () => player.GetStreamPlayback(),
            Position = () => player.GetPlaybackPosition(),
        };
        player.TrackChanged += radio.OnTrackChanged;
        return radio;
    }

    private Radio In3D(AudioStream stream, string name)
    {
        var player = new AudioStreamPlayer3D { Name = name, Stream = stream };
        AddChild(player);
        var radio = new Radio
        {
            Node = player,
            Execute = command => player.Execute(command: command),
            ExecuteCommands = commands => player.ExecuteCommands(commands: commands),
            Play = () => player.Play(),
            Playing = () => player.Playing,
            VolumeDb = () => player.VolumeDb,
            PitchScale = () => player.PitchScale,
            StreamPath = () => player.Stream.ResourcePath,
            IsFading = () => player.IsFading(),
            FadeGain = () => player.GetFadeGain(),
            Playback = () => player.GetStreamPlayback(),
            Position = () => player.GetPlaybackPosition(),
        };
        player.TrackChanged += radio.OnTrackChanged;
        return radio;
    }

    private Speaker PlainSpeaker()
    {
        var speaker = new AudioSpeaker { Bus = "Radio" };
        AddChild(speaker);
        return new Speaker
        {
            Node = speaker,
            Execute = command => speaker.Execute(command: command),
            ExecuteCommands = commands => speaker.ExecuteCommands(commands: commands),
            VolumeDb = () => speaker.VolumeDb,
        };
    }

    private Speaker Speaker2D()
    {
        var speaker = new AudioSpeaker2D { Bus = "Radio" };
        AddChild(speaker);
        return new Speaker
        {
            Node = speaker,
            Execute = command => speaker.Execute(command: command),
            ExecuteCommands = commands => speaker.ExecuteCommands(commands: commands),
            VolumeDb = () => speaker.VolumeDb,
        };
    }

    private Speaker Speaker3D()
    {
        var speaker = new AudioSpeaker3D { Bus = "Radio" };
        AddChild(speaker);
        return new Speaker
        {
            Node = speaker,
            Execute = command => speaker.Execute(command: command),
            ExecuteCommands = commands => speaker.ExecuteCommands(commands: commands),
            VolumeDb = () => speaker.VolumeDb,
        };
    }

    private static AudioCommand Command(AudioCommand.CommandEnum type, string channel = "")
    {
        return new AudioCommand { Command = type, Channel = channel };
    }

    /// <summary>A list of silent songs that changes without a fade.</summary>
    private static AudioStreamPlaylist Playlist(int songs)
    {
        var playlist = new AudioStreamPlaylist { FadeTime = 0.0f };
        for (int i = 0; i < songs; i++)
        {
            playlist.AddStream(Silence());
        }
        return playlist;
    }

    /// <summary>30 seconds, so that no song ends by itself during a check.</summary>
    private static AudioStreamWav Silence()
    {
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = 44100,
            Data = new byte[30 * 44100 * 2],
        };
    }

    /// <summary>Waits until the condition is true.</summary>
    private async Task WaitUntil(Func<bool> condition)
    {
        ulong deadline = Time.GetTicksMsec() + TimeoutMsec;
        while (!condition() && Time.GetTicksMsec() < deadline)
        {
            await Frame();
        }
    }

    /// <summary>Waits until TrackChanged came more than count times.</summary>
    private async Task WaitChange(Radio radio, int count)
    {
        ulong deadline = Time.GetTicksMsec() + TimeoutMsec;
        while (radio.Tracks.Count <= count && Time.GetTicksMsec() < deadline)
        {
            await Frame();
        }
    }

    private async Task Frame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
