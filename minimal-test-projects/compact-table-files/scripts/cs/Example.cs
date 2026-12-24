using Godot;

namespace TruelyInteractive.CompactTableFiles;

/// <summary>Minimal example of Compact Table Files: a game with a drop log, the snippets of the wiki guide in order. Same as scripts/gd/Example.gd.
/// Step 3 is LevelChart.cs. Steps 5 and 10 are done in the editor.
/// With a window the game stays open: the keys 1 to 4 show the states of the chart. Headless it shows each step and quits.</summary>
public partial class Example : CenterContainer
{
    // How many of 100 drops have level 1, 2, 3 and so on.
    private static readonly int[] LevelShares = [3, 6, 10, 15, 17, 16, 12, 9, 6, 3, 2, 1];

    private Godot.Collections.Array<DroppedItem> _drops = new();
    private ParquetWriter _writer;
    private LevelChart _chart;
    private Label _message;

    public override async void _Ready()
    {
        _chart = GetNode<LevelChart>(path: "LevelChart");
        _message = GetNode<Label>(path: "%Message");
        if (DisplayServer.GetName() != "headless")
        {
            WriteLargeLog(withoutLevel: 0);
            _chart.ShowLevels();
            return;
        }
        _drops.Add(item: new DroppedItem { ItemName = "Sword", Level = 3, Price = 10 });
        _drops.Add(item: new DroppedItem { ItemName = "Bow", Level = 7, Price = 15 });
        _drops.Add(item: new DroppedItem { ItemName = "Axe", Level = 1, Price = 12 });

        // 1. Save the log as Parquet
        SaveDrops();

        // 2. Load it
        LoadDrops();
        GD.Print($"Loaded: {_drops.Count} drops, the first is {_drops[0].ItemName}");

        // 3. Draw a chart from one column
        _chart.ShowLevels();
        GD.Print($"Chart: {_message.Text}");

        // 4. Read some columns of all records
        var options = new ParquetOptions { Columns = ["item_name", "price"] };
        ParquetDeserializer.DeserializeFromFileInto(path: "user://drops.parquet", target: Variant.From(from: _drops), options: options);
        GD.Print($"Without the levels: {_drops[1].ItemName}, level {_drops[1].Level}, price {_drops[1].Price}");
        LoadDrops();

        // 6. Write a log that does not fit into memory
        StartLog();
        foreach (DroppedItem item in _drops)
        {
            LogDrop(item: item);
        }
        EndLog();
        using (var written = ParquetReader.Open(path: "user://drops.parquet"))
        {
            GD.Print($"Written one by one: {written.GetRecordCount()} drops");
        }

        // 7. Save in the background
        var request = ParquetSerializer.RequestSerializeToFile(path: "user://drops.parquet", value: Variant.From(from: _drops));
        request.Changed += () => GetNode<ProgressBar>(path: "Bar").Value = request.GetRatio();
        request.Failed += error => GD.Print(request.GetResult().GetErrorMessage());
        while (request.IsRunning())
        {
            await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        }
        GD.Print($"Saved in the background: {request.IsFinished()}");

        // 8. Keep the binary file and read one field fast
        var layout = BinaryLayout.CreateFromClass(type: "DroppedItem");
        layout.Order = BinaryLayout.StorageOrder.Fields;
        BinaryRecordSerializer.SerializeToFile(path: "user://drops.bin", value: Variant.From(from: _drops), layout: layout);
        var reader = BinaryRecordReader.Open(path: "user://drops.bin", layout: layout);
        long[] levels = reader.ReadFieldValues(field: "level").AsInt64Array();
        reader.SeekRecord(index: 1);
        var bow = reader.ReadRecord(); // works in both orders
        reader.Close();
        GD.Print($"Levels: {string.Join(", ", levels)}, record 1: {bow}");

        // 9. Overwrite one value of a binary file
        SetPrice(layout: layout, index: 1, price: 20);
        using (var changed = BinaryRecordReader.Open(path: "user://drops.bin", layout: layout))
        {
            GD.Print($"New price: {changed.ReadFieldValues(field: "price").AsInt64Array()[1]}");
        }

        // The four states of the chart
        for (int state = 1; state <= 4; state++)
        {
            ShowState(state: state);
            GD.Print($"State {state}: {_message.Text}");
        }

        // Remove the files of this example.
        DirAccess.RemoveAbsolute(path: "user://drops.parquet");
        DirAccess.RemoveAbsolute(path: "user://drops.bin");
        GetTree().Quit();
    }

