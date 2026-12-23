using Godot;

namespace TruelyInteractive.ResponsiveLayouts;

/// <summary>
/// Example of Responsive Layouts: the title screen (example_cs.tscn) and the inventory (inventory_cs.tscn) of the wiki guide.
/// Same as scripts/gd/Example.gd.
/// </summary>
public partial class Example : Control
{
    private ResponsiveContainer _menu;

    public override async void _Ready()
    {
        GetNode<Button>(path: "Shapes/Desktop").Pressed += () => SetWindowSize(new Vector2I(1152, 648));
        GetNode<Button>(path: "Shapes/Tablet").Pressed += () => SetWindowSize(new Vector2I(800, 600));
        GetNode<Button>(path: "Shapes/Phone").Pressed += () => SetWindowSize(new Vector2I(411, 914));

        if (HasNode("Layout"))
        {
            MakeInventory();
        }
        else
        {
            MakeTitleScreen();
        }

        if (DisplayServer.GetName() == "headless")
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var container = _menu ?? GetNode<ResponsiveContainer>(path: "Layout");
            GD.Print("Layout in use: ", container.GetActiveRule());
            GetTree().Quit();
        }
    }

    public override void _ExitTree()
    {
        if (_menu != null)
        {
            _menu.RuleChanged -= OnRuleChanged;
        }
    }

    private void SetWindowSize(Vector2I shape)
    {
        GetWindow().Size = shape;
    }

    // 7. Do more when the layout changes
    private void MakeTitleScreen()
    {
        _menu = GetNode<ResponsiveContainer>(path: "Safe/Column/Menu");
        _menu.RuleChanged += OnRuleChanged;
        GetNode<Control>(path: "Safe/Column/Menu/Continue").GrabFocus();
    }

    private void OnRuleChanged(ResponsiveRule rule)
    {
        GetNode<Control>(path: "Safe/Column/Logo").Visible = rule != null;
    }

    // 9. Put one inside another
    private void MakeInventory()
    {
        var wide = GD.Load<ResponsiveRule>(path: "res://responsive-layouts/resources/wide.tres");
        GetNode<ResponsiveContainer>(path: "Layout").Rules = new Godot.Collections.Array<ResponsiveRule> { wide };

        var cards = GetNode<Godot.FlexContainer>(path: "Layout/Cards");
        cards.Wrap = Godot.FlexContainer.WrapMode.Wrap;
        cards.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        var beside = new ResponsiveRule();
        beside.ResourceName = "Beside";
        beside.MinWidth = 420;
        beside.AlignItems = Godot.FlexContainer.AlignMode.Start;
        beside.Gap = 8;

        var details = GetNode<ResponsiveContainer>(path: "Layout/Details");
        details.Rules = new Godot.Collections.Array<ResponsiveRule> { beside };
        details.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        GetNode<Control>(path: "Layout/Cards/Card1").GrabFocus();
    }
}
