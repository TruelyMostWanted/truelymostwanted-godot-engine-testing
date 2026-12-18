using System;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.ThreadedSaving;

/// <summary>Full API test of Threaded Saving. Same tests as scripts/gd/Test.gd.</summary>
public partial class Test : FeatureTest
{
    private const string Dir = "user://threaded_saving_test";

    private sealed class Counts
    {
        public int Finished;
        public int Failed;
        public int Changed;
        public Error Error = (Error)(-1);
    }

    protected override async Task RunTests()
    {
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        await TestFinishedFormats();
        await TestEmptyPath();
        await TestFailedUnrecognized();
        await TestFailedNull();
        await TestFailedReplace();
        await TestCancel();
        await TestSupersede();
        Cleanup(Dir);
    }

    private static Resource MakeResource()
    {
        var gradient = new Gradient();
        gradient.AddPoint(0.5f, Colors.Red);
        return gradient;
    }

    private async Task Wait(SaveRequest request)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        int frames = 0;
        while (request.State == SaveRequest.StateEnum.Running && frames < 600)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            frames++;
        }
    }

    private static Counts Watch(SaveRequest request)
    {
        var counts = new Counts();
        request.Finished += () => counts.Finished++;
        request.Failed += error =>
        {
            counts.Failed++;
            counts.Error = (Error)error;
        };
        request.Changed += () => counts.Changed++;
        return counts;
    }

    private async Task TestFinishedFormats()
    {
        foreach (string ext in new[] { "res", "tres" })
        {
            foreach (var flags in new[] { (ResourceSaver.SaverFlags)0, ResourceSaver.SaverFlags.Compress })
            {
                string label = $"{ext} flags {(int)flags}";
                var resource = MakeResource();
                string path = $"{Dir}/saved_{(int)flags}.{ext}";
                var request = ResourceSaver.SaveThreadedRequest(resource, path, flags);
                var counts = Watch(request);
                Expect(request != null, $"{label}: request is returned");
                ExpectEqual(request.Path, path, $"{label}: path");
                ExpectEqual(request.Flags, flags, $"{label}: flags");
                await Wait(request);
                ExpectEqual(request.State, SaveRequest.StateEnum.Finished, $"{label}: state finished");
                ExpectEqual(counts.Finished, 1, $"{label}: finished emitted once");
                ExpectEqual(counts.Failed, 0, $"{label}: failed not emitted");
                ExpectEqual(request.Progress, 1.0f, $"{label}: progress 1.0");
                Expect(request.Result != null && request.Result.Ok, $"{label}: result ok");
                ExpectEqual(request.Result.Path, path, $"{label}: result path");
                byte[] savedBytes = FileAccess.GetFileAsBytes(path);
                ExpectEqual(ResourceSaver.Save(resource, path, flags), Error.Ok, $"{label}: Save() to the same path");
                Expect(savedBytes.AsSpan().SequenceEqual(FileAccess.GetFileAsBytes(path)), $"{label}: bytes identical to Save()");
                Expect(!FileAccess.FileExists(path + ".tmp"), $"{label}: no tmp file");
                Expect(ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Ignore) is Gradient, $"{label}: loads");
            }
        }
    }

    private async Task TestEmptyPath()
    {
        var resource = MakeResource();
        string path = Dir + "/empty_path.res";
        resource.TakeOverPath(path);
        var request = ResourceSaver.SaveThreadedRequest(resource);
        ExpectEqual(request.Path, path, "empty path: uses resource_path");
        await Wait(request);
        ExpectEqual(request.State, SaveRequest.StateEnum.Finished, "empty path: finished");
        Expect(FileAccess.FileExists(path), "empty path: file written");
    }

    private async Task TestFailedUnrecognized()
    {
        var request = ResourceSaver.SaveThreadedRequest(MakeResource(), Dir + "/bad.xyz");
        var counts = Watch(request);
        await Wait(request);
        ExpectEqual(request.State, SaveRequest.StateEnum.Failed, "unrecognized: state failed");
        ExpectEqual(counts.Failed, 1, "unrecognized: failed emitted once");
        ExpectEqual(counts.Finished, 0, "unrecognized: finished not emitted");
        ExpectEqual(counts.Error, Error.FileUnrecognized, "unrecognized: signal error");
        Expect(request.Result != null && !request.Result.Ok, "unrecognized: result not ok");
        ExpectEqual(request.Result.Error, Error.FileUnrecognized, "unrecognized: result error");
        Expect(request.Result.ErrorMessage.Length > 0, "unrecognized: error message");
        Expect(!FileAccess.FileExists(Dir + "/bad.xyz.tmp"), "unrecognized: no tmp file");
    }

    private async Task TestFailedNull()
    {
        var request = ResourceSaver.SaveThreadedRequest(null, Dir + "/null.res");
        Expect(request != null, "null resource: request is returned");
        await Wait(request);
        ExpectEqual(request.State, SaveRequest.StateEnum.Failed, "null resource: state failed");
        ExpectEqual(request.Result.Error, Error.InvalidParameter, "null resource: result error");
    }

    private async Task TestFailedReplace()
    {
        string path = Dir + "/folder_target.res";
        DirAccess.MakeDirRecursiveAbsolute(path);
        var request = ResourceSaver.SaveThreadedRequest(MakeResource(), path);
        var counts = Watch(request);
        await Wait(request);
        ExpectEqual(request.State, SaveRequest.StateEnum.Failed, "replace: state failed");
        ExpectEqual(counts.Failed, 1, "replace: failed emitted");
        Expect(request.Result.ErrorMessage.Contains(".tmp"), "replace: message names the kept tmp file");
        Expect(DirAccess.DirExistsAbsolute(path), "replace: target untouched");
        DirAccess.RemoveAbsolute(path + ".tmp");
    }

    private async Task TestCancel()
    {
        string path = Dir + "/canceled.res";
        var request = ResourceSaver.SaveThreadedRequest(MakeResource(), path);
        var counts = Watch(request);
        request.Cancel();
        await Wait(request);
        for (int i = 0; i < 5; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Expect(request.State is SaveRequest.StateEnum.Canceled or SaveRequest.StateEnum.Finished, "cancel: ended");
        if (request.State == SaveRequest.StateEnum.Canceled)
        {
            ExpectEqual(counts.Finished + counts.Failed, 0, "cancel: no signal");
            ExpectEqual(request.Result.Error, Error.Skip, "cancel: result is ERR_SKIP");
            Expect(!FileAccess.FileExists(path), "cancel: no file");
        }
        Expect(!FileAccess.FileExists(path + ".tmp"), "cancel: no tmp file");
        ExpectEqual((int)SaveRequest.StateEnum.Running, 0, "enum Running");
        ExpectEqual((int)SaveRequest.StateEnum.Finished, 1, "enum Finished");
        ExpectEqual((int)SaveRequest.StateEnum.Failed, 2, "enum Failed");
        ExpectEqual((int)SaveRequest.StateEnum.Canceled, 3, "enum Canceled");
    }

    private async Task TestSupersede()
    {
        string path = Dir + "/supersede.res";
        // Only a waiting request is superseded: the first save is large, so it still runs when the others come.
        Resource large = MakeResource();
        large.SetMeta("data", new byte[32 * 1024 * 1024]);
        var r1 = ResourceSaver.SaveThreadedRequest(large, path);
        var r2 = ResourceSaver.SaveThreadedRequest(MakeResource(), path);
        var r3 = ResourceSaver.SaveThreadedRequest(MakeResource(), path);
        var c2 = Watch(r2);
        await Wait(r1);
        await Wait(r3);
        ExpectEqual(r1.State, SaveRequest.StateEnum.Finished, "supersede: first finished");
        ExpectEqual(r2.State, SaveRequest.StateEnum.Canceled, "supersede: waiting request canceled");
        ExpectEqual(c2.Finished + c2.Failed, 0, "supersede: canceled emits no signal");
        ExpectEqual(r3.State, SaveRequest.StateEnum.Finished, "supersede: newest finished");
        Expect(FileAccess.FileExists(path), "supersede: file written");
    }

    private static void Cleanup(string dir)
    {
        foreach (string entry in DirAccess.GetFilesAt(dir))
        {
            DirAccess.RemoveAbsolute($"{dir}/{entry}");
        }
        foreach (string entry in DirAccess.GetDirectoriesAt(dir))
        {
            DirAccess.RemoveAbsolute($"{dir}/{entry}");
        }
        DirAccess.RemoveAbsolute(dir);
    }
}
