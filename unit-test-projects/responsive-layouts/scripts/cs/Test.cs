using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ResponsiveLayouts;

/// <summary>
/// Checks of Responsive Layouts, one per requirement of #962. Same tests as scripts/gd/Test.gd.
/// REQ-23 is this file in both languages, REQ-24 the same checks in every export.
/// </summary>
public partial class Test : FeatureTest
{
    private readonly ResponsiveRule _wide = GD.Load<ResponsiveRule>(path: "res://resources/wide.tres");
    private Window _window; // A window inside the game, so its shape can change without a screen.

    protected override async Task RunTests()
    {
        GetWindow().GuiEmbedSubwindows = true;
        _window = new Window { Size = new Vector2I(1152, 648) };
        AddChild(_window);
        await Frame();
        await TestRowAndColumn();
        await TestWidthOfTheContainer();
        await TestAspectRatio();
        await TestHighestLimit();
        await TestNoRoom();
        await TestValuesOfARule();
        await TestSignalAndQuestion();
        await TestSharedFile();
        TestWrongNumbers();
        await TestSafeArea();
        await TestNested();
    }

    private async Task Frame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static ResponsiveRule Rule(int minWidth, float minAspectRatio = 0)
        => new() { MinWidth = minWidth, MinAspectRatio = minAspectRatio };

    private static Godot.Collections.Array<ResponsiveRule> Rules(params ResponsiveRule[] rules) => new(rules);

    /// <summary>A column with four children of 100 x 40, so the row needs 400.</summary>
    private ResponsiveContainer Menu(float width, params ResponsiveRule[] rules)
    {
        var menu = new ResponsiveContainer
        {
            Direction = FlexContainer.DirectionMode.Column,
            Gap = 0,
            LineGap = 0,
            Rules = Rules(rules),
        };
        for (int i = 0; i < 4; i++)
        {
            menu.AddChild(new Control { CustomMinimumSize = new Vector2(100, 40) });
        }
        _window.AddChild(menu);
        menu.Size = new Vector2(width, 300);
        return menu;
    }

    private static Vector2 Place(ResponsiveContainer menu, int index) => menu.GetChild<Control>(index).Position;

    private async Task TestRowAndColumn()
    {
        var menu = Menu(500, Rule(400));
        await Frame();
        ExpectEqual(Place(menu, 1), new Vector2(100, 0), "REQ-1 a row when there is room");
        menu.Size = new Vector2(300, 300);
        await Frame();
        ExpectEqual(Place(menu, 1), new Vector2(0, 40), "REQ-1 a column when not");
        menu.QueueFree();
    }

    private async Task TestWidthOfTheContainer()
    {
        var rule = Rule(400);
        var sidebar = Menu(160, rule);
        var page = Menu(900, rule);
        await Frame();
        ExpectEqual(sidebar.GetActiveRule(), null, "REQ-2 a column in the sidebar of a wide window");
        ExpectEqual(page.GetActiveRule(), rule, "REQ-2 a row in the page of the same window");
        sidebar.QueueFree();
        page.QueueFree();
    }

    private async Task TestAspectRatio()
    {
        var rule = Rule(0, 1);
        var menu = Menu(500, rule);
        await Frame();
        ExpectEqual(menu.GetActiveRule(), rule, "REQ-3 window wider than high");
        _window.Size = new Vector2I(411, 914);
        await Frame();
        ExpectEqual(menu.GetActiveRule(), null, "REQ-3 window higher than wide");
        _window.Size = new Vector2I(1152, 648);
        menu.QueueFree();
    }

    private async Task TestHighestLimit()
    {
        var small = Rule(400);
        var middle = Rule(600);
        var large = Rule(800);
        var menu = Menu(700, large, small, middle);
        await Frame();
        ExpectEqual(menu.GetActiveRule(), middle, "REQ-4 the highest limit that is reached");
        menu.Rules = Rules(middle, large, small);
        await Frame();
        ExpectEqual(menu.GetActiveRule(), middle, "REQ-4 the same in another order");
        menu.QueueFree();
    }

    private async Task TestNoRoom()
    {
        var row = Rule(200);
        var lines = Rule(100);
        lines.Wrap = FlexContainer.WrapMode.Wrap;
        var menu = Menu(300, row, lines);
        await Frame();
        ExpectEqual(menu.GetActiveRule(), lines, "REQ-5 no room for the row, the next smaller rule");
        menu.Size = new Vector2(400, 300);
        await Frame();
        ExpectEqual(menu.GetActiveRule(), row, "REQ-5 the row as soon as it fits");
        menu.QueueFree();
    }

    private async Task TestValuesOfARule()
    {
        var rule = Rule(0);
        rule.Direction = FlexContainer.DirectionMode.Row;
        rule.Wrap = FlexContainer.WrapMode.Wrap;
        rule.Justify = FlexContainer.JustifyMode.End;
        rule.AlignItems = FlexContainer.AlignMode.Start;
        rule.Gap = 20;
        rule.LineGap = 10;
        var menu = Menu(250, rule);
        await Frame();
        ExpectEqual(Place(menu, 0), new Vector2(30, 0), "REQ-7 justify and gap");
        ExpectEqual(Place(menu, 2), new Vector2(30, 50), "REQ-7 wrap and line_gap");
        ExpectEqual(menu.GetChild<Control>(0).Size, new Vector2(100, 40), "REQ-7 align_items");
        rule.Direction = FlexContainer.DirectionMode.Column;
        rule.Wrap = FlexContainer.WrapMode.None;
        rule.Justify = FlexContainer.JustifyMode.Start;
        rule.Gap = -1;
        menu.Gap = 6;
        await Frame();
        ExpectEqual(Place(menu, 1), new Vector2(0, 46), "REQ-7 direction, and -1 takes the gap of the container");
        menu.QueueFree();
    }

