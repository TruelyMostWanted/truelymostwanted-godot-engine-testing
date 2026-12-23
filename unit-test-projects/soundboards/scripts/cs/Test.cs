using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.Soundboards;

/// <summary>
/// Full API test of Soundboards: Pad, PadConfig, AudioStreamPad and SoundBank. Same tests as scripts/gd/Test.gd.
/// MIDI comes as an InputEventMidi, so no device is needed. The drawn colors are in the unit tests of the engine.
/// TestWrongNames() prints two expected errors, TestWrongValues() six.
/// </summary>
public partial class Test : FeatureTest
{
    private SoundBank _bank;
    private readonly List<string> _pressedPads = new();

    /// <summary>Collects the messages of the errors and warnings, from any thread.</summary>
    private partial class ErrorCatcher : Logger
    {
        public List<string> Messages { get; } = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (Messages)
            {
                Messages.Add(string.IsNullOrEmpty(rationale) ? code : rationale); // An error without a condition has its text in `code`.
            }
        }
    }

    /// <summary>The own pad of the guide, step 9, with a number in place of the light.</summary>
    private partial class LightPad : Pad
    {
        public float Energy { get; private set; }

        public override void _Pressed()
        {
            Energy = GetPressVelocity();
        }
    }

    protected override async Task RunTests()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _bank = MakeBank();
        TestDefaults();
        TestFinger();
        TestShortcut();
        TestMidi();
        TestVelocity();
        TestHiddenAndDisabled();
        TestOwnPad();
        TestSoundBank();
        TestSoundsOfAPad();
        TestPolyphony();
        await TestToggle();
        TestGroup();
        TestStop();
        TestWrongNames();
        TestWrongValues();
        TestWithoutAPad();
        TestConfig();
        TestSharedConfig();
        TestWithoutConfig();
        TestTranslation();
        TestLook();
        TestLookOfOneState();
    }

    private static AudioStreamWav MakeSound(double seconds)
    {
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = 44100,
            Data = new byte[(int)(seconds * 44100.0) * 2],
        };
    }

    /// <summary>The names kick, snare and rain with 10 seconds of silence, click with a short sound, crash without a sound.</summary>
    private static SoundBank MakeBank()
    {
        var sounds = new Godot.Collections.Dictionary<StringName, AudioStream>
        {
            ["kick"] = MakeSound(10.0),
            ["snare"] = MakeSound(10.0),
            ["rain"] = MakeSound(10.0),
            ["click"] = MakeSound(0.1),
            ["crash"] = null,
        };
        return new SoundBank { Sounds = sounds };
    }

    /// <summary>Adds the pad at x, 100 x 100 pixels, and writes down its presses.</summary>
    private void AddPad(Pad pad, string padName, float x = 0.0f)
    {
        pad.Name = padName;
        pad.Position = new Vector2(x, 0.0f);
        pad.Size = new Vector2(100.0f, 100.0f);
        pad.Pressed += () => _pressedPads.Add(padName);
        AddChild(pad);
    }

    private AudioStreamPad AddSoundPad(string[] names, float x = 0.0f)
    {
        var pad = new AudioStreamPad { SoundBank = _bank, SoundNames = names };
        AddPad(pad, $"Pad{(int)x}", x);
        return pad;
    }

    /// <summary>The names of the pads that were pressed since the last call, sorted.</summary>
    private string TakePressed()
    {
        string taken = string.Join(", ", _pressedPads.OrderBy(name => name, StringComparer.Ordinal));
        _pressedPads.Clear();
        return taken;
    }

    private void SendMidi(int pitch, int velocity = 127, int channel = 0, MidiMessage message = MidiMessage.NoteOn)
    {
        GetViewport().PushInput(new InputEventMidi { Message = message, Pitch = pitch, Velocity = velocity, Channel = channel });
    }

    private void SendKey(Key key, bool pressed = true, bool echo = false)
    {
        GetViewport().PushInput(new InputEventKey { PhysicalKeycode = key, Pressed = pressed, Echo = echo });
    }

    private void SendTouch(bool pressed)
    {
        GetViewport().PushInput(new InputEventScreenTouch { Position = new Vector2(50.0f, 50.0f), Pressed = pressed });
    }

    private static Shortcut MakeShortcut(Key key)
    {
        return new Shortcut { Events = [new InputEventKey { PhysicalKeycode = key }] };
    }

    private static StyleBoxFlat MakeBox(float margin)
    {
        var box = new StyleBoxFlat();
        box.SetContentMarginAll(margin);
        return box;
    }

    /// <summary>The volumes of the players below the pad that play, in whole dB, the quietest first.</summary>
    private static string PlayingVolumes(AudioStreamPad pad)
    {
        IEnumerable<int> volumes = pad.GetChildren(true).OfType<AudioStreamPlayer>().Where(player => player.Playing).Select(player => Mathf.RoundToInt(player.VolumeDb));
        return string.Join(", ", volumes.Order());
    }

    /// <summary>The size that a pad needs for this text: tells which text another pad shows.</summary>
    private Vector2 SizeOf(string text)
    {
        var pad = new Pad { AutoTranslateMode = AutoTranslateModeEnum.Disabled, Text = text };
        AddChild(pad);
        Vector2 needed = pad.GetMinimumSize();
        pad.Free();
        return needed;
    }

    private void TestDefaults()
    {
        var pad = new Pad();
        Expect((object)pad is Button, "a pad is a button");
        ExpectEqual(pad.ActionMode, BaseButton.ActionModeEnum.Press, "action_mode defaults to press");
        ExpectEqual(pad.Color, new Color(0.45f, 0.45f, 0.5f, 1.0f), "color defaults to gray");
        ExpectEqual(pad.MidiNote, Pad.MidiNoteNone, "midi_note defaults to none");
        ExpectEqual(pad.MidiChannel, Pad.MidiChannelAny, "midi_channel defaults to any");
        ExpectEqual(Pad.MidiNoteNone, -1L, "MIDI_NOTE_NONE");
        ExpectEqual(Pad.MidiChannelAny, -1L, "MIDI_CHANNEL_ANY");
        ExpectEqual(pad.PadConfig, null, "pad_config defaults to null");
        ExpectEqual(pad.GetPressVelocity(), 1.0f, "the strength is 1.0 before the first press");
        pad.Free();

        var config = new PadConfig();
        ExpectEqual(config.Text, "", "PadConfig.text defaults to empty");
        ExpectEqual(config.Icon, null, "PadConfig.icon defaults to null");
        ExpectEqual(config.Shortcut, null, "PadConfig.shortcut defaults to null");
        ExpectEqual(config.Color, new Color(0.0f, 0.0f, 0.0f, 0.0f), "PadConfig.color defaults to not set");
        ExpectEqual(config.MidiNote, -1, "PadConfig.midi_note defaults to not set");
        ExpectEqual(config.MidiChannel, -1, "PadConfig.midi_channel defaults to not set");

        var soundPad = new AudioStreamPad();
        Expect((object)soundPad is Pad, "an AudioStreamPad is a pad");
        ExpectEqual(soundPad.SoundBank, null, "sound_bank defaults to null");
        ExpectEqual(soundPad.SoundNames.Length, 0, "sound_names defaults to empty");
        ExpectEqual(soundPad.Bus.ToString(), "Master", "bus defaults to Master");
        ExpectEqual(soundPad.VolumeDb, 0.0f, "volume_db defaults to 0");
        ExpectEqual(soundPad.MaxPolyphony, 4, "max_polyphony defaults to 4");
        Expect(soundPad.VelocitySensitive, "velocity_sensitive is on by default");
        soundPad.Free();
        ExpectEqual(new SoundBank().Sounds.Count, 0, "sounds defaults to empty");
    }

    // REQ-1: a pad reacts on press, not on release.
    private void TestFinger()
    {
        var pad = new Pad();
        AddPad(pad, "Kick");
        SendTouch(true);
        ExpectEqual(TakePressed(), "Kick", "a finger presses the pad at once");
        SendTouch(false);
        ExpectEqual(TakePressed(), "", "letting go does nothing");
        pad.Free();
    }

    // REQ-3: a held key plays once.
    private void TestShortcut()
    {
        var pad = new Pad();
        AddPad(pad, "Kick");
        pad.Shortcut = MakeShortcut(Key.K);
        SendKey(Key.K);
        SendKey(Key.K, echo: true);
        SendKey(Key.K, pressed: false);
        ExpectEqual(TakePressed(), "Kick", "a held key presses once");

        var button = new InputEventJoypadButton { ButtonIndex = JoyButton.X, Pressed = true };
        pad.Shortcut.Events = [button];
        GetViewport().PushInput(button);
        ExpectEqual(TakePressed(), "Kick", "a gamepad button presses the pad");
        pad.Free();
    }

    // REQ-4
    private void TestMidi()
    {
        var any = new Pad();
        AddPad(any, "Any");
        any.MidiNote = 36;
        var tenth = new Pad();
        AddPad(tenth, "Tenth", 200.0f);
        tenth.MidiNote = 36;
        tenth.MidiChannel = 9;
        SendMidi(36, 100, 9);
        ExpectEqual(TakePressed(), "Any, Tenth", "a note presses every pad that has it");
        SendMidi(36, 100, 0);
        ExpectEqual(TakePressed(), "Any", "a pad with a channel ignores the others");
        SendMidi(37);
        SendMidi(36, 100, 0, MidiMessage.NoteOff);
        ExpectEqual(TakePressed(), "", "another note and the end of a note press nothing");
        any.Free();
        tenth.Free();
    }

    // REQ-6
    private void TestVelocity()
    {
        var pad = new Pad();
        AddPad(pad, "Kick");
        pad.MidiNote = 36;
        pad.Shortcut = MakeShortcut(Key.K);
        SendMidi(36, 64);
        Expect(Mathf.IsEqualApprox(pad.GetPressVelocity(), 64.0f / 127.0f), "a MIDI hit has its strength");
        SendKey(Key.K);
        ExpectEqual(pad.GetPressVelocity(), 1.0f, "a key has full strength");
        SendMidi(36, 64);
        SendTouch(true);
        SendTouch(false);
        ExpectEqual(pad.GetPressVelocity(), 1.0f, "a finger has full strength");
        SendMidi(36, 64);
        pad.Press();
        ExpectEqual(pad.GetPressVelocity(), 1.0f, "press() has full strength");
        TakePressed();
        pad.Free();
    }

    // REQ-7: two pages of pads share their keys and notes.
    private void TestHiddenAndDisabled()
    {
        var first = new Pad();
        AddPad(first, "First");
        var second = new Pad();
        AddPad(second, "Second");
        foreach (Pad pad in new[] { first, second })
        {
            pad.MidiNote = 36;
            pad.Shortcut = MakeShortcut(Key.K);
        }
        first.Hide();
        SendMidi(36);
        SendKey(Key.K);
        ExpectEqual(TakePressed(), "Second, Second", "a hidden pad does not react");
        first.Show();
        second.Disabled = true;
        SendMidi(36);
        SendKey(Key.K);
        second.Press();
        ExpectEqual(TakePressed(), "First, First", "a disabled pad does not react");
        first.Free();
        second.Free();
    }

    // REQ-10, REQ-32
    private void TestOwnPad()
    {
        var pad = new LightPad();
        AddPad(pad, "Light");
        pad.PadConfig = new PadConfig { MidiNote = 39 };
        SendMidi(39, 64);
        Expect(Mathf.IsEqualApprox(pad.Energy, 64.0f / 127.0f), "an own pad runs its _Pressed(), with the note of a file");
        ExpectEqual(TakePressed(), "Light", "an own pad emits pressed");
        pad.Free();
    }

    // REQ-11
    private void TestSoundBank()
    {
        AudioStreamPad kick = AddSoundPad(["kick"]);
        AudioStreamPad snare = AddSoundPad(["snare"], 200.0f);
        ExpectEqual(kick.SoundBank, snare.SoundBank, "two pads use one bank");
        _bank.Sounds["late"] = _bank.Sounds["kick"];
        kick.SoundNames = ["late"];
        kick.Press();
        Expect(kick.IsPlaying(), "a sound that a script adds to the bank plays");
        Expect(!snare.IsPlaying(), "the other pad is silent");
        _bank.Sounds.Remove("late");
        kick.SoundBank = MakeBank();
        Expect(!kick.IsPlaying(), "a new bank stops the pad");
        kick.Free();
        snare.Free();
    }

    // REQ-12, REQ-23: all sounds play before Press() returns.
    private void TestSoundsOfAPad()
    {
        AudioStreamPad pad = AddSoundPad(["kick", "snare"]);
        pad.VolumeDb = -3.0f;
        pad.Press();
        ExpectEqual(PlayingVolumes(pad), "-3, -3", "all sounds of a pad play at once");
        pad.VolumeDb = -9.0f;
        ExpectEqual(PlayingVolumes(pad), "-9, -9", "volume_db changes hits that still ring");
        pad.Bus = "Drums";
        ExpectEqual(pad.Bus.ToString(), "Drums", "bus");
        pad.Free();
    }

    // REQ-14
    private void TestPolyphony()
    {
        AudioStreamPad pad = AddSoundPad(["kick"]);
        pad.MidiNote = 36;
        pad.MaxPolyphony = 2;
        SendMidi(36, 127);
        SendMidi(36, 64);
        ExpectEqual(PlayingVolumes(pad), "-6, 0", "quick hits overlap, half the strength is 6 dB less");
        SendMidi(36, 32);
        ExpectEqual(PlayingVolumes(pad), "-12, -6", "one more hit stops the oldest");
        pad.Stop();
        pad.VelocitySensitive = false;
        SendMidi(36, 32);
        ExpectEqual(PlayingVolumes(pad), "0", "without velocity_sensitive every hit is as loud");
        pad.Free();
    }

    // REQ-15
    private async Task TestToggle()
    {
        AudioStreamPad pad = AddSoundPad(["rain"]);
        pad.ToggleMode = true;
        var states = new List<bool>();
        pad.Toggled += states.Add;
        pad.Press();
        Expect(pad.IsPlaying() && pad.ButtonPressed, "the first press starts the sound");
        pad.Press();
        Expect(!pad.IsPlaying() && !pad.ButtonPressed, "the second press stops it");
        ExpectEqual(string.Join(", ", states), "True, False", "toggled for both presses");

        pad.SoundNames = ["click"];
        pad.Press();
        Expect(pad.ButtonPressed, "the pad is lit while the sound plays");
        ulong deadline = Time.GetTicksMsec() + 5000;
        while (pad.ButtonPressed && Time.GetTicksMsec() < deadline)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Expect(!pad.ButtonPressed, "the pad goes out when the sound ends");
        ExpectEqual(string.Join(", ", states), "True, False, True, False", "toggled(false) when the sound ends");
        pad.Free();
    }

    // REQ-16
    private void TestGroup()
    {
        var group = new ButtonGroup();
        AudioStreamPad rain = AddSoundPad(["rain"]);
        AudioStreamPad wind = AddSoundPad(["snare"], 200.0f);
        foreach (AudioStreamPad pad in new[] { rain, wind })
        {
            pad.ToggleMode = true;
            pad.ButtonGroup = group;
        }
        rain.Press();
        rain.Press();
        Expect(rain.IsPlaying(), "the lit pad plays on if it is pressed again");
        wind.Press();
        Expect(!rain.IsPlaying(), "a new pad stops the one before");
        Expect(wind.IsPlaying(), "the new pad plays");
        rain.Free();
        wind.Free();
    }

    // REQ-17
    private void TestStop()
    {
        AudioStreamPad pad = AddSoundPad(["rain"]);
        Expect(!pad.IsPlaying(), "a new pad does not play");
        pad.Press();
        Expect(pad.IsPlaying(), "IsPlaying() after a press");
        pad.Stop();
        Expect(!pad.IsPlaying(), "Stop() stops the pad");
        pad.ToggleMode = true;
        pad.Press();
        pad.Stop();
        Expect(!pad.ButtonPressed, "Stop() puts out a lit pad");
        pad.Free();
    }

    // REQ-18
    private void TestWrongNames()
    {
        AudioStreamPad pad = AddSoundPad(["drum2", "crash", "kick"]);
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.Press();
        OS.RemoveLogger(catcher);
        ExpectEqual(catcher.Messages.Count, 2, "one error for each name without a sound");
        Expect(catcher.Messages.Count == 2 && catcher.Messages[0].Contains("\"drum2\""), "the error has the name that is not in the bank");
        Expect(catcher.Messages.Count == 2 && catcher.Messages[1].Contains("\"crash\""), "the error has the name without a sound");
        ExpectEqual(PlayingVolumes(pad), "0", "the other name plays");

        TakePressed();
        pad.SoundBank = null;
        pad.Press();
        Expect(!pad.IsPlaying(), "without a bank the pad is silent");
        ExpectEqual(TakePressed(), "Pad0", "pressed is still emitted");
        pad.Free();
    }

    private void TestWrongValues()
    {
        var pad = new AudioStreamPad();
        var config = new PadConfig();
        var catcher = new ErrorCatcher();
        OS.AddLogger(catcher);
        pad.MidiNote = 128;
        pad.MidiChannel = 16;
        config.MidiNote = 128;
        config.MidiChannel = 16;
        pad.MaxPolyphony = 0;
        pad.VolumeDb = float.NaN;
        OS.RemoveLogger(catcher);
        ExpectEqual(catcher.Messages.Count, 6, "every wrong value gives an error");
        ExpectEqual((pad.MidiNote, pad.MidiChannel), (-1, -1), "the pad keeps its note and channel");
        ExpectEqual((config.MidiNote, config.MidiChannel), (-1, -1), "the file keeps its note and channel");
        ExpectEqual((pad.MaxPolyphony, pad.VolumeDb), (4, 0.0f), "the pad keeps its polyphony and volume");
        pad.Free();
    }

    // REQ-24
    private void TestWithoutAPad()
    {
        AudioMixerServer.AddChannel(new AudioMixerChannel { ChannelName = "sfx" });
        AudioMixerServer.PlayOneShot("sfx", _bank.Sounds["kick"]);
        ExpectEqual(AudioMixerServer.GetVoiceCount("sfx"), 1, "a script plays a sound of the bank without a pad");
        AudioMixerServer.StopAll();
        AudioMixerServer.RemoveChannel("sfx");
    }

    // REQ-27, REQ-29
    private void TestConfig()
    {
        var pad = new Pad();
        AddPad(pad, "Rain");
        pad.Text = "Own";
        pad.Color = Colors.Tomato;
        pad.MidiNote = 36;
        pad.MidiChannel = 2;
        pad.Shortcut = MakeShortcut(Key.J);
        var config = new PadConfig();
        pad.PadConfig = config;
        ExpectEqual(pad.GetMinimumSize(), SizeOf("Own"), "a file without values changes nothing");
        SendKey(Key.J);
        SendMidi(36, 100, 2);
        ExpectEqual(TakePressed(), "Rain, Rain", "key and note of the pad count while the file has none");

        config.Text = "The rain of the file";
        config.Color = Colors.SteelBlue;
        config.MidiNote = 39;
        config.Shortcut = MakeShortcut(Key.K);
        ExpectEqual(pad.GetMinimumSize(), SizeOf("The rain of the file"), "the text of the file wins");
        SendMidi(39, 100, 2);
        ExpectEqual(TakePressed(), "Rain", "the note of the file wins, the channel comes from the pad");
        SendKey(Key.K);
        ExpectEqual(TakePressed(), "Rain", "the key of the file presses the pad");
        config.MidiChannel = 9;
        SendMidi(39, 100, 2);
        SendMidi(36, 100, 2);
        SendKey(Key.J);
        ExpectEqual(TakePressed(), "", "channel, note and key of the pad do not count");
        SendMidi(39, 100, 9);
        ExpectEqual(TakePressed(), "Rain", "the channel of the file wins");
        config.Icon = new PlaceholderTexture2D { Size = new Vector2(64.0f, 64.0f) };
        Expect(pad.GetMinimumSize().Y >= 64.0f, "the icon of the file shows");

        ExpectEqual((pad.Text, pad.Color, pad.MidiNote, pad.MidiChannel), ("Own", Colors.Tomato, 36, 2), "the pad returns its own values");
        ExpectEqual(pad.Icon, null, "the pad returns its own icon");
        pad.Free();
    }

    // REQ-28
    private void TestSharedConfig()
    {
        var rain = new PadConfig();
        var forest = new Pad();
        AddPad(forest, "Forest");
        AudioStreamPad harbor = AddSoundPad(["rain"], 200.0f);
        forest.PadConfig = rain;
        harbor.PadConfig = rain;
        rain.Text = "Rain in the harbor";
        ExpectEqual(forest.GetMinimumSize(), SizeOf("Rain in the harbor"), "a change shows on the first pad at once");
        ExpectEqual(harbor.GetMinimumSize(), SizeOf("Rain in the harbor"), "a change shows on the second pad at once");
        rain.MidiNote = 39;
        SendMidi(39);
        ExpectEqual(TakePressed(), "Forest, Pad200", "the new note presses both pads");
        Expect(harbor.IsPlaying(), "a sound pad uses the same file as a plain pad");
        forest.Free();
        harbor.Free();
    }

    // REQ-31
    private void TestWithoutConfig()
    {
        var pad = new Pad();
        AddPad(pad, "Rain");
        pad.PadConfig = new PadConfig { Text = "The rain of the file", MidiNote = 39 };
        pad.Text = "New";
        pad.MidiNote = 50;
        ExpectEqual(pad.GetMinimumSize(), SizeOf("The rain of the file"), "a new text of the pad waits while the file has one");
        pad.PadConfig = null;
        ExpectEqual(pad.GetMinimumSize(), SizeOf("New"), "without the file the pad shows its new text");
        SendMidi(39);
        ExpectEqual(TakePressed(), "", "the note of the file is gone");
        SendMidi(50);
        ExpectEqual(TakePressed(), "Rain", "the new note of the pad counts");
        pad.Free();
    }

    // REQ-34
    private void TestTranslation()
    {
        var german = new Translation { Locale = "de" };
        german.AddMessage("Rain", "Regen in der Nacht");
        TranslationDomain domain = TranslationServer.GetOrAddDomain("");
        domain.AddTranslation(german);
        string locale = TranslationServer.GetLocale();
        TranslationServer.SetLocale("de");
        var config = new PadConfig();
        ExpectEqual(config.GetTranslatableStrings().Count, 0, "no entry for the translation list without a text");
        config.Text = "Rain";
        var strings = config.GetTranslatableStrings();
        Expect(strings.Count == 1 && strings[0][0] == "Rain", "the text is in the translation list");
        var pad = new Pad();
        AddPad(pad, "Rain");
        pad.PadConfig = config;
        ExpectEqual(pad.GetMinimumSize(), SizeOf("Regen in der Nacht"), "the text of the file is translated");
        ExpectEqual(config.Text, "Rain", "the file keeps its text");
        pad.Free();
        TranslationServer.SetLocale(locale);
        domain.RemoveTranslation(german);
    }

    // REQ-35: the margins tell which box is drawn.
    private void TestLook()
    {
        var button = new Button();
        AddChild(button);
        Vector2 buttonSize = button.GetMinimumSize();
        var look = new Theme();
        look.SetStylebox("panel", "Pad", MakeBox(40.0f));
        button.Theme = look;
        ExpectEqual(button.GetMinimumSize(), buttonSize, "the box of the pads does not change a button");
        button.Free();
        foreach (Pad pad in new[] { new Pad(), new AudioStreamPad(), new LightPad() })
        {
            pad.Theme = look;
            AddChild(pad);
            ExpectEqual(pad.GetMinimumSize().X, 80.0f, "one box in the theme styles every kind of pad");
            pad.Disabled = true;
            ExpectEqual(pad.GetMinimumSize().X, 80.0f, "the same box in another state");
            pad.AddThemeStyleboxOverride("panel", MakeBox(50.0f));
            ExpectEqual(pad.GetMinimumSize().X, 100.0f, "a box for one pad");
            pad.Free();
        }
    }

    // REQ-36
    private void TestLookOfOneState()
    {
        var look = new Theme();
        look.SetStylebox("panel", "Pad", MakeBox(40.0f));
        look.SetStylebox("normal", "Button", MakeBox(60.0f));
        look.SetStylebox("pressed", "Button", MakeBox(60.0f));
        var pad = new Pad { Theme = look, ToggleMode = true };
        AddChild(pad);
        ExpectEqual(pad.GetMinimumSize().X, 80.0f, "a box for normal buttons changes no pad");
        pad.AddThemeStyleboxOverride("pressed", MakeBox(50.0f));
        ExpectEqual(pad.GetMinimumSize().X, 80.0f, "a box for pressed does not count at rest");
        pad.ButtonPressed = true;
        ExpectEqual(pad.GetMinimumSize().X, 100.0f, "a box for pressed wins while the pad is on");
        pad.Free();
    }
}
