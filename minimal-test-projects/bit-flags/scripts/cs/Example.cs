using System.Linq;
using Godot;

namespace TruelyInteractive.BitFlags;

/// <summary>Minimal example of Bit Flags: the menu that chooses what a tower attacks, the snippets of the wiki guide in order. Same as scripts/gd/Example.gd.
/// Step 1 is in project.godot, step 2 is the node Targets in the scene, step 10 is TargetsProperty.cs.</summary>
public partial class Example : PanelContainer
{
    private BitmaskEdit _targets;
    private Tower _tower; // Null while several towers are selected.
    private Tower[] _towers;

    public override void _Ready()
    {
        _targets = GetNode<BitmaskEdit>(path: "%Targets");
        _targets.ValueChanged += OnTargetsValueChanged;
        _targets.BitToggled += OnTargetsBitToggled;
        GetNode<Button>(path: "%All").Pressed += OnAllPressed;
        GetNode<Button>(path: "%None").Pressed += OnNonePressed;
        GetNode<Button>(path: "%Close").Pressed += Hide;

        Tower[] allTowers = GetNode(path: "%Towers").GetChildren().Cast<Tower>().ToArray();
        GetNode<Button>(path: "%One").Pressed += () => Open(selected: allTowers[0]);
        GetNode<Button>(path: "%Three").Pressed += () => OpenAll(selected: allTowers);

        // 8. Make it fit for touch
        if (DisplayServer.IsTouchscreenAvailable())
        {
            _targets.AddThemeConstantOverride(name: "cell_height", constant: 44);
            _targets.Columns = 1;
        }

        // 3. Show a tower and keep the choice
        Open(selected: allTowers[0]);

        // With a window the menu stays open. Headless it shows each step and quits.
        if (DisplayServer.GetName() != "headless")
        {
            return;
        }
        GD.Print($"Walkers: {_tower.CanAttack(kind: 1)}, Flyers: {_tower.CanAttack(kind: 2)}");
        if (_targets.GetBitValue(bitNumber: 3))
        {
            GD.Print($"On: {_targets.GetBitName(bitNumber: 3)}");
        }
        _targets.SetBitValue(bitNumber: 4, value: true);
        GD.Print($"Bosses on: {_targets.Value}");
        OnAllPressed();
        GD.Print($"All: {_tower.Targets}");
        OnNonePressed();
        GD.Print($"None: {_tower.Targets}");
        _tower.Targets = 5;
        OpenAll(selected: allTowers);
        GD.Print($"Walkers mixed: {_targets.IsBitMixed(bitNumber: 1)}, Swimmers on: {_targets.GetBitValue(bitNumber: 3)}");
        ShowLayers();
        ShowUnlocks();
        SaveNumber();
        GetTree().Quit();
    }

    // 3. Show a tower and keep the choice
    public void Open(Tower selected)
    {
        _tower = selected;
        _towers = new[] { selected };
        _targets.Value = _tower.Targets;
        GetNode<Label>(path: "%Title").Text = _tower.Name;
        GetNode<Label>(path: "%Selected").Text = "1 tower selected";
        Show();
        _targets.GrabFocus(); // For players with a keyboard or gamepad.
    }

    private void OnTargetsValueChanged(long value)
    {
        if (_tower != null)
        {
            _tower.Targets = value;
        }
    }

    // 4. Add buttons for all and none
    private void OnAllPressed()
    {
        _targets.Value = 15; // 1 + 2 + 4 + 8
        foreach (Tower tower in _towers)
        {
            tower.Targets = _targets.Value;
        }
    }

    private void OnNonePressed()
    {
        _targets.Value = 0;
        foreach (Tower tower in _towers)
        {
            tower.Targets = _targets.Value;
        }
    }

    // 5. Change several towers at once
    public void OpenAll(Tower[] selected)
    {
        _tower = null;
        _towers = selected;
        var values = new long[_towers.Length];
        for (int i = 0; i < _towers.Length; i++)
        {
            values[i] = _towers[i].Targets;
        }
        _targets.ShowValues(values: values);
        GetNode<Label>(path: "%Title").Text = "Towers";
        GetNode<Label>(path: "%Selected").Text = $"{_towers.Length} towers selected";
        Show();
    }

    private void OnTargetsBitToggled(long bitNumber, bool toggledOn)
    {
        long bit = 1L << (int)(bitNumber - 1);
        foreach (Tower tower in _towers)
        {
            tower.Targets = toggledOn ? tower.Targets | bit : tower.Targets & ~bit;
        }
    }

    // 6. Show the layer names of the project
    private static void ShowLayers()
    {
        var body = new StaticBody2D();
        body.CollisionMask = 6;
        var layers = new BitmaskEdit();
        layers.NamesSetting = "layer_names/2d_physics";
        layers.Value = body.CollisionMask;
        layers.ValueChanged += (value) => body.CollisionMask = (uint)value;
        GD.Print($"Layers 2 and 3: {layers.GetBitValue(bitNumber: 2) && layers.GetBitValue(bitNumber: 3)}");
        layers.Free();
        body.Free();
    }

    // 7. Use more than 64 bits
    private static void ShowUnlocks()
    {
        var unlocks = new BitmaskEdit();
        unlocks.BitCount = 96;
        unlocks.Columns = 16;
        unlocks.Value = 1;
        unlocks.HighValue = 32;
        GD.Print($"Bit 70: {unlocks.GetBitValue(bitNumber: 70)}");
        unlocks.Free();
    }

    // 9. Save the number
    private void SaveNumber()
    {
        var config = new ConfigFile();
        config.SetValue(section: "tower", key: "targets", value: _towers[0].Targets);
        _towers[0].Targets = config.GetValue(section: "tower", key: "targets", @default: 5).AsInt64();
        GD.Print($"ConfigFile: {_towers[0].Targets}");

        long number = (1L << 60) + 1; // Too large for the float of JSON.
        string text = number.ToString();
        GD.Print($"JSON: {long.Parse(s: text) == number}");
    }
}
