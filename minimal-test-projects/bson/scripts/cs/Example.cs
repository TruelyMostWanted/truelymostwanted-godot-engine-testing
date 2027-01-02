using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static System.FormattableString;

namespace TruelyInteractive.Bson;

/// <summary>
/// Example of BSON: each button saves or loads something, also the files that go wrong, and shows what came back.
/// Same as scripts/gd/Example.gd. Headless it runs every button once and quits.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/BSON
/// The other program is ../../python/bson_files.py.
/// </summary>
public partial class Example : HBoxContainer
{
    private const string Folder = "user://bson/cs/";
    private const string MongoFile = "res://bson/resources/players.bson"; // 200 players, written by another program
    private const int Large = 50_000;

    private LoadRequest _request; // The one that runs in the background.
    private byte[] _imageBytes;
    private VBoxContainer _buttons;
    private TextureRect _picture;
    private ProgressBar _progress;
    private RichTextLabel _output;

    public override async void _Ready()
    {
        _buttons = GetNode<VBoxContainer>(path: "%Buttons");
        _picture = GetNode<TextureRect>(path: "%Picture");
        _progress = GetNode<ProgressBar>(path: "%Progress");
        _output = GetNode<RichTextLabel>(path: "%Output");
        DirAccess.MakeDirRecursiveAbsolute(path: Folder);
        var image = Image.CreateEmpty(width: 16, height: 16, useMipmaps: false, format: Image.Format.Rgb8);
        image.Fill(color: Colors.Orange);
        image.FillRect(rect: new Rect2I(x: 4, y: 4, width: 8, height: 8), color: Colors.SaddleBrown);
        _imageBytes = image.SavePngToBuffer();
        var cases = new Dictionary<string, Func<Task>>
        {
            ["Save and load my player"] = AtOnce(SaveAndLoadPlayer),
            ["Send a record as bytes"] = AtOnce(SendBytes),
            ["Give a player of MongoDB 50 gold"] = AtOnce(ChangeMongoFile),
            ["The same with my own class"] = AtOnce(ChangeMongoClass),
            ["Load my own file"] = AtOnce(LoadMyFile),
            ["Load broken files"] = AtOnce(LoadBrokenFiles),
            ["One item, and 200 as one"] = AtOnce(LoadOneOrMany),
            ["Load an empty file"] = AtOnce(LoadEmptyFile),
            ["Save plain values"] = AtOnce(SavePlainValues),
            ["Save and load a wrong ObjectId"] = AtOnce(UseWrongIds),
            ["Load what looks like an ObjectId"] = AtOnce(LoadLookalike),
            ["Cancel a save"] = CancelSave,
            ["Cancel a load"] = CancelLoad,
            ["Save and load in the background"] = UseBackground,
            ["Measure beside JSON"] = AtOnce(Measure),
        };
        ShowLine("Files: " + ProjectSettings.GlobalizePath(path: Folder));
        if (DisplayServer.GetName() == "headless")
        {
            foreach ((string title, Func<Task> work) in cases)
            {
                await Run(title, work);
            }
            GetTree().Quit();
            return;
        }
        foreach ((string title, Func<Task> work) in cases)
        {
            var button = new Button { Text = title };
            button.Pressed += async () => await Run(title, work);
            _buttons.AddChild(node: button);
        }
        GetNode<Button>(path: "%Cancel").Pressed += () => _request?.Cancel();
        GetNode<Button>(path: "%OpenFolder").Pressed += () => OS.ShellOpen(uri: ProjectSettings.GlobalizePath(path: Folder));
    }

    // 15 hp stay a whole number, 3.0 a decimal number, and the dates stay dates.
    private void SaveAndLoadPlayer()
    {
        BsonPlayer player = MakePlayer(name: "Ada");
        BsonSerializer.SerializeToFile(path: Folder + "player.bson", value: player);
        var loaded = new BsonPlayer();
        BsonDeserializer.DeserializeFromFileInto(path: Folder + "player.bson", target: loaded);
        foreach (string property in new[] { "Name", "Hp", "Gold", "Speed", "Born", "LastVisit", "BannedUntil" })
        {
            Variant value = loaded.Get(property: property);
            ShowLine($"{property}: saved {player.Get(property: property)}, loaded {value} ({value.VariantType})");
        }
        ShowLine($"Picture: saved {player.Picture.Length} bytes, loaded {loaded.Picture.Length}");
        var image = new Image();
        image.LoadPngFromBuffer(buffer: loaded.Picture);
        _picture.Texture = ImageTexture.CreateFromImage(image: image);
    }

