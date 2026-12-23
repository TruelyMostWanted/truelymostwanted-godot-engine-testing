using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.BitFlags;

/// <summary>Checks of BitmaskEdit, one group per requirement of #1068 with the proof "project". Same tests as scripts/gd/Test.gd.
/// Each "ERROR" in the console belongs to a line "expected error": the last check counts them.</summary>
public partial class Test : FeatureTest
{
    private const string ScenePath = "user://bit_flags.tscn";

    private readonly ErrorCounter _errors = new ErrorCounter();
    private int _expectedErrors;

    public partial class ErrorCounter : Logger
    {
        private int _count;

        public int Count => _count;

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            if (errorType != (int)ErrorType.Warning)
            {
                System.Threading.Interlocked.Increment(ref _count);
            }
        }
    }

    protected override async Task RunTests()
    {
        OS.AddLogger(_errors);
        TestBits();
        TestNames();
        TestUnits();
        await TestPlayer();
        TestHiddenBits();
        TestWrongInput();
        TestSave();
        TestApi();
        ExpectEqual(_errors.Count, _expectedErrors, "no other error in the console");
        OS.RemoveLogger(_errors);
    }

    private void ExpectError(System.Action action, string message)
    {
        GD.Print("  expected error: ", message);
        int before = _errors.Count;
        action();
        ExpectEqual(_errors.Count, before + 1, $"{message}: one error in the console");
        _expectedErrors++;
    }

    private static void SendKey(Key key)
    {
        foreach (bool pressed in new[] { true, false })
        {
            var input = new InputEventKey();
            input.Keycode = key;
            input.Pressed = pressed;
            Input.ParseInputEvent(@event: input);
            Input.FlushBufferedEvents();
        }
    }

    private void TestBits()
    {
        var edit = new BitmaskEdit();
        foreach (int count in new[] { 8, 32, 64, 128 })
        {
            edit.BitCount = count;
            ExpectEqual(edit.BitCount, count, $"REQ-1: {count} bits");
        }

        int right = 0;
        for (int number = 1; number <= 128; number++)
        {
            edit.SetBitValue(bitNumber: number, value: true);
            long bit = 1L << ((number - 1) % 64);
            (long, long) expected = number <= 64 ? (bit, 0L) : (0L, bit);
            if (edit.GetBitValue(bitNumber: number) && (edit.Value, edit.HighValue) == expected)
            {
                right++;
            }
            edit.SetBitValue(bitNumber: number, value: false);
        }
        ExpectEqual(right, 128, "REQ-1, REQ-13: each bit on its own, by the number of its cell");
        ExpectEqual((edit.Value, edit.HighValue), (0L, 0L), "REQ-13: each bit is off again");

        edit.Value = 5;
        Expect(edit.GetBitValue(bitNumber: 1) && !edit.GetBitValue(bitNumber: 2) && edit.GetBitValue(bitNumber: 3), "REQ-13: 5 is Walkers and Swimmers");
        edit.SetBitValue(bitNumber: 4, value: true);
        ExpectEqual(edit.Value, 13L, "REQ-13: Bosses on");
        edit.SetBitValue(bitNumber: 64, value: true);
        Expect(edit.Value < 0 && edit.GetBitValue(bitNumber: 1), "REQ-13: bit 64 makes the number negative, the bits are right");
        edit.Free();
    }

    private void TestNames()
    {
        var edit = new BitmaskEdit();
        ExpectEqual(edit.GetBitName(bitNumber: 1), "", "REQ-2: no names from the start");
        edit.NamesSetting = "game/targets";
        ExpectEqual((edit.GetBitName(bitNumber: 1), edit.GetBitName(bitNumber: 4), edit.GetBitName(bitNumber: 5)), ("Walkers", "Bosses", ""), "REQ-2: names from an own list");
        edit.NamesSetting = "layer_names/2d_physics";
        ExpectEqual((edit.GetBitName(bitNumber: 1), edit.GetBitName(bitNumber: 2), edit.GetBitName(bitNumber: 3)), ("Walls", "", "Water"), "REQ-2: names of the layers");
        edit.BitCount = 64;
        edit.NamesSetting = "layer_names/node_tags";
        ExpectEqual((edit.GetBitName(bitNumber: 1), edit.GetBitName(bitNumber: 2), edit.GetBitName(bitNumber: 64)), ("Boss", "", "Burning"), "REQ-2: names of the node tags");
        string[] suggested = System.Array.Empty<string>();
        foreach (Godot.Collections.Dictionary property in edit.GetPropertyList())
        {
            if (property["name"].AsString() == "names_setting")
            {
                suggested = property["hint_string"].AsString().Split(',');
            }
        }
        ExpectEqual(suggested.Length, 8, "REQ-2: the inspector suggests eight groups");
        Expect(System.Array.IndexOf(suggested, "layer_names/node_tags") >= 0, "REQ-2: the node tags are one of them");
        edit.NamesSetting = "game/target";
        ExpectEqual(edit.GetBitName(bitNumber: 1), "", "REQ-2: a wrong path gives no names and no error");

        edit.NamesSetting = "game/targets";
        edit.BitNames = new[] { "Ground", "", "Water" };
        ExpectEqual((edit.GetBitName(bitNumber: 1), edit.GetBitName(bitNumber: 2), edit.GetBitName(bitNumber: 3), edit.GetBitName(bitNumber: 4)), ("Ground", "Flyers", "Water", "Bosses"), "REQ-3: the names of the script win, bit by bit");
        edit.BitNames = System.Array.Empty<string>();
        ExpectEqual(edit.GetBitName(bitNumber: 1), "Walkers", "REQ-3: without them, the project settings are back");
        edit.Free();
    }

    private void TestUnits()
    {
        var edit = new BitmaskEdit();
        edit.HighValue = 1;
        edit.ShowValues(values: new long[] { 5, 4, 4 });
        Expect(edit.IsBitMixed(bitNumber: 1) && !edit.GetBitValue(bitNumber: 1), "REQ-11: Walkers is mixed and counts as off");
        Expect(edit.GetBitValue(bitNumber: 3) && !edit.IsBitMixed(bitNumber: 3), "REQ-11: Swimmers is on in all");
        Expect(!edit.GetBitValue(bitNumber: 2) && !edit.IsBitMixed(bitNumber: 2), "REQ-11: Flyers is off in all");
        ExpectEqual((edit.Value, edit.HighValue), (4L, 1L), "REQ-11: the number has only the bits that are on in all");
        edit.SetBitMixed(bitNumber: 2, mixed: true);
        edit.SetBitValue(bitNumber: 1, value: true);
        Expect(edit.GetBitValue(bitNumber: 1) && !edit.IsBitMixed(bitNumber: 1) && edit.IsBitMixed(bitNumber: 2), "REQ-11: one bit on, the other stays mixed");
        edit.SetBitMixed(bitNumber: 2, mixed: false);
        Expect(!edit.IsBitMixed(bitNumber: 2) && !edit.GetBitValue(bitNumber: 2), "REQ-11: without the mixed state, the bit is off");
        edit.SetBitMixed(bitNumber: 3, mixed: true);
        edit.Value = 8;
        Expect(!edit.IsBitMixed(bitNumber: 3), "REQ-11: a new number ends the mixed state");
        edit.ShowValues(values: System.Array.Empty<long>());
        ExpectEqual(edit.Value, 0L, "REQ-11: no units, all bits off");
        edit.Free();
    }

    private async Task TestPlayer()
    {
        var edit = new BitmaskEdit();
        edit.BitCount = 4;
        edit.Columns = 4;
        AddChild(node: edit);
        var heard = new List<string>();
        edit.BitToggled += (bitNumber, toggledOn) => heard.Add($"bit {bitNumber} {(toggledOn ? "on" : "off")}, value {edit.Value}");
        edit.ValueChanged += (value) => heard.Add($"value {value}");

        edit.Value = 1;
        edit.HighValue = 1;
        edit.SetBitValue(bitNumber: 2, value: true);
        edit.SetBitMixed(bitNumber: 3, mixed: true);
        edit.ShowValues(values: new long[] { 4 });
        ExpectEqual(string.Join("; ", heard), "", "REQ-12: a change by a script is silent");

        edit.GrabFocus();
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        SendKey(Key.Enter);
        ExpectEqual(string.Join("; ", heard), "bit 1 on, value 5; value 5", "REQ-12: the game hears the bit, then the number");
        heard.Clear();
        SendKey(Key.Right);
        SendKey(Key.Right);
        SendKey(Key.Space);
        ExpectEqual(string.Join("; ", heard), "bit 3 off, value 1; value 1", "REQ-12: the third cell is bit 3");
        heard.Clear();

        edit.ShowValues(values: new long[] { 5, 1, 11 });
        SendKey(Key.Enter);
        ExpectEqual(string.Join("; ", heard), "bit 3 on, value 5; value 5", "REQ-11: a mixed bit turns on");
        Expect(edit.IsBitMixed(bitNumber: 2) && edit.IsBitMixed(bitNumber: 4), "REQ-11: the others stay mixed");
        heard.Clear();

        edit.Editable = false;
        SendKey(Key.Enter);
        ExpectEqual(string.Join("; ", heard), "", "REQ-12: a read-only control sends nothing");
        edit.Free();
    }

    private void TestHiddenBits()
    {
        var edit = new BitmaskEdit();
        edit.Value = -1;
        edit.HighValue = -1;
        edit.NamesSetting = "game/targets";
        edit.UnnamedBitsVisible = false;
        edit.BitCount = 4;
        ExpectEqual((edit.Value, edit.HighValue), (-1L, -1L), "REQ-14: hidden bits keep their state");
        edit.SetBitValue(bitNumber: 1, value: false);
        ExpectEqual((edit.Value, edit.HighValue), (-2L, -1L), "REQ-14: only the shown bit changed");
        edit.BitCount = 128;
        Expect(edit.GetBitValue(bitNumber: 5) && edit.GetBitValue(bitNumber: 128), "REQ-14: they are on when they are shown again");
        edit.Free();
    }

    private void TestWrongInput()
    {
        var edit = new BitmaskEdit();
        edit.Value = 5;
        ExpectError(() => Expect(!edit.GetBitValue(bitNumber: 0), "REQ-15: bit 0 is off"), "REQ-15: read bit 0");
        ExpectError(() => edit.SetBitValue(bitNumber: 33, value: true), "REQ-15: set bit 33 of 32");
        ExpectError(() => ExpectEqual(edit.GetBitName(bitNumber: 33), "", "REQ-15: bit 33 has no name"), "REQ-15: name of bit 33 of 32");
        ExpectError(() => edit.SetBitMixed(bitNumber: 0, mixed: true), "REQ-15: mix bit 0");
        ExpectError(() => Expect(!edit.IsBitMixed(bitNumber: 33), "REQ-15: bit 33 is not mixed"), "REQ-15: is bit 33 of 32 mixed");
        ExpectError(() => edit.BitCount = 0, "REQ-15: 0 bits");
        ExpectError(() => edit.BitCount = 129, "REQ-15: 129 bits");
        ExpectError(() => edit.Columns = 0, "REQ-15: 0 columns");
        ExpectEqual((edit.Value, edit.HighValue, edit.BitCount, edit.Columns), (5L, 0L, 32, 8), "REQ-15: nothing changed");
        edit.Free();
    }

    private void TestSave()
    {
        var edit = new BitmaskEdit();
        edit.BitCount = 128;
        edit.NamesSetting = "game/targets";
        edit.Value = long.MinValue + (1L << 53) + 1;
        edit.HighValue = long.MinValue + (1L << 62) + 5;
        edit.SetBitMixed(bitNumber: 2, mixed: true);
        var scene = new PackedScene();
        scene.Pack(path: edit);
        ExpectEqual(ResourceSaver.Save(resource: scene, path: ScenePath), Error.Ok, "REQ-21: save the scene");
        var loaded = ResourceLoader.Load<PackedScene>(path: ScenePath, cacheMode: ResourceLoader.CacheMode.Ignore).Instantiate<BitmaskEdit>();
        ExpectEqual((loaded.Value, loaded.HighValue), (edit.Value, edit.HighValue), "REQ-21: all 128 bits are the same after loading");
        ExpectEqual((loaded.BitCount, loaded.NamesSetting), (128, "game/targets"), "REQ-21: the settings too");
        Expect(!loaded.IsBitMixed(bitNumber: 2), "REQ-21: the mixed state is not saved");
        Expect(!FileAccess.GetFileAsString(path: ScenePath).Contains("Walkers"), "REQ-21: the file has the path of the names, not the names");
        loaded.Free();
        edit.Free();
        DirAccess.RemoveAbsolute(path: ScenePath);
    }

    /// <summary>REQ-23: every public name, the same in GDScript. REQ-24: the same checks on every export.</summary>
    private void TestApi()
    {
        var edit = new BitmaskEdit();
        ExpectEqual((edit.Value, edit.HighValue, edit.BitCount, edit.Columns), (0L, 0L, 32, 8), "REQ-23: the numbers from the start");
        ExpectEqual((edit.NamesSetting, edit.BitNames.Length), ("", 0), "REQ-23: the names from the start");
        ExpectEqual((edit.NamesVisible, edit.UnnamedBitsVisible, edit.Editable), (false, true, true), "REQ-23: the switches from the start");
        AddChild(node: edit);
        float numbersWidth = edit.GetCombinedMinimumSize().X;
        edit.NamesSetting = "game/targets";
        edit.NamesVisible = true;
        edit.UnnamedBitsVisible = false;
        edit.Columns = 2;
        Expect(edit.GetCombinedMinimumSize().X != numbersWidth, "REQ-23: names have another width than numbers");
        float height = edit.GetCombinedMinimumSize().Y;
        edit.AddThemeConstantOverride(name: "cell_height", constant: 44);
        Expect(edit.GetCombinedMinimumSize().Y > height, "REQ-23: the theme constant cell_height makes the cells higher");
        edit.Free();
    }
}
