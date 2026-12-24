using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace TruelyInteractive.CompactTableFiles;

/// <summary>3. Draw a chart from one column: how many drops have which level. Same as scripts/gd/level_chart.gd.
/// The four states of the mockup: filled, values missing, nothing yet, broken file.</summary>
public partial class LevelChart : PanelContainer
{
    private const string FilePath = "user://drops.parquet";
    private const float BarHeight = 138;
    private static readonly Color BarColor = new(code: "7fb4e6");

    private HBoxContainer _bars;
    private VBoxContainer _note;
    private Label _headline;
    private Label _message;
    private Button _newLog;

    public override void _Ready()
    {
        _bars = GetNode<HBoxContainer>(path: "%Bars");
        _note = GetNode<VBoxContainer>(path: "%Note");
        _headline = GetNode<Label>(path: "%Headline");
        _message = GetNode<Label>(path: "%Message");
        _newLog = GetNode<Button>(path: "%NewLog");
        _newLog.Pressed += OnNewLogPressed;
    }

    public void ShowLevels()
    {
        DrawChart(levels: []);
        _headline.Hide();
        _newLog.Hide();
        // `using` closes the file at the end. Without it the file stays open until the garbage collector runs, and Windows does not replace an open file.
        using var reader = ParquetReader.Open(path: FilePath);
        if (reader.GetResult().GetError() == Error.FileNotFound || (reader.IsOpen() && reader.GetRecordCount() == 0))
        {
            ShowNote(text: "Your first drop shows up here.", centered: true);
            return;
        }
        if (!reader.IsOpen())
        {
            ShowError(errorMessage: reader.GetResult().GetErrorMessage());
            return;
        }
        long[] missing = reader.GetMissingRecords(column: "level");
        long[] levels = reader.ReadColumnValues(column: "level").AsInt64Array();
        if (!reader.GetResult().IsOk())
        {
            ShowError(errorMessage: reader.GetResult().GetErrorMessage());
            return;
        }
        foreach (long index in missing)
        {
            levels[index] = -1; // so that it is not counted as level 0
        }
        string text = string.Create(CultureInfo.InvariantCulture, $"{reader.GetRecordCount():N0} drops");
        if (missing.Length > 0)
        {
            text += string.Create(CultureInfo.InvariantCulture, $", {missing.Length:N0} without a level");
        }
        ShowNote(text: text, centered: false);
        DrawChart(levels: levels);
    }

    private void DrawChart(long[] levels)
    {
        var counts = new List<int>();
        foreach (long level in levels)
        {
            if (level < 1)
            {
                continue;
            }
            while (level > counts.Count)
            {
                counts.Add(item: 0);
            }
            counts[(int)level - 1]++;
        }
        foreach (Node column in _bars.GetChildren())
        {
            column.Free();
        }
        for (int index = 0; index < counts.Count; index++)
        {
            var column = new VBoxContainer();
            column.Alignment = BoxContainer.AlignmentMode.End;
            column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var bar = new ColorRect();
            bar.Color = BarColor;
            bar.CustomMinimumSize = new Vector2(x: 0, y: BarHeight * counts[index] / counts.Max());
            column.AddChild(node: bar);
            var number = new Label();
            number.Text = $"{index + 1}";
            number.HorizontalAlignment = HorizontalAlignment.Center;
            number.Modulate = new Color(r: 1, g: 1, b: 1, a: 0.73f);
            number.AddThemeFontSizeOverride(name: "font_size", fontSize: 13);
            column.AddChild(node: number);
            _bars.AddChild(node: column);
        }
        _bars.Visible = counts.Count > 0;
    }

    private void ShowNote(string text, bool centered)
    {
        _message.Text = text;
        _message.HorizontalAlignment = centered ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        _note.SizeFlagsVertical = centered ? SizeFlags.ExpandFill : SizeFlags.ShrinkEnd;
    }

    private void ShowError(string errorMessage)
    {
        // `Reading "user://drops.parquet": the end of the file is missing.` The player does not need the path.
        string reason = errorMessage.TrimPrefix(prefix: $"Reading \"{FilePath}\": ");
        ShowNote(text: reason[..1].ToUpperInvariant() + reason[1..], centered: true);
        _headline.Show();
        _newLog.Show();
    }

    private void OnNewLogPressed()
    {
        DirAccess.RemoveAbsolute(path: FilePath);
        ShowLevels();
    }
}
