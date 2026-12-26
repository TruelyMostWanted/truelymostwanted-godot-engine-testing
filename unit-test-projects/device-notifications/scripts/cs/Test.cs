using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.DeviceNotifications;

/// <summary>
/// Checks of Device Notifications. Same tests as scripts/gd/Test.gd.
/// Without a window nothing is supported. Run the scene with a window for the other checks: the game then plays a phone.
/// </summary>
public partial class Test : FeatureTest
{
    private readonly List<bool> _answers = [];

    protected override async Task RunTests()
    {
        DeviceNotificationServer.PermissionAnswered += OnPermissionAnswered;
        TestNames();
        if (DisplayServer.GetName() == "headless")
        {
            await TestWithoutWindow();
            GD.Print("  SKIP  show, plan, ask and take back: this run has no window");
        }
        else
        {
            TestNotUsed();
            TestWithoutPermission();
            await TestPermission();
            TestShowAndPlan();
            TestWrongInput();
            TestTakeBack();
        }
        DeviceNotificationServer.PermissionAnswered -= OnPermissionAnswered;
    }

    // REQ-22
    private void TestNames()
    {
        ExpectEqual((int)DeviceNotificationServer.PermissionState.NotAsked, 0, "PERMISSION_STATE_NOT_ASKED");
        ExpectEqual((int)DeviceNotificationServer.PermissionState.Granted, 1, "PERMISSION_STATE_GRANTED");
        ExpectEqual((int)DeviceNotificationServer.PermissionState.Denied, 2, "PERMISSION_STATE_DENIED");
        ExpectEqual((int)DeviceNotificationServer.MaxScheduledNotifications, 64, "MAX_SCHEDULED_NOTIFICATIONS");
        Expect(DeviceNotificationServer.Singleton.HasSignal(signal: DeviceNotificationServerInstance.SignalName.NotificationOpened), "signal notification_opened");
        ExpectEqual(DeviceNotificationServer.GetLastOpenedId(), "", "nothing was tapped");
    }

    // REQ-18
    private async Task TestWithoutWindow()
    {
        Expect(!DeviceNotificationServer.IsSupported(), "no window: not supported");
        Expect(!DeviceNotificationServer.IsSchedulingSupported(), "no window: planning is not supported");
        ExpectEqual(DeviceNotificationServer.GetPermissionState(), DeviceNotificationServer.PermissionState.Denied, "no window: denied");
        ExpectEqual(DeviceNotificationServer.ShowNotification(id: "farm/market", title: "The market opens", text: ""), Error.Unavailable, "no window: show");
        ExpectEqual(Plan(id: "farm/carrots", hours: 4), Error.Unavailable, "no window: plan");
        Expect(!DeviceNotificationServer.CancelNotification(id: "farm/carrots"), "no window: take back");
        DeviceNotificationServer.CancelAllNotifications();
        ExpectEqual(ScheduledIds(), "", "no window: nothing is planned");
        DeviceNotificationServer.RequestPermission();
        ExpectEqual(_answers.Count, 0, "no window: no answer in the same call");
        await Wait();
        Expect(_answers.SequenceEqual([false]), "no window: the answer is no");
    }

    // REQ-13, REQ-20
    private void TestNotUsed()
    {
        Expect(DeviceNotificationServer.IsSupported(), "messages can be shown");
        Expect(DeviceNotificationServer.IsSchedulingSupported(), "a run from the editor can plan");
        ExpectEqual(DeviceNotificationServer.GetPermissionState(), DeviceNotificationServer.PermissionState.NotAsked, "nobody was asked");
        ExpectEqual(ScheduledIds(), "", "nothing is planned");
        ExpectEqual(_answers.Count, 0, "no answer without a question");
    }

    // REQ-10
    private void TestWithoutPermission()
    {
        ExpectEqual(DeviceNotificationServer.ShowNotification(id: "farm/market", title: "The market opens", text: ""), Error.Unauthorized, "show before asking");
        ExpectEqual(Plan(id: "farm/carrots", hours: 4), Error.Unauthorized, "plan before asking");
        ExpectEqual(ScheduledIds(), "", "still nothing is planned");
    }

    private async Task TestPermission()
    {
        DeviceNotificationServer.RequestPermission();
        DeviceNotificationServer.RequestPermission();
        ExpectEqual(_answers.Count, 0, "no answer in the same call");
        await Wait();
        Expect(_answers.SequenceEqual([true]), "one answer for both calls");
        ExpectEqual(DeviceNotificationServer.GetPermissionState(), DeviceNotificationServer.PermissionState.Granted, "allowed");
    }

    // REQ-1, REQ-5, REQ-7
    private void TestShowAndPlan()
    {
        ExpectEqual(DeviceNotificationServer.ShowNotification(id: "farm/market", title: "The market opens", text: "Sell your carrots."), Error.Ok, "show now");
        ExpectEqual(ScheduledIds(), "", "a message for now is not planned");
        ExpectEqual(Plan(id: "farm/cow", hours: 6), Error.Ok, "plan the cow");
        ExpectEqual(Plan(id: "farm/carrots", hours: 4), Error.Ok, "plan the carrots");
        ExpectEqual(ScheduledIds(), "farm/carrots, farm/cow", "the next one first");
        ExpectEqual(Plan(id: "farm/carrots", hours: 8), Error.Ok, "the same name again");
        ExpectEqual(ScheduledIds(), "farm/cow, farm/carrots", "it replaced the message");
    }

    // REQ-15
    private void TestWrongInput()
    {
        ExpectEqual(Plan(id: "", hours: 4), Error.InvalidParameter, "plan: empty name");
        ExpectEqual(DeviceNotificationServer.ScheduleNotification(id: "farm/cow", title: "", text: "", delay: Godot.TimeSpan.FromHours(hours: 1)), Error.InvalidParameter, "plan: empty title");
        ExpectEqual(Plan(id: "farm/cow", hours: 0), Error.InvalidParameter, "plan: no time");
        ExpectEqual(Plan(id: "farm/cow", hours: -1), Error.InvalidParameter, "plan: in the past");
        ExpectEqual(DeviceNotificationServer.ShowNotification(id: "", title: "The market opens", text: ""), Error.InvalidParameter, "show: empty name");
        ExpectEqual(DeviceNotificationServer.ShowNotification(id: "farm/market", title: "", text: ""), Error.InvalidParameter, "show: empty title");
        ExpectEqual(ScheduledIds(), "farm/cow, farm/carrots", "nothing has changed");
    }

    private void TestTakeBack()
    {
        Expect(DeviceNotificationServer.CancelNotification(id: "farm/cow"), "take one back");
        Expect(!DeviceNotificationServer.CancelNotification(id: "farm/cow"), "it is gone");
        Expect(!DeviceNotificationServer.CancelNotification(id: ""), "an empty name takes nothing back");
        ExpectEqual(ScheduledIds(), "farm/carrots", "the other one stays");
        DeviceNotificationServer.CancelAllNotifications();
        ExpectEqual(ScheduledIds(), "", "take all back");
    }

    private static Error Plan(string id, double hours)
        => DeviceNotificationServer.ScheduleNotification(id: id, title: "Your carrots are ripe", text: "12 plants are waiting.", delay: Godot.TimeSpan.FromHours(hours: hours));

    private static string ScheduledIds()
        => string.Join(", ", DeviceNotificationServer.GetScheduledIds());

    private async Task Wait()
    {
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);
    }

    private void OnPermissionAnswered(bool granted) => _answers.Add(granted);
}
