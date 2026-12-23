using Godot;

namespace TruelyInteractive.ArrayQueuesAndHeaps;

/// <summary>Minimal example of Queues and heaps with Array: a small battle with steps 1 to 4 and 7 of the wiki guide. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Control
{
    public partial class Unit : RefCounted
    {
        public string Name { get; set; }
        public int Delay { get; set; }
        public int Attacks { get; private set; }

        public void Attack()
        {
            Attacks++;
        }
    }

    // Fill and border of the circle of each unit.
    private static readonly System.Collections.Generic.Dictionary<string, (Color Fill, Color Border)> Colors = new()
    {
        ["Goblin"] = (new Color(code: "5f8f4e"), new Color(code: "344f2b")),
        ["Archer"] = (new Color(code: "3f8b8b"), new Color(code: "234c4c")),
        ["Orc"] = (new Color(code: "8a6a3c"), new Color(code: "4c3a21")),
        ["Knight"] = (new Color(code: "a14b4b"), new Color(code: "592929")),
        ["Wizard"] = (new Color(code: "7b5aa6"), new Color(code: "44325b")),
        ["Troll"] = (new Color(code: "5b6f99"), new Color(code: "323d54")),
    };

    private Godot.Collections.Array<Unit> _gate = new();
    private Godot.Collections.Array<Godot.Collections.Array> _turns = new();
    private int _counter;

    private HBoxContainer _turnsRow;
    private HBoxContainer _gateRow;
    private VBoxContainer _scoreList;
    private Label _message;

    public override async void _Ready()
    {
        _turnsRow = GetNode<HBoxContainer>(path: "NextTurns/VBoxContainer/Row");
        _gateRow = GetNode<HBoxContainer>(path: "Gate/VBoxContainer/Row");
        _scoreList = GetNode<VBoxContainer>(path: "BestScores/VBoxContainer/Scores");
        _message = GetNode<Label>(path: "Message");
        // 1. Let enemies wait at the gate
        _gate.Enqueue(value: new Unit { Name = "Troll", Delay = 18 });
        _gate.Enqueue(value: new Unit { Name = "Goblin", Delay = 12 });
        _gate.Enqueue(value: new Unit { Name = "Orc", Delay = 15 });
        // 2. Who acts next?
        var units = new Unit[]
        {
            new() { Name = "Goblin", Delay = 12 },
            new() { Name = "Archer", Delay = 14 },
            new() { Name = "Orc", Delay = 15 },
            new() { Name = "Knight", Delay = 21 },
            new() { Name = "Wizard", Delay = 21 },
        };
        foreach (Unit unit in units)
        {
            AddUnitInOrder(unit: unit, time: unit.Delay);
        }
        // 7. Keep the best scores in order
        var better = Callable.From(func: (Godot.Collections.Array a, Godot.Collections.Array b) => a[1].AsInt32() > b[1].AsInt32());
        var scores = new Godot.Collections.Array<Godot.Collections.Array>
        {
            new Godot.Collections.Array { "Mia", 400 },
            new Godot.Collections.Array { "Ben", 250 },
        };
        int place = scores.InsertSortedCustom(value: new Godot.Collections.Array { "You", 300 }, func: better);
        GD.Print($"You are number {place + 1}");
        ShowScores(scores: scores, place: place);
        // One turn per second, until nobody is left.
        while (_turns.Count > 0)
        {
            ShowTurns();
            ShowGate();
            NextTurn();
            await ToSignal(source: GetTree().CreateTimer(timeSec: 1.0), signal: SceneTreeTimer.SignalName.Timeout);
        }
        ShowTurns();
        ShowGate();
        _message.Text = "Victory!";
        GD.Print(_message.Text);
        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
    }

    private void LetOneIn(int time)
    {
        if (_gate.Count == 0)
        {
            return;  // Nobody waits.
        }
        Unit unit = _gate.Dequeue();
        AddUnitInOrder(unit: unit, time: time + unit.Delay);
    }

    private void NextTurn()
    {
        Godot.Collections.Array turn = _turns.DequeueByPriority();  // the smallest time
        int time = turn[0].AsInt32();
        var unit = turn[2].As<Unit>();
        unit.Attack();
        GD.Print($"{unit.Name} at {time}");
        if (unit.Attacks < 2)
        {
            int nextTime = time + unit.Delay;
            _message.Text = $"{unit.Name} attacks. Its next turn is at {nextTime}.";
            AddUnitInOrder(unit: unit, time: nextTime);  // back with a later time
        }
        else
        {
            _message.Text = $"{unit.Name} attacks.";
            LetOneIn(time: time);  // The unit leaves, there is room for the next one.
        }
    }

    // 4. Two units at the same time: the counter keeps the order in which they came.
    private void AddUnitInOrder(Unit unit, int time)
    {
        _counter++;
        _turns.EnqueueByPriority(value: new Godot.Collections.Array { time, _counter, unit });
    }

    // 3. Show the whole turn order
    private void ShowTurns()
    {
        Clear(row: _turnsRow);
        _turns.Sort();  // It stays a priority queue.
        for (int i = 0; i < _turns.Count; i++)
        {
            VBoxContainer entry = AddUnitEntry(row: _turnsRow, unit: _turns[i][2].As<Unit>(), width: 78, isNext: i == 0);
            Label time = AddLabel(parent: entry, text: $"at {_turns[i][0]}", height: 23, alignment: HorizontalAlignment.Center);
            time.Modulate = new Color(c: Godot.Colors.White, a: 0.5f);
        }
        if (_turns.Count == 0)
        {
            AddLabel(parent: _turnsRow, text: "The battle is over", height: 104).Modulate = new Color(c: Godot.Colors.White, a: 0.5f);
        }
    }

    private void ShowGate()
    {
        Clear(row: _gateRow);
        foreach (Unit unit in _gate)
        {
            AddUnitEntry(row: _gateRow, unit: unit, width: 72, isNext: false);
        }
        if (_gate.Count == 0)
        {
            AddLabel(parent: _gateRow, text: "Nobody waits at the gate", height: 79).Modulate = new Color(c: Godot.Colors.White, a: 0.5f);
        }
    }

    private void ShowScores(Godot.Collections.Array<Godot.Collections.Array> scores, int place)
    {
        for (int i = 0; i < scores.Count; i++)
        {
            Label row = AddLabel(parent: _scoreList, text: $"{i + 1}. {scores[i][0]}", height: 27);
            var style = new StyleBoxFlat
            {
                BgColor = new Color(c: Godot.Colors.White, a: i == place ? 0.2f : 0.0f),
                ContentMarginLeft = 8,
                ContentMarginBottom = 2,
            };
            style.SetCornerRadiusAll(radius: 3);
            row.AddThemeStyleboxOverride(name: "normal", stylebox: style);
            Label points = AddLabel(parent: row, text: $"{scores[i][1]}", height: 25, alignment: HorizontalAlignment.Right);
            points.SetAnchorsAndOffsetsPreset(preset: LayoutPreset.FullRect);
            points.OffsetRight = -8;
            points.OffsetBottom = -2;
        }
    }

    private static VBoxContainer AddUnitEntry(HBoxContainer row, Unit unit, int width, bool isNext)
    {
        var entry = new VBoxContainer { CustomMinimumSize = new Vector2(x: width, y: 0) };
        entry.AddThemeConstantOverride(name: "separation", constant: 0);
        row.AddChild(node: entry);
        Label circle = AddLabel(parent: entry, text: unit.Name[..1], height: 54, alignment: HorizontalAlignment.Center);
        circle.CustomMinimumSize = new Vector2(x: 54, y: 54);
        circle.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        circle.AddThemeFontSizeOverride(name: "font_size", fontSize: 22);
        var style = new StyleBoxFlat
        {
            BgColor = Colors[unit.Name].Fill,
            BorderColor = isNext ? Godot.Colors.White : Colors[unit.Name].Border,
            CornerDetail = 16,
        };
        style.SetBorderWidthAll(width: 3);
        style.SetCornerRadiusAll(radius: 27);
        circle.AddThemeStyleboxOverride(name: "normal", stylebox: style);
        AddLabel(parent: entry, text: unit.Name, height: 26, alignment: HorizontalAlignment.Center).VerticalAlignment = VerticalAlignment.Bottom;
        return entry;
    }

    private static Label AddLabel(Control parent, string text, int height, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            Text = text,
            CustomMinimumSize = new Vector2(x: 0, y: height),
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
        };
        parent.AddChild(node: label);
        return label;
    }

    private static void Clear(HBoxContainer row)
    {
        foreach (Node child in row.GetChildren())
        {
            child.Free();
        }
    }
}
