using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.AudioBusMuteButton;

using AudioBusMuteButton = Godot.AudioBusMuteButton; // The namespace has the same name.

/// <summary>Test of Audio Bus Mute Button: one check per requirement of the feature. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string BusName = "MuteMusic";

    private static AudioBusSettingsServerInstance Server => AudioBusSettingsServer.Singleton;

    protected override async Task RunTests()
    {
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, BusName);
        AudioServer.SetBusVolumeDb(Bus(), -6.0f);
        TestClick();
        await TestOutsideChange();
        TestSignal();
        await TestStore();
        TestApplyAndCancel();
        // The test bus leaves no stored record behind; removed first, so the layout change warns about no missing bus.
        int record = Server.FindRecord(BusName);
        if (record >= 0)
        {
            Server.RemoveRecord(record);
            Server.Save();
        }
        AudioServer.RemoveBus(Bus());
    }

    private static int Bus()
    {
        return AudioServer.GetBusIndex(BusName);
    }

    private AudioBusMuteButton AddButton(bool store)
    {
        var button = new AudioBusMuteButton();
        button.BusName = BusName;
        button.Store = store;
        AddChild(button);
        return button;
    }

    // REQ-1: a click mutes, the next one unmutes, the volume stays.
    private void TestClick()
    {
        var button = new AudioBusMuteButton();
        ExpectEqual(button.BusName.ToString(), "Master", "default bus");
        Expect(button.Store, "store is on by default");
        button.Free();
        button = AddButton(false);
        button.Press();
        Expect(AudioServer.IsBusMute(Bus()), "a click mutes the bus");
        Expect(button.ButtonPressed, "the button is pressed while the bus is muted");
        Expect(!AudioServer.IsBusMute(0), "Master is not muted");
        button.Press();
        Expect(!AudioServer.IsBusMute(Bus()), "the next click unmutes it");
        Expect(Mathf.IsEqualApprox(AudioServer.GetBusVolumeDb(Bus()), -6.0f), "the volume stays");
        button.Free();
    }

    // REQ-3: the button follows a script, a slider, a second button and a new bus layout.
    private async Task TestOutsideChange()
    {
        AudioBusMuteButton button = AddButton(false);
        AudioBusLayout unmutedLayout = AudioServer.GenerateBusLayout();
        AudioServer.SetBusMute(Bus(), true);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(button.ButtonPressed, "follows a script");
        AudioServer.SetBusLayout(unmutedLayout);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(!button.ButtonPressed, "follows a new bus layout");

        var slider = new AudioBusHSlider();
        slider.BusName = BusName;
        slider.Store = false;
        slider.MuteOnZero = true;
        AddChild(slider);
        slider.Value = 0.0;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(button.ButtonPressed, "follows a slider at 0");
        slider.Value = 50.0;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(!button.ButtonPressed, "follows the slider up again");
        slider.Free();

        AudioBusMuteButton second = AddButton(false);
        second.Press();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(button.ButtonPressed, "follows a second button");
        second.Press();
        second.Free();
        button.Free();
    }

    // REQ-15: the API is the same in GDScript and C#.
    private void TestSignal()
    {
        AudioBusMuteButton button = AddButton(false);
        var states = new List<bool>();
        button.Toggled += states.Add;
        button.Press();
        button.ButtonPressed = false;
        Expect(states.SequenceEqual(new[] { true, false }), "toggled for a click and for a script");
        Expect(!AudioServer.IsBusMute(Bus()), "button_pressed works like a click");
        Expect(button.HasThemeIcon("muted"), "theme icon muted");
        Expect(button.HasThemeIcon("unmuted"), "theme icon unmuted");
        button.Free();
    }

    // REQ-5: the choice is back after a restart, here Save() and Load(). Without Store it is not saved.
    private async Task TestStore()
    {
        AudioBusMuteButton button = AddButton(false);
        button.Press();
        Expect(Server.FindRecord(BusName) < 0, "without store the settings know nothing");
        button.Press();

        button.Store = true;
        button.Press();
        Expect(AudioBusSettingsServer.IsBusMute(BusName), "with store the settings have the choice");
        ExpectEqual((int)Server.Save(), (int)Error.Ok, "save");
        button.Press();
        Expect(!AudioServer.IsBusMute(Bus()), "unmuted after the save");
        ExpectEqual((int)Server.Load(), (int)Error.Ok, "load");
        Server.Apply();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Expect(AudioServer.IsBusMute(Bus()), "the saved choice is back");
        Expect(button.ButtonPressed, "the button shows it");
        button.Press();
        button.Free();
    }

    // REQ-6: with Apply and Cancel the button shows the new choice at once, Cancel takes it back.
    private void TestApplyAndCancel()
    {
        AudioBusMuteButton button = AddButton(true);
        Server.ApplyMode = SettingsServer.ApplyModeEnum.Manual;
        button.Press();
        Expect(button.ButtonPressed, "the new choice is shown at once");
        Expect(!AudioServer.IsBusMute(Bus()), "the sound waits for apply()");
        Server.Revert();
        button.Free();
        button = AddButton(true);
        Expect(!button.ButtonPressed, "revert() takes it back");
        button.Press();
        Server.Apply();
        Expect(AudioServer.IsBusMute(Bus()), "apply() mutes the bus");
        Server.ApplyMode = SettingsServer.ApplyModeEnum.Immediate;
        button.Press();
        button.Free();
    }
}
