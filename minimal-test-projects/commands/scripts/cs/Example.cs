using Godot;

namespace TruelyInteractive.CommandsGuide;

/// <summary>
/// Minimal example of the command server: the snippets of the wiki guide, in order. Same as scripts/gd/Example.gd.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Commands
/// </summary>
public partial class Example : Node
{
    private const int PlayerId = 17;

    public override void _Ready()
    {
        var commands = GD.Load<Commands>("res://commands/resources/example_commands.tres");
        CallableServer.RegisterCallable("commands_example/reload", new Callable(this, MethodName.Reload));
        CallableServer.RegisterCallable("commands_example/emote", new Callable(this, MethodName.Emote));
        CallableServer.RegisterCallable("commands_example/item_add", new Callable(this, MethodName.AddItem));
        CallableServer.RegisterCallable("commands_example/item_slot_set", new Callable(this, MethodName.SetSlot));
        TextInsertionServer.RegisterProvider("self", new Callable(this, MethodName.GetPlayerId));
        CommandServer.AddCommands(commands);

        CommandResult result = CommandServer.Run("/reload");
        GD.Print("/reload: ", result.Value);
        result = CommandServer.Run("/emote dance");
        GD.Print("/emote dance: ", result.Value);
        result = CommandServer.Run("/dance");
        GD.Print("/dance: ", result.Value);
        result = CommandServer.Run("/item add torch 20 {self}");
        GD.Print("/item add: ", result.Value);
        result = CommandServer.Run("/item slot set 1 torch 20 {self}");
        GD.Print("/item slot set: ", result.Value);
        result = CommandServer.Run("/item add torch 500");
        GD.Print("failed: ", result.Error, ", ", result.Message);
        GD.Print("usage: ", CommandServer.Resolve("/item add").GetUsage());
        GD.Print("completion of '/item ': ", string.Join(", ", CommandServer.Complete("/item ")));
        GD.Print("help:\n", CommandServer.Run("/help item").Value);

        var line = new CommandLine();
        line.Executed += commandResult => GD.Print("line ran: ", commandResult.Value);
        line.TextSubmittedPlain += text => GD.Print("chat: ", text);
        AddChild(line);
        line.Submit("/item add torch 20 {self}");
        line.Submit("hello everyone");

        var console = new CommandConsole();
        console.OpenAction = "ui_text_completion_query";
        console.TouchOpenEnabled = true;
        AddChild(console);
        console.Open();
        console.Submit("/help item");
        GD.Print("console open: ", console.IsOpen());
        console.Close();

        var cheatsEnable = new Command();
        cheatsEnable.Domain = "cheats";
        cheatsEnable.Subcommand = "enable";
        cheatsEnable.Kind = Command.CommandKind.Api;
        cheatsEnable.CallName = "commands_example/cheats_enable";
        var cheatCommands = new Commands();
        cheatCommands.Entries = new Godot.Collections.Array<Command> { cheatsEnable };
        CallableServer.RegisterCallable("commands_example/cheats_enable", new Callable(this, MethodName.EnableCheats));
        CommandServer.AddCommands(cheatCommands);

        var code = new CheatCode();
        code.Name = "TRIBLADE2002";
        code.FillKeysFromName();
        var hold = new CheatStep();
        var ctrl = new InputEventKey();
        ctrl.Keycode = Key.Ctrl;
        hold.Key = ctrl;
        code.Hold = hold;
        code.CommandLine = "/cheats enable";
        CommandServer.CheatCodeMatched += OnCheatCodeMatched;
        CommandServer.AddCheatCode(code);
        TypeWhileHoldingCtrl(code.Name);
        GD.Print("cheats enabled: ", (CommandServer.EnabledKinds & Command.CommandKind.Cheat) != 0);
        CommandServer.CheatCodeMatched -= OnCheatCodeMatched;
        CommandServer.RemoveCheatCode(code);
        CommandServer.RemoveCommands(cheatCommands);

        CommandServer.RemoveCommands(commands);
        TextInsertionServer.UnregisterProvider("self");
        CallableServer.UnregisterAll(this);
        GetTree().Quit();
    }

    private int GetPlayerId()
    {
        return PlayerId;
    }

    private string Reload(Godot.Collections.Dictionary args)
    {
        return "renderer reloaded";
    }

    private string Emote(Godot.Collections.Dictionary args)
    {
        return $"you {new[] { "dance", "laugh", "wave" }[(int)args["Emote"]]}";
    }

    private string AddItem(Godot.Collections.Dictionary args)
    {
        return $"{(int)args["ItemAmount"]} x {(string)args["ItemName"]} into inventory {(int)args["TargetInventory"]}";
    }

    private string SetSlot(Godot.Collections.Dictionary args)
    {
        return $"slot {(int)args["Slot"]}: {(int)args["ItemAmount"]} x {(string)args["ItemName"]} of inventory {(int)args["TargetInventory"]}";
    }

    private string EnableCheats(Godot.Collections.Dictionary args)
    {
        CommandServer.EnabledKinds |= Command.CommandKind.Cheat;
        return "cheats enabled";
    }

    private void OnCheatCodeMatched(CheatCode code, CommandResult result)
    {
        GD.Print("cheat code ", code.Name, ": ", result.Value);
    }

    // Plays the player: hold Ctrl and type the text, one new event per press.
    private void TypeWhileHoldingCtrl(string text)
    {
        GetViewport().GuiReleaseFocus();
        Input.ParseInputEvent(KeyEvent(Key.Ctrl, true));
        foreach (char character in text)
        {
            Input.ParseInputEvent(KeyEvent(OS.FindKeycodeFromString(character.ToString()), true));
            Input.FlushBufferedEvents();
            Input.ParseInputEvent(KeyEvent(OS.FindKeycodeFromString(character.ToString()), false));
            Input.FlushBufferedEvents();
        }
        Input.ParseInputEvent(KeyEvent(Key.Ctrl, false));
        Input.FlushBufferedEvents();
    }

    private static InputEventKey KeyEvent(Key keycode, bool pressed)
    {
        var inputEvent = new InputEventKey();
        inputEvent.Keycode = keycode;
        inputEvent.Pressed = pressed;
        inputEvent.CtrlPressed = pressed || keycode != Key.Ctrl;
        return inputEvent;
    }
}
