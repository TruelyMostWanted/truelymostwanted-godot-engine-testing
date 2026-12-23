using Godot;

namespace TruelyInteractive.RangeSliders;

/// <summary>Minimal example of Range Sliders: the shop with a price filter, the snippets of the wiki guide in order. Same as scripts/gd/Example.gd.
/// Step 1 is the scene, step 10 is DamageBar.cs. The shop, the number fields and the level of the guide share this class.</summary>
public partial class Example : PanelContainer
{
    private HRangeSlider _price;
    private GridContainer _goods;
    private SpinBox _from;
    private SpinBox _to;
    private VRangeSlider _level;

    public override void _Ready()
    {
        // 2. Filter when the player lets go
        _price = GetNode<HRangeSlider>(path: "%PriceSlider");
        _goods = GetNode<GridContainer>(path: "%Goods");
        _price.ValuesChanged += OnPriceValuesChanged;
        _price.DragEnded += OnPriceDragEnded;
        ShowGoods();

        // 3. Add two number fields
        _from = GetNode<SpinBox>(path: "%From");
        _to = GetNode<SpinBox>(path: "%To");
        _from.ValueChanged += OnFromValueChanged;
        _to.ValueChanged += OnToValueChanged;
        _price.ValuesChanged += OnPriceValuesChangedForFields;
        OnPriceValuesChangedForFields(lower: _price.LowerValue, upper: _price.UpperValue);

        // The number of goods of the mockup.
        foreach (Node child in _goods.GetChildren())
        {
            var item = (Control)child;
            item.VisibilityChanged += CountGoods;
        }
        CountGoods();

        // 4. Set both handles by code
        GetNode<Button>(path: "%Reset").Pressed += OnResetPressed;
        var lastVisit = new ConfigFile();
        lastVisit.SetValue(section: "price", key: "lower", value: 1000.0);
        lastVisit.SetValue(section: "price", key: "upper", value: 25000.0);
        RestoreFilter(lastVisit);

        // 7. Let the slider stand: hidden in the shop, the mockup has no level.
        _level = GetNode<VRangeSlider>(path: "%LevelSlider");

        // 5. Keep a distance between the handles
        _level.MinDistance = 4;

        // 6. Choose how far a key moves
        _price.CustomArrowStep = 100;

        // 7. Let the slider stand
        _level.MinValue = 1;
        _level.MaxValue = 60;
        _level.SetValues(lower: 10, upper: 30);

        // 8. Make it fit for touch
        if (DisplayServer.IsTouchscreenAvailable())
        {
            _price.AddThemeConstantOverride(name: "grab_area_size", constant: 44);
        }

        // With a window the shop stays open. Headless it shows each step and quits.
        if (DisplayServer.GetName() != "headless")
        {
            return;
        }
        GD.Print($"Level: {_level.LowerValue} to {_level.UpperValue}");
        _from.Value = 30000; // Stops at the upper handle.
        GD.Print($"From: {_from.Value}");
        OnResetPressed();
        GD.Print($"Show all: {_price.LowerValue} to {_price.UpperValue}, goods: {GetNode<Label>(path: "%Count").Text}");
        // 9. Change the range later
        SetHighestPrice(highest: 150000);
        GD.Print($"Highest price: {_price.MaxValue}, upper value: {_price.UpperValue}");
        GetTree().Quit();
    }

    // 2. Filter when the player lets go
    private void OnPriceValuesChanged(double lower, double upper)
    {
        if (!_price.IsDragging())
        {
            ShowGoods();
        }
    }

    private void OnPriceDragEnded(bool valueChanged)
    {
        if (valueChanged)
        {
            ShowGoods();
        }
    }

    private void ShowGoods()
    {
        foreach (Node child in _goods.GetChildren())
        {
            var item = (Control)child;
            double cost = item.GetMeta(name: "price").AsDouble();
            item.Visible = cost >= _price.LowerValue && cost <= _price.UpperValue;
        }
    }

    // 3. Add two number fields
    private void OnFromValueChanged(double value)
    {
        _price.LowerValue = value;
        _from.SetValueNoSignal(value: _price.LowerValue);
    }

    private void OnToValueChanged(double value)
    {
        _price.UpperValue = value;
        _to.SetValueNoSignal(value: _price.UpperValue);
    }

    private void OnPriceValuesChangedForFields(double lower, double upper)
    {
        _from.SetValueNoSignal(value: lower);
        _to.SetValueNoSignal(value: upper);
    }

    // 4. Set both handles by code
    private void OnResetPressed()
    {
        _price.SetValues(lower: _price.MinValue, upper: _price.MaxValue);
    }

    private void RestoreFilter(ConfigFile filter)
    {
        double lower = filter.GetValue(section: "price", key: "lower", @default: _price.MinValue).AsDouble();
        double upper = filter.GetValue(section: "price", key: "upper", @default: _price.MaxValue).AsDouble();
        _price.SetValuesNoSignal(lower: lower, upper: upper);
        OnPriceValuesChangedForFields(lower: _price.LowerValue, upper: _price.UpperValue);
        ShowGoods();
    }

    // 9. Change the range later
    private void SetHighestPrice(double highest)
    {
        bool noLimit = _price.UpperValue == _price.MaxValue;
        _price.MaxValue = highest;
        if (noLimit)
        {
            _price.UpperValue = highest;
        }
    }

    private void CountGoods()
    {
        int shown = 0;
        foreach (Node child in _goods.GetChildren())
        {
            if (((Control)child).Visible)
            {
                shown++;
            }
        }
        GetNode<Label>(path: "%Count").Text = $"{shown} goods";
    }
}