    // The keys 1 to 4 show the four states of the chart.
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: >= Key.Key1 and <= Key.Key4 } key)
        {
            ShowState(state: (int)(key.Keycode - Key.Key0));
        }
    }

    // 1. Save the log as Parquet
    private void SaveDrops()
    {
        ParquetSerializer.SerializeToFile(path: "user://drops.parquet", value: Variant.From(from: _drops));
    }

    // 2. Load it
    private void LoadDrops()
    {
        Error error = ParquetDeserializer.DeserializeFromFileInto(path: "user://drops.parquet", target: Variant.From(from: _drops));
        if (error != Error.Ok)
        {
            GD.Print("The log could not be read, the list stays as it was.");
        }
    }

    // 6. Write a log that does not fit into memory
    private void StartLog()
    {
        var options = new ParquetOptions { Layout = Godot.DataLayout.CreateFromClass(type: "DroppedItem") };
        _writer = ParquetWriter.Open(path: "user://drops.parquet", options: options);
    }

    private void LogDrop(DroppedItem item)
    {
        _writer.WriteRecord(record: new Godot.Collections.Dictionary { { "item_name", item.ItemName }, { "level", item.Level }, { "price", item.Price } });
    }

    private void EndLog()
    {
        if (_writer.Close() != Error.Ok) // only now the file is there
        {
            GD.Print(_writer.GetResult().GetErrorMessage());
        }
    }

    // 9. Overwrite one value of a binary file
    private void SetPrice(BinaryLayout layout, int index, int price)
    {
        var writer = BinaryRecordWriter.OpenExisting(path: "user://drops.bin", layout: layout);
        if (writer.OverwriteValue(index: index, field: "price", value: price) != Error.Ok)
        {
            GD.Print("The price stays as it was.");
        }
        writer.Close();
    }

    // 100,000 drops as in the mockup. The first ones have no level.
    private void WriteLargeLog(int withoutLevel)
    {
        StartLog();
        for (int index = 0; index < withoutLevel; index++)
        {
            _writer.WriteRecord(record: new Godot.Collections.Dictionary { { "item_name", "Sword" }, { "price", 10 } });
        }
        var item = new DroppedItem { ItemName = "Sword", Price = 10 };
        for (int level = 1; level <= LevelShares.Length; level++)
        {
            item.Level = level;
            int count = LevelShares[level - 1] * 1000;
            if (level == 1)
            {
                count -= withoutLevel;
            }
            for (int index = 0; index < count; index++)
            {
                LogDrop(item: item);
            }
        }
        EndLog();
    }

    private void ShowState(int state)
    {
        switch (state)
        {
            case 1: // Levels of all drops
                WriteLargeLog(withoutLevel: 0);
                break;
            case 2: // Values are missing
                WriteLargeLog(withoutLevel: 12);
                break;
            case 3: // Nothing found yet
                DirAccess.RemoveAbsolute(path: "user://drops.parquet");
                break;
            case 4: // The file is broken: its end is missing
                WriteLargeLog(withoutLevel: 0);
                byte[] bytes = FileAccess.GetFileAsBytes(path: "user://drops.parquet");
                using (var file = FileAccess.Open(path: "user://drops.parquet", flags: FileAccess.ModeFlags.Write))
                {
                    file.StoreBuffer(buffer: bytes[..^100]);
                }
                break;
        }
        _chart.ShowLevels();
    }
}