    private void SendBytes()
    {
        DataResult result = BsonSerializer.TrySerialize(value: new Godot.Collections.Dictionary { ["hp"] = 15, ["speed"] = 2.5 });
        if (!result.IsOk())
        {
            ShowResult("Nothing to send", result);
            return;
        }
        byte[] bytes = result.GetValue().AsByteArray();
        ShowLine($"{bytes.Length} bytes: {Convert.ToHexStringLower(inArray: bytes)}");
        var message = BsonDeserializer.Deserialize<Godot.Collections.Dictionary<string, Variant>>(bytes: bytes);
        ShowLine($"Received: {message}");
    }

    // Without a class: every record is a Dictionary and keeps all its fields.
    private void ChangeMongoFile()
    {
        var players = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        BsonDeserializer.DeserializeFromFileInto(path: MongoFile, target: players);
        ShowLine($"Player 8 before: {players[7]}");
        players[7]["gold"] = players[7]["gold"].AsInt32() + 50;
        BsonSerializer.SerializeToFile(path: Folder + "players.bson", value: players);
        CompareWithMongoFile(path: Folder + "players.bson");
    }

    private void ChangeMongoClass()
    {
        var options = new BsonOptions();
        options.Mapping.NameCase = DataMapperOptions.NameStyle.AsDeclared;
        var players = new Godot.Collections.Array<BsonMongoPlayer>();
        BsonDeserializer.DeserializeFromFileInto(path: MongoFile, target: Variant.From(from: players), options: options);
        ShowLine($"Player 8 has the id {players[7]._id["$oid"]}");
        players[7].gold += 50;
        BsonSerializer.SerializeToFile(path: Folder + "players_class.bson", value: Variant.From(from: players), options: options);
        CompareWithMongoFile(path: Folder + "players_class.bson");
    }

    // A file of another program, for example the one of bson_files.py.
    private void LoadMyFile()
    {
        const string Path = Folder + "my_file.bson";
        if (!FileAccess.FileExists(path: Path))
        {
            ShowLine("Put a file here first: " + ProjectSettings.GlobalizePath(path: Path));
            return;
        }
        DataResult result = BsonDeserializer.TryDeserializeFromFile(path: Path, type: new Godot.Collections.Array());
        ShowResult("my_file.bson", result);
        if (result.IsOk())
        {
            Godot.Collections.Array records = result.GetValue().AsGodotArray();
            ShowLine($"{records.Count} records: {records.Slice(start: 0, length: Math.Min(3, records.Count))}");
        }
    }

    private void LoadBrokenFiles()
    {
        byte[] good = FileAccess.GetFileAsBytes(path: MongoFile);
        byte[] wrongLength = [.. good];
        BinaryPrimitives.WriteInt32LittleEndian(destination: wrongLength, value: BinaryPrimitives.ReadInt32LittleEndian(source: good) + 1);
        byte[] twoGigabytes = [.. good];
        BinaryPrimitives.WriteInt32LittleEndian(destination: twoGigabytes, value: int.MaxValue);
        var broken = new Dictionary<string, byte[]>
        {
            ["Cut off"] = good[..^10],
            ["Wrong length"] = wrongLength,
            ["Claims 2 GB"] = twoGigabytes,
            ["Nested 200,000 times"] = MakeDeepRecord(levels: 200_000),
            ["The character NUL in a text"] = Convert.FromHexString(s: "10000000026100040000006200630000"),
        };
        var players = new Godot.Collections.Array<BsonPlayer> { MakePlayer(name: "Ada") };
        foreach ((string title, byte[] bytes) in broken)
        {
            SaveBytes(path: Folder + "broken.bson", bytes: bytes);
            ulong peak = OS.GetStaticMemoryPeakUsage(); // 0 in a release build
            ulong start = Time.GetTicksUsec();
            DataResult result = BsonDeserializer.TryDeserializeFromFileInto(path: Folder + "broken.bson", target: Variant.From(from: players));
            double took = (Time.GetTicksUsec() - start) / 1000.0;
            ShowResult(title, result);
            ShowLine(Invariant($"    {took:F1} ms, {(OS.GetStaticMemoryPeakUsage() - peak) / 1e6:F1} MB more memory at most"));
        }
        ShowLine($"My list still has {players.Count} player: {players[0].Name}");
    }

