// WaveEditor.cs
using Godot;

namespace TruelyInteractive.Charts;

public partial class WaveEditor : PanelContainer
{
    private LineChartEdit _chart;
    private readonly ChartSeries _enemies = new();

    // Step 20: the lists before a change.
    private readonly UndoRedo _undo = new();
    private double[] _oldValues;
    private double[] _oldX;

    public override void _Ready()
    {
        // Step 19: let the player change points.
        _chart = GetNode<LineChartEdit>(path: "%WaveChart");
        _enemies.Values = new double[] { 5, 8, 12, 9, 18, 22, 14, 30 };
        _enemies.XValues = new double[] { 1 };
        _chart.AddSeries(series: _enemies);
        _chart.XSnap = 1;
        _chart.ValueSnap = 1;
        _chart.YAxis.AutoMin = false;
        _chart.YAxis.AutoMax = false;
        _chart.YAxis.MaxValue = 40;

        // Step 21: make it fit for touch and gamepad.
        var add = GetNode<Button>(path: "%Add");
        var remove = GetNode<Button>(path: "%Remove");
        _chart.AddThemeConstantOverride(name: "grab_size", constant: 44);
        add.Pressed += _chart.AddPointAfterSelected;
        remove.Pressed += _chart.RemoveSelectedPoint;
        _chart.PointSelected += (index) =>
        {
            add.Disabled = index == LineChartEdit.NoPoint;
            remove.Disabled = index == LineChartEdit.NoPoint;
        };
    }

    public int GetEnemyCount(int wave)
    {
        return Mathf.RoundToInt(s: _enemies.Sample(x: wave));
    }

    // Step 20: add undo. The scene connects both signals of the chart.
    private void OnWaveChartEditStarted()
    {
        _oldValues = _enemies.Values;
        _oldX = _enemies.XValues;
    }

    private void OnWaveChartEditEnded(bool changed)
    {
        if (!changed)
            return;
        _undo.CreateAction(name: "Change waves");
        _undo.AddDoProperty(@object: _enemies, property: "values", value: _enemies.Values);
        _undo.AddDoProperty(@object: _enemies, property: "x_values", value: _enemies.XValues);
        _undo.AddUndoProperty(@object: _enemies, property: "values", value: _oldValues);
        _undo.AddUndoProperty(@object: _enemies, property: "x_values", value: _oldX);
        _undo.CommitAction();
    }

    public void Undo()
    {
        _undo.Undo();
    }

    public void Redo()
    {
        _undo.Redo();
    }

    public override void _ExitTree()
    {
        _undo.Free();
    }

    // Step 22: save the points.
    public void SaveWaves()
    {
        ResourceSaver.Save(resource: _enemies, path: "user://charts_waves.tres");
    }

    public void LoadWaves()
    {
        _enemies.Values = GD.Load<ChartSeries>(path: "user://charts_waves.tres").Values;
    }
}
