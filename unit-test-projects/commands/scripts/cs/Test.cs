using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;
using TruelyInteractive.Checks;

namespace TruelyInteractive.CommandsGuide;

/// <summary>
/// Full API test of the command server (Command, Commands, CommandServer, CommandResult, CheatCode, CheatStep). Same tests as scripts/gd/Test.gd.
/// Prints no expected ERROR or WARNING: duplicate names and short value collisions are covered by the unit tests.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Record = "commands_test/record";
    private const string HistoryPath = "user://commands_test_history.txt";
    private const int BenchCount = 2000;
    private const long DefaultKinds = (long)(Command.CommandKind.Chat | Command.CommandKind.Gameplay | Command.CommandKind.Debug);

    private readonly List<Dictionary> _calls = new();
    private readonly List<(string Text, CommandServer.OutputLevel Level)> _outputs = new();
    private Commands _commands;

    protected override Task RunTests()
    {
        TestDefaults();
        TestCommandResource();
        Setup();
        TestResolution();
        TestExamples();
        TestQuoting();
        TestPlaceholders();
        TestErrors();
        TestKinds();
        TestHelpAndCompletion();
        TestHistory();
        TestOutputAdded();
        TestIndexFollowsChanges();
        TestMeasure();
        TestCommandLine();
        TestCommandConsole();
        TestCheatCodes();
        Teardown();
        return Task.CompletedTask;
    }

    private int RecordCall(Dictionary args)
    {
        _calls.Add(args);
        return args.Count;
    }

    private void OnOutputAdded(string text, CommandServer.OutputLevel level)
    {
        _outputs.Add((text, level));
    }

    private static DataLayoutColumn Column(string name, Variant.Type type, DataLayoutColumn.ColumnKind kind = DataLayoutColumn.ColumnKind.None, string[] enumNames = null)
    {
        var column = new DataLayoutColumn();
        column.Name = name;
        column.ValueType = type;
        column.Kind = kind;
        column.EnumNames = enumNames ?? System.Array.Empty<string>();
        return column;
    }

    private static Command MakeCommand(string domain, string name, string subcommand, DataLayoutColumn[] columns = null, Command.CommandKind kind = Command.CommandKind.Gameplay, Command.CommandFlag flags = 0, Array defaults = null)
    {
        var layout = new DataLayout();
        layout.Columns = new Array<DataLayoutColumn>(columns ?? System.Array.Empty<DataLayoutColumn>());
        var command = new Command();
        command.Domain = domain;
        command.Name = name;
        command.Subcommand = subcommand;
        command.Kind = kind;
        command.Flags = flags;
        command.CallName = Record;
        command.Parameters = layout;
        command.DefaultValues = defaults ?? new Array();
        return command;
    }

    private Dictionary LastCall()
    {
        return _calls.Count > 0 ? _calls[^1] : new Dictionary();
    }

    private static Dictionary Args(params (string Key, Variant Value)[] pairs)
    {
        var args = new Dictionary();
        foreach (var (key, value) in pairs)
        {
            args[key] = value;
        }
        return args;
    }

    private static bool SameArgs(Dictionary actual, Dictionary expected)
    {
        return actual.RecursiveEqual(expected);
    }

    private void TestDefaults()
    {
        ExpectEqual((long)CommandServer.EnabledKinds, DefaultKinds, "EnabledKinds defaults to Chat | Gameplay | Debug in a debug build");
        ExpectEqual(CommandServer.HistorySize, 100, "HistorySize defaults to 100");
        ExpectEqual(CommandServer.HistoryPath, "user://command_history.txt", "HistoryPath default");
        ExpectEqual((bool)ProjectSettings.GetSetting("application/commands/console"), false, "the console setting defaults to false");
        Expect(CommandServer.IsConsoleAvailable(), "the console is available in a debug build");
        ExpectEqual((long)Command.CommandKind.Chat, 1L, "Chat is 1");
        ExpectEqual((long)Command.CommandKind.Cheat, 16L, "Cheat is 16");
        ExpectEqual((long)Command.CommandFlag.ShortValues, 2L, "ShortValues is 2");
    }

    private void TestCommandResource()
    {
        DataLayoutColumn amount = Column("ItemAmount", Variant.Type.Int);
        DataLayoutColumn nameColumn = Column("ItemName", Variant.Type.String);
        Command command = MakeCommand("item", "slot", "set", new[] { nameColumn, amount }, Command.CommandKind.Gameplay, 0, new Array { 1 });
        ExpectEqual(command.GetFullName(), "item slot set", "GetFullName joins domain, name and subcommand");
        ExpectEqual(command.GetUsage(), "/item slot set <ItemName: String> [ItemAmount: int = 1]", "GetUsage lists required and optional columns");
        ExpectEqual(command.Kind, Command.CommandKind.Gameplay, "Kind");
        var group = new Commands();
        group.Entries = new Array<Command> { command };
        ExpectEqual(group.Entries.Count, 1, "Commands.Entries holds the command");
    }

    private void Setup()
    {
        CallableServer.RegisterCallable(Record, new Callable(this, MethodName.RecordCall));
        TextInsertionServer.SetValue("self", 17);
        CommandServer.HistoryPath = "";
        CommandServer.ClearHistory();
        CommandServer.OutputAdded += OnOutputAdded;
        DataLayoutColumn itemName = Column("ItemName", Variant.Type.String);
        DataLayoutColumn itemAmount = Column("ItemAmount", Variant.Type.Int);
        DataLayoutColumn target = Column("TargetInventory", Variant.Type.Int);
        DataLayoutColumn slot = Column("Slot", Variant.Type.Int);
        DataLayoutColumn emote = Column("Emote", Variant.Type.Int, DataLayoutColumn.ColumnKind.Enum, new[] { "Dance", "Laugh", "Wave" });
        var optionalLast = new Array { default(Variant) };
        var amountThenLast = new Array { 1, default(Variant) };
        var list = new Array<Command>();
        list.Add(MakeCommand("reload", "", ""));
        list.Add(MakeCommand("emote", "", "", new[] { emote, Column("Target", Variant.Type.Int) }, Command.CommandKind.Chat, Command.CommandFlag.ShortValues, optionalLast));
        list.Add(MakeCommand("item", "", "", new[] { Column("Query", Variant.Type.String) }, Command.CommandKind.Gameplay, 0, new Array { "all" }));
        list.Add(MakeCommand("item", "add", "", new[] { itemName, itemAmount, target }, Command.CommandKind.Gameplay, 0, amountThenLast));
        list.Add(MakeCommand("item", "add all", "", new[] { target }, Command.CommandKind.Gameplay, 0, optionalLast));
        list.Add(MakeCommand("item", "slot", "set", new[] { slot, itemName, itemAmount, target }, Command.CommandKind.Gameplay, 0, amountThenLast));
        list.Add(MakeCommand("item", "slot", "clear", new[] { slot }));
        list.Add(MakeCommand("god", "", "", null, Command.CommandKind.Cheat));
        list.Add(MakeCommand("cheats", "", "enable", null, Command.CommandKind.Api));
        list.Add(MakeCommand("secret", "", "", null, Command.CommandKind.Gameplay, Command.CommandFlag.Hidden));
        Command broken = MakeCommand("broken", "", "");
        broken.CallName = "commands_test/not_registered";
        list.Add(broken);
        _commands = new Commands();
        _commands.Entries = list;
        CommandServer.AddCommands(_commands);
    }

    private void Teardown()
    {
        CommandServer.RemoveCommands(_commands);
        CommandServer.OutputAdded -= OnOutputAdded;
        CommandServer.EnabledKinds = (Command.CommandKind)DefaultKinds;
        CommandServer.HistoryPath = "user://command_history.txt";
        TextInsertionServer.RemoveValue("self");
        CallableServer.UnregisterAll(this);
    }

    private void TestResolution()
    {
        ExpectEqual(CommandServer.Resolve("/reload").GetFullName(), "reload", "domain only");
        ExpectEqual(CommandServer.Resolve("/item add torch").GetFullName(), "item add", "name");
        ExpectEqual(CommandServer.Resolve("/item add all 3").GetFullName(), "item add all", "the longest name wins");
        ExpectEqual(CommandServer.Resolve("/item slot set 1 torch").GetFullName(), "item slot set", "subcommand");
        ExpectEqual(CommandServer.Resolve("/item sword").GetFullName(), "item", "default variant");
        ExpectEqual(CommandServer.Resolve("/dance").GetFullName(), "emote", "short value");
        Expect(CommandServer.Resolve("/item slot") == null, "no default variant resolves to null");
        Expect(CommandServer.Resolve("/unknown") == null, "unknown domain resolves to null");
    }

    private void TestExamples()
    {
        _calls.Clear();
        Expect(CommandServer.Run("/reload").Ok, "/reload runs");
        CommandResult result = CommandServer.Run("/item add torch 20 {self}");
        Expect(result.Ok, "/item add torch 20 {self} runs");
        ExpectEqual((int)result.Value, 3, "the return value is the result value");
        Expect(SameArgs(LastCall(), Args(("ItemName", "torch"), ("ItemAmount", 20), ("TargetInventory", 17))), "/item add passes typed values");
        Expect(CommandServer.Run("/item slot set 1 torch 20 {self}").Ok, "/item slot set runs");
        Expect(SameArgs(LastCall(), Args(("Slot", 1), ("ItemName", "torch"), ("ItemAmount", 20), ("TargetInventory", 17))), "/item slot set passes typed values");
        Expect(CommandServer.Run("/item add torch").Ok, "defaults fill missing words");
        Expect(SameArgs(LastCall(), Args(("ItemName", "torch"), ("ItemAmount", 1), ("TargetInventory", 0))), "column default, else the empty value");
        Expect(CommandServer.Run("/emote dance").Ok, "/emote dance runs");
        Dictionary longForm = LastCall();
        Expect(CommandServer.Run("/dance").Ok, "/dance runs");
        Expect(SameArgs(LastCall(), longForm), "/dance equals /emote dance");
        Expect(SameArgs(longForm, Args(("Emote", 0), ("Target", 0))), "enum names match case-insensitively and give the index");
    }

    private void TestQuoting()
    {
        Expect(CommandServer.Run("/item \"add\"").Ok, "quoted name runs the default variant");
        Expect(SameArgs(LastCall(), Args(("Query", "add"))), "a quoted word is a value");
        Expect(CommandServer.Run("/item add \"torch with spaces\" 2").Ok, "quoted value with spaces");
        ExpectEqual((string)LastCall()["ItemName"], "torch with spaces", "quotes keep spaces");
    }

    private void TestPlaceholders()
    {
        Expect(CommandServer.Run("/item add torch 2 {self}").Ok, "placeholder value");
        ExpectEqual(LastCall()["TargetInventory"].VariantType, Variant.Type.Int, "{self} stays an int");
        Expect(CommandServer.Run("/item add torch 2 \"{self}0\"").Ok, "text with a placeholder inside");
        ExpectEqual((int)LastCall()["TargetInventory"], 170, "mixed text converts to the column type");
        ExpectEqual(CommandServer.Run("/item add torch 2 {nobody}").Error, Error.CantResolve, "unknown placeholder");
    }

    private void TestErrors()
    {
        ExpectEqual(CommandServer.Run("/unknown").Error, Error.DoesNotExist, "unknown command");
        ExpectEqual(CommandServer.Run("/item slot 1").Error, Error.DoesNotExist, "missing subcommand");
        ExpectEqual(CommandServer.Run("/item add \"torch").Error, Error.ParseError, "missing closing quote");
        ExpectEqual(CommandServer.Run("/item add").Error, Error.InvalidParameter, "missing required word");
        ExpectEqual(CommandServer.Run("/item add torch 1 2 3").Error, Error.InvalidParameter, "too many words");
        CommandResult result = CommandServer.Run("/item add torch many");
        ExpectEqual(result.Error, Error.InvalidData, "conversion error");
        ExpectEqual(result.Message, "ItemAmount expects int, got \"many\".", "the message names the column");
        ExpectEqual(CommandServer.Run("/emote fly").Error, Error.InvalidData, "an unknown enum name does not convert");
        ExpectEqual(CommandServer.Run("/god").Error, Error.Unauthorized, "Cheat is not enabled");
        ExpectEqual(CommandServer.Run("/broken").Error, Error.Unconfigured, "no callable under CallName");
        Expect(!CommandServer.Run("/god").Ok, "Ok is false on error");
    }

    private void TestKinds()
    {
        Expect(CommandServer.Run("/cheats enable").Ok, "Api runs from code");
        ExpectEqual(CommandServer.Run("/cheats enable", true).Error, Error.Unauthorized, "Api typed needs its bit");
        CommandServer.EnabledKinds = CommandServer.EnabledKinds | Command.CommandKind.Api | Command.CommandKind.Cheat;
        Expect(CommandServer.Run("/cheats enable", true).Ok, "Api typed with its bit");
        Expect(CommandServer.Run("/god").Ok, "Cheat with its bit");
        CommandServer.EnabledKinds = Command.CommandKind.Debug;
        ExpectEqual(CommandServer.Run("/reload").Error, Error.Unauthorized, "Gameplay disabled");
        ExpectEqual(CommandServer.Run("/dance").Error, Error.Unauthorized, "Chat disabled");
        CommandServer.EnabledKinds = (Command.CommandKind)DefaultKinds;
    }

    private void TestHelpAndCompletion()
    {
        string help = (string)CommandServer.Run("/help").Value;
        Expect(help.Contains("/item add <ItemName: String> [ItemAmount: int = 1] [TargetInventory: int]"), "/help lists the usage");
        Expect(!help.Contains("/secret"), "/help skips hidden commands");
        Expect(!help.Contains("/god"), "/help skips disabled kinds");
        Expect(((string)CommandServer.Run("/help item").Value).StartsWith("/item"), "/help item lists one domain");
        ExpectEqual(string.Join(",", CommandServer.Complete("/it")), "item", "completes the domain");
        ExpectEqual(string.Join(",", CommandServer.Complete("/item ")), "add,slot", "completes names");
        ExpectEqual(string.Join(",", CommandServer.Complete("/item slot ")), "clear,set", "completes subcommands");
        ExpectEqual(string.Join(",", CommandServer.Complete("/emote L")), "Laugh", "completes enum values");
        Expect(System.Array.IndexOf(CommandServer.Complete("/da"), "dance") >= 0, "completes short values");
        Expect(System.Array.IndexOf(CommandServer.Complete("/item add torch 2 {se"), "{self}") >= 0, "completes placeholders");
    }

    private void TestHistory()
    {
        CommandServer.ClearHistory();
        CommandServer.Run("/reload", true);
        CommandServer.Run("/reload");
        CommandServer.Run("/item", true);
        CommandServer.Run("/item", true);
        ExpectEqual(string.Join(",", CommandServer.History), "/reload,/item", "typed lines only, no repeats");
        CommandServer.HistorySize = 1;
        ExpectEqual(string.Join(",", CommandServer.History), "/item", "HistorySize drops old lines");
        CommandServer.HistorySize = 100;
        CommandServer.HistoryPath = HistoryPath;
        CommandServer.ClearHistory();
        CommandServer.Run("/reload", true);
        CommandServer.HistoryPath = "";
        CommandServer.HistoryPath = HistoryPath;
        ExpectEqual(string.Join(",", CommandServer.History), "/reload", "the history is loaded from HistoryPath");
        CommandServer.HistoryPath = "";
        DirAccess.RemoveAbsolute(HistoryPath);
    }

    private List<(string Text, CommandServer.OutputLevel Level)> LinesOfLastRun()
    {
        int start = _outputs.FindIndex(entry => entry.Level == CommandServer.OutputLevel.Command);
        return _outputs.GetRange(start, _outputs.Count - start);
    }

    private void TestOutputAdded()
    {
        _outputs.Clear();
        CommandServer.Run("/item add torch 2");
        var lines = LinesOfLastRun();
        ExpectEqual(lines.Count, 2, "the line and the result are reported");
        ExpectEqual(lines[0], ("/item add torch 2", CommandServer.OutputLevel.Command), "the line comes first");
        ExpectEqual(lines[1], ("3", CommandServer.OutputLevel.Info), "then the result");
        _outputs.Clear();
        CommandServer.Run("/unknown");
        lines = LinesOfLastRun();
        ExpectEqual(lines[1], ("Unknown command \"/unknown\".", CommandServer.OutputLevel.Error), "errors are reported");
    }

    private void TestIndexFollowsChanges()
    {
        Command reload = CommandServer.Resolve("/reload");
        reload.Domain = "refresh";
        Expect(CommandServer.Resolve("/reload") == null, "the old domain is gone after a change");
        Expect(CommandServer.Resolve("/refresh") == reload, "the new domain resolves");
        reload.Domain = "reload";
    }

    private void TestMeasure()
    {
        CommandServer.OutputAdded -= OnOutputAdded;
        ulong start = Time.GetTicksUsec();
        for (int i = 0; i < BenchCount; i++)
        {
            CommandServer.Run("/item add torch 20 {self}");
        }
        double runUs = (double)(Time.GetTicksUsec() - start) / BenchCount;
        GD.Print($"run /item add torch 20 {{self}}: expected < 20 us, measured {runUs:0.00} us");
        Expect(runUs < 20.0, "Run() below 20 us");
        CommandServer.OutputAdded += OnOutputAdded;
    }

    private readonly List<string> _plain = new();
    private readonly List<CommandResult> _executed = new();

    private void Press(Control line, Key keycode)
    {
        var inputEvent = new InputEventKey { Keycode = keycode, Pressed = true };
        line.GrabFocus();
        GetViewport().PushInput(inputEvent);
    }

    private void TestCommandLine()
    {
        var line = new CommandLine();
        AddChild(line);
        line.Executed += result => _executed.Add(result);
        line.TextSubmittedPlain += text => _plain.Add(text);
        ExpectEqual(line.CommandPrefix, "/", "CommandPrefix defaults to /");

        line.Submit("/item add torch 2");
        ExpectEqual(_executed.Count, 1, "a prefixed line runs and emits Executed");
        Expect(_executed[0].Ok, "the result is ok");
        line.Submit("hello there");
        ExpectEqual(_executed.Count, 1, "a chat line does not run");
        ExpectEqual(_plain.Count, 1, "a chat line emits TextSubmittedPlain");
        ExpectEqual(_plain[0], "hello there", "the chat text is passed");
        Expect(line.Submit("") == null, "an empty line does nothing");
        ExpectEqual(line.Text, "", "Submit clears the field");

        CommandServer.ClearHistory();
        line.Submit("/reload");
        line.Submit("/item sword");
        line.Text = "draft";
        Press(line, Key.Up);
        ExpectEqual(line.Text, "/item sword", "Up shows the newest history line");
        Press(line, Key.Up);
        ExpectEqual(line.Text, "/reload", "Up again shows the older line");
        Press(line, Key.Down);
        Press(line, Key.Down);
        ExpectEqual(line.Text, "draft", "Down past the newest line restores the draft");

        line.Text = "/it";
        Press(line, Key.Tab);
        ExpectEqual(line.Text, "/item ", "Tab completes a domain");
        line.Text = "/emote L";
        Press(line, Key.Tab);
        ExpectEqual(line.Text, "/emote Laugh ", "Tab completes an enum value");
        line.Text = "/item add torch 2 {se";
        Press(line, Key.Tab);
        ExpectEqual(line.Text, "/item add torch 2 {self} ", "Tab completes a placeholder");
        line.Text = "hello it";
        Press(line, Key.Tab);
        ExpectEqual(line.Text, "hello it", "Tab leaves chat text alone");

        line.CommandPrefix = "!";
        line.Submit("!reload");
        ExpectEqual(_executed.Count, 4, "a custom prefix runs commands");
        line.Free();
        _plain.Clear();
        _executed.Clear();
    }

    private void TestCommandConsole()
    {
        var console = new CommandConsole { Size = new Vector2(400, 300) };
        AddChild(console);
        Expect(!console.IsOpen(), "a console starts closed");
        console.Open();
        Expect(console.IsOpen(), "Open() opens it");
        Expect(console.Visible, "an open console is visible");
        console.Toggle();
        Expect(!console.IsOpen(), "Toggle() closes it");
        ExpectEqual(console.MaxLines, 500, "MaxLines default");
        Expect(console.TouchOpenEnabled, "TouchOpenEnabled default");
        Expect(console.Submit("/item add torch 2").Ok, "Submit() runs a command line");
        console.Free();
    }

    private readonly List<(string Name, Error Error)> _matched = new();

    private void OnCheatCodeMatched(CheatCode code, CommandResult result)
    {
        _matched.Add((code.Name, result.Error));
    }

    private static InputEventKey KeyEvent(Key keycode, bool pressed, bool ctrl)
    {
        var inputEvent = new InputEventKey();
        inputEvent.Keycode = keycode;
        inputEvent.Pressed = pressed;
        inputEvent.CtrlPressed = ctrl;
        return inputEvent;
    }

    // Synthetic input: a new event per call, delivered to the window right away.
    private static void Send(InputEvent inputEvent)
    {
        Input.ParseInputEvent(inputEvent);
        Input.FlushBufferedEvents();
    }

    private static void TypeText(string text, bool ctrl = false)
    {
        foreach (char character in text)
        {
            Key keycode = OS.FindKeycodeFromString(character.ToString());
            Send(KeyEvent(keycode, true, ctrl));
            Send(KeyEvent(keycode, false, ctrl));
        }
    }

    private static CheatCode MakeCheatCode(string codeName, string commandLine)
    {
        var code = new CheatCode();
        code.Name = codeName;
        code.FillKeysFromName();
        code.CommandLine = commandLine;
        return code;
    }

    private static CheatStep KeyStep(Key keycode)
    {
        var step = new CheatStep();
        var key = new InputEventKey();
        key.Keycode = keycode;
        step.Key = key;
        return step;
    }

    private static InputEventMouseButton MousePress()
    {
        var mouse = new InputEventMouseButton();
        mouse.ButtonIndex = MouseButton.Left;
        mouse.Pressed = true;
        return mouse;
    }

    private void TestCheatCodes()
    {
        GetViewport().GuiReleaseFocus();
        CommandServer.CheatCodeMatched += OnCheatCodeMatched;

        var defaults = new CheatCode();
        ExpectEqual(defaults.StepTime, 1.0, "StepTime defaults to 1 s");
        Expect(!defaults.Once, "Once defaults to false");
        Expect(defaults.Hold == null, "Hold defaults to null");
        ExpectEqual(defaults.Steps.Count, 0, "Steps default to empty");
        defaults.Name = "Ab1";
        defaults.FillKeysFromName();
        ExpectEqual(defaults.Steps.Count, 3, "FillKeysFromName makes one step per character");
        ExpectEqual(defaults.Steps[0].Key.Keycode, Key.A, "a lowercase letter becomes its key");
        ExpectEqual(defaults.Steps[2].Key.Keycode, Key.Key1, "a digit becomes its key");
        Expect(defaults.Steps[0].MatchesEvent(KeyEvent(Key.A, true, false)), "CheatStep.MatchesEvent compares the key");
        Expect(!defaults.Steps[0].MatchesEvent(KeyEvent(Key.A, true, true)), "CheatStep.MatchesEvent compares the modifiers");

        // The guide example: hold Ctrl and type the name; the API command runs even while Cheat is off.
        CheatCode triblade = MakeCheatCode("TRIBLADE", "/cheats enable");
        triblade.Hold = KeyStep(Key.Ctrl);
        CommandServer.AddCheatCode(triblade);
        Expect(CommandServer.GetCheatCodes().Contains(triblade), "GetCheatCodes lists an added code");
        _calls.Clear();
        TypeText("TRIBLADE");
        ExpectEqual(_matched.Count, 0, "without the hold key nothing matches");
        Send(KeyEvent(Key.Ctrl, true, true));
        TypeText("TRIBLADE", true);
        Send(KeyEvent(Key.Ctrl, false, false));
        ExpectEqual(_matched.Count, 1, "holding Ctrl and typing the name matches");
        ExpectEqual(_matched.Count > 0 ? _matched[0] : default, ("TRIBLADE", Error.Ok), "the signal reports the code and the result");
        ExpectEqual(_calls.Count, 1, "the command line ran once");
        _matched.Clear();
        Send(KeyEvent(Key.Ctrl, true, true));
        TypeText("TRI", true);
        Send(KeyEvent(Key.Ctrl, false, false));
        Send(KeyEvent(Key.Ctrl, true, true));
        TypeText("BLADE", true);
        Send(KeyEvent(Key.Ctrl, false, false));
        ExpectEqual(_matched.Count, 0, "releasing the hold key starts over");
        CommandServer.RemoveCheatCode(triblade);
        Expect(!CommandServer.GetCheatCodes().Contains(triblade), "RemoveCheatCode removes it");

        // Kinds: a Cheat command line needs its bit.
        CheatCode god = MakeCheatCode("IDDQD", "/god");
        CommandServer.AddCheatCode(god);
        TypeText("IDDQD");
        ExpectEqual(_matched.Count > 0 ? _matched[0] : default, ("IDDQD", Error.Unauthorized), "a Cheat command is refused while Cheat is off");
        CommandServer.EnabledKinds |= Command.CommandKind.Cheat;
        _matched.Clear();
        TypeText("IDDQD");
        ExpectEqual(_matched.Count > 0 ? _matched[0] : default, ("IDDQD", Error.Ok), "a Cheat command runs with its bit");
        _matched.Clear();
        TypeText("IDXDQD");
        ExpectEqual(_matched.Count, 0, "a wrong key starts over");
        TypeText("IIDDQD");
        ExpectEqual(_matched.Count, 1, "a wrong key that is the first step starts again");
        _matched.Clear();

        // StepTime: a longer pause starts over.
        god.StepTime = 0.05;
        TypeText("IDD");
        // Real time: the game clock of a headless run is not the wall clock the matcher uses.
        OS.DelayMsec(120);
        TypeText("QD");
        ExpectEqual(_matched.Count, 0, "a pause longer than StepTime starts over");
        _matched.Clear();
        god.StepTime = 1.0;

        // Focus: a focused LineEdit keeps its keys.
        var field = new LineEdit();
        AddChild(field);
        field.GrabFocus();
        TypeText("IDDQD");
        ExpectEqual(_matched.Count, 0, "a focused LineEdit skips cheat codes");
        field.ReleaseFocus();
        TypeText("IDDQD");
        ExpectEqual(_matched.Count, 1, "without focus the code matches again");
        field.Free();
        _matched.Clear();

        // An open console skips cheat codes too.
        var console = new CommandConsole();
        AddChild(console);
        console.Open();
        GetViewport().GuiReleaseFocus();
        TypeText("IDDQD");
        ExpectEqual(_matched.Count, 0, "an open CommandConsole skips cheat codes");
        console.Free();
        CommandServer.RemoveCheatCode(god);

        // Once, and the kinds of one step as alternatives.
        var pad = new CheatCode();
        pad.Name = "pad";
        pad.Once = true;
        pad.CommandLine = "/reload";
        CheatStep up = KeyStep(Key.Up);
        var padUp = new InputEventJoypadButton();
        padUp.ButtonIndex = JoyButton.DpadUp;
        up.JoypadButton = padUp;
        var fire = new CheatStep();
        var click = new InputEventMouseButton();
        click.ButtonIndex = MouseButton.Left;
        fire.MouseButton = click;
        pad.Steps = new Array<CheatStep> { up, up, fire };
        CommandServer.AddCheatCode(pad);
        Send(KeyEvent(Key.Up, true, false));
        Send(KeyEvent(Key.Up, false, false));
        var button = new InputEventJoypadButton();
        button.ButtonIndex = JoyButton.DpadUp;
        button.Pressed = true;
        Send(button);
        Send(MousePress());
        ExpectEqual(_matched.Count > 0 ? _matched[0] : default, ("pad", Error.Ok), "keyboard, gamepad and mouse mix in one run");
        Send(KeyEvent(Key.Up, true, false));
        Send(KeyEvent(Key.Up, true, false));
        Send(MousePress());
        ExpectEqual(_matched.Count, 1, "a once code matches only once");
        CommandServer.RemoveCheatCode(pad);
        _matched.Clear();

        MeasureCheatInput();
        CommandServer.CheatCodeMatched -= OnCheatCodeMatched;
        CommandServer.EnabledKinds = (Command.CommandKind)DefaultKinds;
    }

    // The cost of the matcher: the same events with 0 and 50 codes, the difference is the cheat code part.
    private void MeasureCheatInput()
    {
        var codes = new List<CheatCode>();
        var unusedUs = new List<double>();
        var advancingUs = new List<double>();
        foreach (int count in new[] { 0, 50 })
        {
            for (int i = 0; i < count; i++)
            {
                CheatCode code = MakeCheatCode("ABCD", "");
                code.Name = $"bench{i}";
                codes.Add(code);
                CommandServer.AddCheatCode(code);
            }
            unusedUs.Add(TimeKey(Key.F12));
            advancingUs.Add(TimeKey(Key.A));
        }
        foreach (CheatCode code in codes)
        {
            CommandServer.RemoveCheatCode(code);
        }
        GD.Print($"cheat input, event no code uses: 0 codes {unusedUs[0]:F2} us, 50 codes {unusedUs[1]:F2} us (expected < +0.1 us)");
        GD.Print($"cheat input, event that advances 50 codes: {advancingUs[1]:F2} us, without codes {advancingUs[0]:F2} us (expected < +1 us)");
        Expect(unusedUs[1] - unusedUs[0] < 1.0, "an unused event costs less than 1 us more with 50 codes");
    }

    private static double TimeKey(Key keycode)
    {
        var events = new List<InputEventKey>();
        for (int i = 0; i < BenchCount; i++)
        {
            events.Add(KeyEvent(keycode, true, false));
        }
        ulong start = Time.GetTicksUsec();
        foreach (InputEventKey inputEvent in events)
        {
            Input.ParseInputEvent(inputEvent);
            Input.FlushBufferedEvents();
        }
        return (double)(Time.GetTicksUsec() - start) / BenchCount;
    }
}