    private async Task TestSignalAndQuestion()
    {
        var rule = Rule(400);
        var menu = Menu(300, rule);
        await Frame();
        var heard = new List<ResponsiveRule>();
        menu.RuleChanged += heard.Add;
        menu.Size = new Vector2(500, 300);
        await Frame();
        menu.Size = new Vector2(300, 300);
        await Frame();
        menu.RuleChanged -= heard.Add;
        Expect(heard.SequenceEqual(new[] { rule, null }), "REQ-12 rule_changed says which rule applies");
        ExpectEqual(menu.FindRule(width: 500, aspectRatio: 1), rule, "REQ-12 find_rule for a wide size");
        ExpectEqual(menu.FindRule(width: 300, aspectRatio: 1), null, "REQ-12 find_rule for a narrow size");
        menu.QueueFree();
    }

    private async Task TestSharedFile()
    {
        var first = Menu(600, _wide);
        var second = Menu(800, _wide);
        await Frame();
        Expect(first.GetActiveRule() == _wide && second.GetActiveRule() == _wide, "REQ-13 two menus use wide.tres");
        _wide.MinAspectRatio = 2;
        await Frame();
        Expect(first.GetActiveRule() == null && second.GetActiveRule() == null, "REQ-13 a change of the file reaches both");
        _wide.MinAspectRatio = 1;
        first.QueueFree();
        second.QueueFree();
    }

    // Both lines print an error, that is what they check. The warnings are only in the editor: unit tests of the engine.
    private void TestWrongNumbers()
    {
        var rule = Rule(400, 1);
        rule.MinWidth = -600;
        ExpectEqual(rule.MinWidth, 400, "REQ-21 a negative width changes nothing");
        rule.MinAspectRatio = float.NaN;
        ExpectEqual(rule.MinAspectRatio, 1f, "REQ-21 a ratio that is not a number changes nothing");
    }

    private async Task TestSafeArea()
    {
        var safe = new SafeAreaContainer();
        var child = new Control();
        safe.AddChild(child);
        _window.AddChild(safe);
        safe.Size = new Vector2(300, 200);
        await Frame();
        ExpectEqual(child.GetRect(), new Rect2(0, 0, 300, 200), "REQ-23 SafeAreaContainer without a notch");
        ExpectEqual(safe.GetSafeMargin(Side.Left), 0f, "REQ-23 get_safe_margin without a notch");
        safe.SafeSides &= ~SafeAreaContainer.SafeSide.Bottom;
        ExpectEqual(safe.SafeSides, SafeAreaContainer.SafeSide.Left | SafeAreaContainer.SafeSide.Top | SafeAreaContainer.SafeSide.Right, "REQ-23 safe_sides without the bottom");
        safe.QueueFree();
    }

    // The inventory of the guide with the three windows of its table.
    private async Task TestNested()
    {
        var beside = Rule(420);
        beside.Gap = 8;
        var details = new ResponsiveContainer
        {
            Direction = FlexContainer.DirectionMode.Column,
            Gap = 8,
            Rules = Rules(beside),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        details.AddChild(new Control { CustomMinimumSize = new Vector2(128, 128) });
        var cards = new FlexContainer
        {
            Wrap = FlexContainer.WrapMode.Wrap,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        for (int i = 0; i < 12; i++)
        {
            cards.AddChild(new Control { CustomMinimumSize = new Vector2(96, 96) });
        }
        var layout = new ResponsiveContainer
        {
            Direction = FlexContainer.DirectionMode.Column,
            Gap = 16,
            Rules = Rules(_wide),
        };
        layout.AddChild(cards);
        layout.AddChild(details);
        _window.AddChild(layout);

        var changes = new List<ResponsiveRule>();
        details.RuleChanged += changes.Add;
        (Vector2I Window, float Width, ResponsiveRule Outer, ResponsiveRule Inner)[] table =
        [
            (new Vector2I(1152, 648), 568, _wide, beside),
            (new Vector2I(800, 600), 392, _wide, null),
            (new Vector2I(411, 914), 379, null, null),
        ];
        foreach (var row in table)
        {
            _window.Size = row.Window;
            layout.Size = new Vector2(row.Window.X, row.Window.Y) - new Vector2(32, 32);
            await Frame();
            ExpectEqual(details.Size.X, row.Width, $"REQ-26 width of the details at {row.Window}");
            ExpectEqual(layout.GetActiveRule(), row.Outer, $"REQ-26 outer rule at {row.Window}");
            ExpectEqual(details.GetActiveRule(), row.Inner, $"REQ-26 inner rule at {row.Window}");
        }
        for (int i = 0; i < 3; i++)
        {
            await Frame();
        }
        details.RuleChanged -= changes.Add;
        Expect(changes.SequenceEqual(new[] { beside, null }), "REQ-26 one change per new size, then rest");
        layout.QueueFree();
    }
}