    private void LoadOneOrMany()
    {
        var items = new Godot.Collections.Array<BsonPlayer> { MakePlayer(name: "Ada") };
        BsonSerializer.SerializeToFile(path: Folder + "one.bson", value: Variant.From(from: items));
        var loaded = BsonDeserializer.DeserializeFromFile(path: Folder + "one.bson", type: new Godot.Collections.Array()).AsGodotArray();
        ShowLine($"Loaded with a list as the type: a list with {loaded.Count} entry");
        ShowResult("200 records without it", BsonDeserializer.TryDeserializeFromFile(path: MongoFile));
    }

    private void LoadEmptyFile()
    {
        SaveBytes(path: Folder + "empty.bson", bytes: []);
        DataResult result = BsonDeserializer.TryDeserializeFromFile(path: Folder + "empty.bson", type: new Godot.Collections.Array());
        ShowResult("As a list", result);
        ShowLine($"The list: {result.GetValue()}");
        ShowResult("As one player", BsonDeserializer.TryDeserializeFromFileInto(path: Folder + "empty.bson", target: new BsonPlayer()));
    }

    private void SavePlainValues()
    {
        byte[] bytes = BsonSerializer.Serialize(value: new Godot.Collections.Array { 5, 7 });
        if (BsonDeserializer.TryDeserialize(bytes: bytes, value: out Godot.Collections.Array<int> numbers, result: out DataResult result))
        {
            ShowLine($"Saved [5, 7], loaded {numbers}");
        }
        else
        {
            ShowResult("Saved [5, 7]", result);
        }
        var ids = new Godot.Collections.Array { Id("65a1f0c2e4b0a1b2c3d40001"), Id("65a1f0c2e4b0a1b2c3d40002"), Id("65a1f0c2e4b0a1b2c3d40003") };
        BsonSerializer.SerializeToFile(path: Folder + "values.bson", value: ids);
        var loaded = BsonDeserializer.DeserializeFromFile(path: Folder + "values.bson", type: new Godot.Collections.Array()).AsGodotArray();
        ShowLine($"Saved {ids}, loaded {loaded}, the same: {ids.RecursiveEqual(other: loaded)}");
        // A `value` that holds a Dictionary is a field of its own: the records stay records.
        var wrapped = new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary { ["value"] = 5 },
            new Godot.Collections.Dictionary { ["value"] = new Godot.Collections.Dictionary { ["a"] = 1 } },
        };
        BsonSerializer.SerializeToFile(path: Folder + "values.bson", value: wrapped);
        loaded = BsonDeserializer.DeserializeFromFile(path: Folder + "values.bson", type: new Godot.Collections.Array()).AsGodotArray();
        ShowLine($"Saved {wrapped}, loaded {loaded}, the same: {wrapped.RecursiveEqual(other: loaded)}");
        var mixed = new Godot.Collections.Array { 5, new Godot.Collections.Dictionary { ["hp"] = 15 } };
        ShowResult("A record among them", BsonSerializer.TrySerializeToFile(path: Folder + "mixed.bson", value: mixed));
        ShowLine($"A file was written: {FileAccess.FileExists(path: Folder + "mixed.bson")}");
    }

    private void UseWrongIds()
    {
        const string Path = Folder + "old.bson";
        BsonSerializer.SerializeToFile(path: Path, value: new Godot.Collections.Dictionary { ["_id"] = Id("65a1f0c2e4b0a1b2c3d4e5f6") });
        byte[] before = FileAccess.GetFileAsBytes(path: Path);
        ShowResult("An id that is too short", BsonSerializer.TrySerializeToFile(path: Path, value: new Godot.Collections.Dictionary { ["_id"] = Id("65a1") }));
        ShowLine($"The old file is unchanged: {FileAccess.GetFileAsBytes(path: Path).SequenceEqual(second: before)}");
        BsonPlayer player = MakePlayer(name: "Ada");
        byte[] bytes = BsonSerializer.Serialize(value: new Godot.Collections.Dictionary { ["name"] = Id("65a1f0c2e4b0a1b2c3d4e5f6") });
        ShowResult("An id in the text property `Name`", BsonDeserializer.TryDeserializeInto(bytes: bytes, target: player));
        ShowLine($"The player is still called {player.Name}");
    }

    // In this file `note` is a plain record with the field `$oid`, no ObjectId.
    private void LoadLookalike()
    {
        const string Path = "res://bson/resources/lookalike.bson";
        var record = BsonDeserializer.DeserializeFromFile(path: Path).AsGodotDictionary();
        ShowLine($"Loaded: {record}");
        byte[] bytes = BsonSerializer.Serialize(value: record);
        ShowLine($"Saved again, the same bytes: {bytes.SequenceEqual(second: FileAccess.GetFileAsBytes(path: Path))}");
    }

    private async Task CancelSave()
    {
        const string Path = Folder + "canceled.bson";
        BsonSerializer.SerializeToFile(path: Path, value: new Godot.Collections.Dictionary { ["name"] = "Ada" });
        byte[] before = FileAccess.GetFileAsBytes(path: Path);
        _request = BsonSerializer.RequestSerializeToFile(path: Path, value: Variant.From(from: MakePlayers(count: Large)));
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        _request.Cancel();
        await ToSignal(source: GetTree().CreateTimer(timeSec: 0.5), signal: SceneTreeTimer.SignalName.Timeout);
        ShowLine($"Canceled: {_request.GetState() == LoadRequest.State.Canceled}");
        ShowLine($"The old file is unchanged: {FileAccess.GetFileAsBytes(path: Path).SequenceEqual(second: before)}");
    }

    private async Task CancelLoad()
    {
        BsonSerializer.SerializeToFile(path: Folder + "large.bson", value: Variant.From(from: MakePlayers(count: Large)));
        var players = new Godot.Collections.Array<BsonPlayer> { MakePlayer(name: "Ada") };
        _request = BsonDeserializer.RequestDeserializeFromFileInto(path: Folder + "large.bson", target: Variant.From(from: players));
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        _request.Cancel();
        await ToSignal(source: GetTree().CreateTimer(timeSec: 0.5), signal: SceneTreeTimer.SignalName.Timeout);
        ShowLine($"Canceled: {_request.GetState() == LoadRequest.State.Canceled}");
        ShowLine($"My list still has {players.Count} player: {players[0].Name}");
    }

    // The button Cancel stops it.
    private async Task UseBackground()
    {
        await Follow("Save", BsonSerializer.RequestSerializeToFile(path: Folder + "large.bson", value: Variant.From(from: MakePlayers(count: Large))));
        var players = new Godot.Collections.Array<BsonPlayer>();
        await Follow("Load", BsonDeserializer.RequestDeserializeFromFileInto(path: Folder + "large.bson", target: Variant.From(from: players)));
        ShowLine($"{players.Count} players in the list");
    }

    // The same 50,000 players in both formats, the fastest of three runs.
    private void Measure()
    {
        Variant players = Variant.From(from: MakePlayers(count: Large));
        Variant target = Variant.From(from: new Godot.Collections.Array<BsonPlayer>());
        const string Bson = Folder + "large.bson";
        const string Json = Folder + "large.json";
        double bsonSave = MeasureFastest(() => BsonSerializer.SerializeToFile(path: Bson, value: players));
        double bsonLoad = MeasureFastest(() => BsonDeserializer.DeserializeFromFileInto(path: Bson, target: target));
        double jsonSave = MeasureFastest(() => JsonSerializer.SerializeToFile(path: Json, value: players));
        double jsonLoad = MeasureFastest(() => JsonDeserializer.DeserializeFromFileInto(path: Json, target: target));
        ShowLine(Invariant($"BSON: {FileAccess.GetSize(file: Bson) / 1e6:F1} MB, saved in {bsonSave:F0} ms, loaded in {bsonLoad:F0} ms"));
        ShowLine(Invariant($"JSON: {FileAccess.GetSize(file: Json) / 1e6:F1} MB, saved in {jsonSave:F0} ms, loaded in {jsonLoad:F0} ms"));
    }

    private static Func<Task> AtOnce(Action work)
    {
        return () =>
        {
            work();
            return Task.CompletedTask;
        };
    }

    private async Task Run(string title, Func<Task> work)
    {
        SetButtonsDisabled(disabled: true);
        ShowLine("\n" + title);
        await work();
        SetButtonsDisabled(disabled: false);
    }

    private void SetButtonsDisabled(bool disabled)
    {
        foreach (Button button in _buttons.GetChildren().Cast<Button>())
        {
            button.Disabled = disabled;
        }
    }

    private void ShowLine(string line)
    {
        GD.Print(line);
        _output.AddText(text: line + "\n");
    }

    private void ShowResult(string title, DataResult result)
    {
        ShowLine($"{title}: {result.GetError()}. {result.GetErrorMessage()}");
        foreach (string warning in result.GetWarnings())
        {
            ShowLine("    Warning: " + warning);
        }
    }

    private void CompareWithMongoFile(string path)
    {
        var before = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        var after = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        BsonDeserializer.DeserializeFromFileInto(path: MongoFile, target: before);
        BsonDeserializer.DeserializeFromFileInto(path: path, target: after);
        int sameIds = 0;
        int samePlayers = 0;
        for (int index = 0; index < before.Count; index++)
        {
            sameIds += before[index]["_id"].AsGodotDictionary().RecursiveEqual(other: after[index]["_id"].AsGodotDictionary()) ? 1 : 0;
            samePlayers += before[index].RecursiveEqual(other: after[index]) ? 1 : 0;
        }
        ShowLine($"Player 8 after: {after[7]}");
        ShowLine($"Of {after.Count} players {sameIds} have the same id, and {samePlayers} are as before");
    }

    private async Task Follow(string title, LoadRequest request)
    {
        _request = request;
        int frames = 0;
        while (request.IsRunning())
        {
            _progress.Value = request.GetRatio();
            frames++;
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        }
        _progress.Value = request.GetRatio();
        ShowLine($"{title}: finished: {request.IsFinished()}, the game drew {frames} frames meanwhile");
    }

    private static double MeasureFastest(Action work)
    {
        double fastest = double.PositiveInfinity;
        for (int run = 0; run < 3; run++)
        {
            ulong start = Time.GetTicksUsec();
            work();
            fastest = Math.Min(fastest, (Time.GetTicksUsec() - start) / 1000.0);
        }
        return fastest;
    }

    private static void SaveBytes(string path, byte[] bytes)
    {
        using var file = FileAccess.Open(path: path, flags: FileAccess.ModeFlags.Write);
        file.StoreBuffer(buffer: bytes);
    }

    private static Godot.Collections.Dictionary Id(string hex)
    {
        return new Godot.Collections.Dictionary { ["$oid"] = hex };
    }

    private BsonPlayer MakePlayer(string name)
    {
        return new BsonPlayer
        {
            Name = name,
            Hp = 15,
            Gold = 5_000_000_000,
            Speed = 3.0,
            Born = Godot.DateTime.FromParts(year: 1965, month: 5, day: 4, hour: 12, minute: 0, second: 0, offsetMinutes: Godot.DateTime.Utc),
            LastVisit = Godot.DateTime.Now(),
            Picture = _imageBytes,
        };
    }

    private Godot.Collections.Array<BsonPlayer> MakePlayers(int count)
    {
        var players = new Godot.Collections.Array<BsonPlayer>();
        for (int index = 0; index < count; index++)
        {
            players.Add(item: MakePlayer(name: $"Player {index}"));
        }
        return players;
    }

    // Records inside of each other, all with the field `a`.
    private static byte[] MakeDeepRecord(int levels)
    {
        var bytes = new byte[5 + 8 * (levels - 1)];
        int position = 0;
        for (int level = levels - 1; level > 0; level--)
        {
            BinaryPrimitives.WriteInt32LittleEndian(destination: bytes.AsSpan(start: position), value: 5 + 8 * level);
            bytes[position + 4] = 3;
            bytes[position + 5] = (byte)'a';
            position += 7;
        }
        bytes[position] = 5;
        return bytes;
    }
}
