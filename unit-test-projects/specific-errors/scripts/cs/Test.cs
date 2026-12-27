using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.SpecificErrors;

/// <summary>
/// Full test of Specific Errors: the 35 new values of Error, GD.ErrorBase() and the exact causes of the engine functions.
/// Same tests as scripts/gd/Test.gd, without the class of the GDExtension and without error_string(), which C# does not have.
/// The header of scripts/gd/Test.gd says how to run it with the setting on and off, and with a full disk.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Setting = "application/run/specific_errors";
    private const string Dir = "user://specific_errors_cs";
    private const string Folder = Dir + "/folder";
    private const string Protected = Dir + "/protected.txt";
    private const int TestCount = 15;

    private readonly bool _on = ProjectSettings.GetSetting(name: Setting, defaultValue: false).AsBool();
    private readonly bool _windows = OS.GetName() == "Windows";
    private readonly List<string> _items = new();
    private bool _recipeUnlocked;
    private int _wood;
    private int _finished;

    protected override async Task RunTests()
    {
        // The root is busy in _Ready(), and TransitionScreen goes below it.
        await ToSignal(GetTree().CreateTimer(timeSec: 0.0), SceneTreeTimer.SignalName.Timeout);
        RemoveFolder(Dir);
        DirAccess.MakeDirRecursiveAbsolute(path: Folder);
        TestNumbers();
        TestOwnFunction();
        TestErrorBase();
        TestSetting();
        TestOpen();
        TestRemove();
        TestNewerVersion();
        TestPorts();
        TestSave();
        await TestCanceledSave();
        await TestCanceledTable();
        await TestTransitionScreen();
        await TestHttpServer();
        TestDatabase();
        await TestFullDisk();
        RemoveFolder(Dir);
        ExpectEqual(_finished, TestCount, "all test functions ran to their end");
    }

    /// <summary>REQ-20, REQ-21: number, general error, and what an own function returns. The same with the setting on and off.</summary>
    private void TestNumbers()
    {
        var rows = new (string Name, Error Error, int Number, Error General)[]
        {
            ("ERR_NOT_READY", Error.NotReady, 258, Error.Unavailable),
            ("ERR_NOT_STARTED", Error.NotStarted, 514, Error.Unavailable),
            ("ERR_ALREADY_RUNNING", Error.AlreadyRunning, 300, Error.Busy),
            ("ERR_ALREADY_DONE", Error.AlreadyDone, 513, Error.Failed),
            ("ERR_INVALID_STATE", Error.InvalidState, 769, Error.Failed),
            ("ERR_DISABLED", Error.Disabled, 770, Error.Unavailable),
            ("ERR_CLOSED", Error.Closed, 1026, Error.Unavailable),
            ("ERR_CANCELED", Error.Canceled, 301, Error.Skip),
            ("ERR_INTERRUPTED", Error.Interrupted, 1025, Error.Failed),
            ("ERR_REJECTED", Error.Rejected, 1281, Error.Failed),
            ("ERR_CONFLICT", Error.Conflict, 1537, Error.Failed),
            ("ERR_INCOMPLETE", Error.Incomplete, 286, Error.InvalidData),
            ("ERR_BROKEN", Error.Broken, 1793, Error.Failed),
            ("ERR_EMPTY", Error.Empty, 2049, Error.Failed),
            ("ERR_MISSING", Error.Missing, 289, Error.DoesNotExist),
            ("ERR_EXPIRED", Error.Expired, 1282, Error.Unavailable),
            ("ERR_OUTDATED", Error.Outdated, 2305, Error.Failed),
            ("ERR_TOO_NEW", Error.TooNew, 2561, Error.Failed),
            ("ERR_DUPLICATE", Error.Duplicate, 288, Error.AlreadyExists),
            ("ERR_FULL", Error.Full, 2817, Error.Failed),
            ("ERR_LIMIT_REACHED", Error.LimitReached, 3073, Error.Failed),
            ("ERR_NOT_ENOUGH", Error.NotEnough, 3329, Error.Failed),
            ("ERR_TOO_SMALL", Error.TooSmall, 261, Error.ParameterRangeError),
            ("ERR_TOO_LARGE", Error.TooLarge, 517, Error.ParameterRangeError),
            ("ERR_FORBIDDEN", Error.Forbidden, 260, Error.Unauthorized),
            ("ERR_READ_ONLY", Error.ReadOnly, 279, Error.Locked),
            ("ERR_NOT_SUPPORTED", Error.NotSupported, 1538, Error.Unavailable),
            ("ERR_NOT_IMPLEMENTED", Error.NotImplemented, 1794, Error.Unavailable),
            ("ERR_INCOMPATIBLE", Error.Incompatible, 3585, Error.Failed),
            ("ERR_WRONG_TYPE", Error.WrongType, 287, Error.InvalidParameter),
            ("ERR_WRONG_FORMAT", Error.WrongFormat, 543, Error.InvalidParameter),
            ("ERR_DIRECTORY_NOT_EMPTY", Error.DirectoryNotEmpty, 257, Error.Failed),
            ("ERR_FILE_IS_DIRECTORY", Error.FileIsDirectory, 268, Error.FileCantOpen),
            ("ERR_FILE_DISK_FULL", Error.FileDiskFull, 269, Error.FileCantWrite),
            ("ERR_PORT_IN_USE", Error.PortInUse, 278, Error.AlreadyInUse),
        };
        foreach (var row in rows)
        {
            ExpectList([(int)row.Error, (int)GD.ErrorBase(error: row.Error), (int)Own(row.Error)], [row.Number, (int)row.General, row.Number], $"{row.Name}: number, general error, own function");
        }
        _finished++;
    }

    /// <summary>REQ-21: step 1 of the guide.</summary>
    private void TestOwnFunction()
    {
        ExpectError(Craft(false, 5, 0), Error.Locked, "craft: the recipe is locked");
        ExpectEqual(Message(Craft(false, 5, 0)), "You do not know this recipe yet.", "craft: message for locked");
        ExpectError(Craft(true, 2, 0), Error.NotEnough, "craft: not enough wood");
        ExpectEqual(Message(Craft(true, 2, 0)), "You need 3 wood.", "craft: message for not enough");
        ExpectError(Craft(true, 5, 10), Error.Full, "craft: the inventory is full");
        ExpectEqual(Message(Craft(true, 5, 10)), "Your inventory is full.", "craft: message for full");
        ExpectError(Craft(true, 5, 9), Error.Ok, "craft: it works");
        ExpectList([_wood, _items.Count], [2, 10], "craft: wood and items afterwards");
        ExpectEqual(Message(Error.Ok), "You made a chair.", "craft: message for OK");
        _finished++;
    }

    /// <summary>REQ-12, REQ-14: the lines of the class page, and numbers that are no error.</summary>
    private void TestErrorBase()
    {
        ExpectError(GD.ErrorBase(error: Error.FileDiskFull), Error.FileCantWrite, "error_base: a full disk");
        ExpectError(GD.ErrorBase(error: Error.Canceled), Error.Skip, "error_base: canceled");
        ExpectError(GD.ErrorBase(error: Error.Full), Error.Failed, "error_base: full");
        ExpectError(GD.ErrorBase(error: Error.Busy), Error.Busy, "error_base: a general error returns itself");
        foreach (int number in new[] { -5, 49, 255, 256, 305 })
        {
            ExpectError(GD.ErrorBase(error: (Error)number), Error.Failed, $"error_base: {number} is no error");
        }
        ExpectError(GD.ErrorBase(error: (Error)271), Error.FileUnrecognized, "error_base: a specific error of a later engine");
        IEnumerable<int> successes = Enumerable.Range(-300, 5300).Where(number => GD.ErrorBase(error: (Error)number) == Error.Ok);
        ExpectList(successes, [(int)Error.Ok], "error_base: only OK gives OK");
        _finished++;
    }

    /// <summary>REQ-10, REQ-11.</summary>
    private void TestSetting()
    {
        Variant revert = ProjectSettings.Singleton.PropertyGetRevert(property: Setting);
        Expect(revert.VariantType == Variant.Type.Bool && !revert.AsBool(), "setting: off in a project that does not have it");
        ProjectSettings.SetSetting(name: Setting, value: !_on);
        ExpectError(OpenError(Folder, FileAccess.ModeFlags.Read), Exact(Error.FileIsDirectory, Error.FileCantOpen), "setting: a change counts from the next start");
        ProjectSettings.SetSetting(name: Setting, value: _on);
        _finished++;
    }

    /// <summary>REQ-2, REQ-3, REQ-4, REQ-19.</summary>
    private void TestOpen()
    {
        ExpectError(OpenError(Folder, FileAccess.ModeFlags.Read), Exact(Error.FileIsDirectory, Error.FileCantOpen), "open: read a folder");
        ExpectError(OpenError(Folder, FileAccess.ModeFlags.Write), Exact(Error.FileIsDirectory, Error.FileCantOpen), "open: write a folder");
        ExpectError(OpenError(Dir + "/missing.txt", FileAccess.ModeFlags.Read), Error.FileNotFound, "open: a missing file, as before");

        Write(Protected, "text");
        Protect(true);
        Error error = OpenError(Protected, FileAccess.ModeFlags.ReadWrite);
        if (error == Error.Ok)
        {
            GD.Print("  SKIP  open: a protected file (this user may write to every file)");
        }
        else
        {
            ExpectError(error, Exact(Error.FileNoPermission, Error.FileCantOpen), "open: a protected file");
        }
        Protect(false);

        if (_windows)
        {
            // Windows holds the file of a running program. Nothing is written.
            ExpectError(OpenError(OS.GetExecutablePath(), FileAccess.ModeFlags.ReadWrite), Exact(Error.FileAlreadyInUse, Error.FileCantOpen), "open: a file in use");
        }
        else
        {
            using FileAccess holder = FileAccess.Open(path: Protected, flags: FileAccess.ModeFlags.ReadWrite);
            Expect(holder != null, "open: the first program opens the file");
            ExpectError(OpenError(Protected, FileAccess.ModeFlags.ReadWrite), Error.Ok, "open: other systems let a second one in");
        }
        _finished++;
    }

    /// <summary>REQ-6.</summary>
    private void TestRemove()
    {
        Write(Folder + "/content.txt", "text");
        ExpectError(DirAccess.RemoveAbsolute(path: Folder), Exact(Error.DirectoryNotEmpty, Error.Failed), "remove: a folder with content");
        ExpectError(DirAccess.RemoveAbsolute(path: Folder + "/missing"), Exact(Error.FileNotFound, Error.Failed), "remove: nothing there");
        // Elsewhere the permission of the folder counts, not the one of the file.
        if (_windows)
        {
            Protect(true);
            ExpectError(DirAccess.RemoveAbsolute(path: Protected), Exact(Error.FileNoPermission, Error.Failed), "remove: a protected file");
            Protect(false);
        }
        _finished++;
    }

    /// <summary>REQ-5.</summary>
    private void TestNewerVersion()
    {
        Write(Dir + "/new.tres", "[gd_resource type=\"Resource\" format=999]\n\n[resource]\n");
        ResourceSaver.Save(resource: new Resource(), path: Dir + "/new.res");
        using var pack = new PckPackage();
        pack.AddFileFromBuffer(destinationPath: "res://a.txt", data: Encoding.UTF8.GetBytes("Alpha"));
        ExpectError(PckPackageServer.Build(package: pack, destinationPath: Dir + "/new.pck"), Error.Ok, "newer version: build a pack");
        // Where the number of the format stands.
        foreach ((string fileName, ulong position) in new[] { ("new.res", 20UL), ("new.pck", 4UL) })
        {
            using FileAccess file = FileAccess.Open(path: Dir + "/" + fileName, flags: FileAccess.ModeFlags.ReadWrite);
            file.Seek(position: position);
            file.Store32(value: 999);
        }
        ExpectError(LoadError("new.tres"), Exact(Error.TooNew, Error.FileUnrecognized), "newer version: .tres");
        ExpectError(LoadError("new.res"), Exact(Error.TooNew, Error.FileEof), "newer version: .res");
        ExpectError(LoadError("new.pck"), Exact(Error.TooNew, Error.FileUnrecognized), "newer version: .pck");

        Write(Dir + "/broken.tres", "[gd_resource type=\"Resource\" format=3]\n\n[resource\nbroken");
        Error broken = LoadError("broken.tres");
        Expect(broken != Error.Ok && broken != Error.TooNew, "newer version: a broken file is not a newer one");
        _finished++;
    }

    /// <summary>REQ-7, and step 8 of the guide. Port 0 lets the system choose a free one.</summary>
    private void TestPorts()
    {
        if (!HttpServer.IsAvailable())
        {
            GD.Print("  SKIP  ports (no servers on this platform)");
            _finished++;
            return;
        }
        using var tcp = new TcpServer();
        ExpectError(tcp.Listen(port: 0, bindAddress: "127.0.0.1"), Error.Ok, "ports: TCP on a free port");
        int port = tcp.GetLocalPort();
        using var secondTcp = new TcpServer();
        ExpectError(secondTcp.Listen(port: (ushort)port, bindAddress: "127.0.0.1"), Exact(Error.PortInUse, Error.AlreadyInUse), "ports: TCPServer on a taken port");
        using var http = new HttpServer();
        ExpectError(http.Listen(port: port, bindAddress: "127.0.0.1"), Exact(Error.PortInUse, Error.AlreadyInUse), "ports: HTTPServer on a taken port");
        using var socket = new WebSocketMultiplayerPeer();
        ExpectError(Quietly(() => socket.CreateServer(port: port, bindAddress: "127.0.0.1")), Exact(Error.PortInUse, Error.AlreadyInUse), "ports: WebSocketMultiplayerPeer on a taken port");
        tcp.Stop();

        // Two servers of UdpServer may share a port on Linux, so a peer holds it.
        using var udp = new PacketPeerUdp();
        ExpectError(udp.Bind(port: 0, bindAddress: "127.0.0.1"), Error.Ok, "ports: UDP on a free port");
        port = udp.GetLocalPort();
        using var udpServer = new UdpServer();
        ExpectError(udpServer.Listen(port: (ushort)port, bindAddress: "127.0.0.1"), Exact(Error.PortInUse, Error.Unavailable), "ports: UDPServer on a taken port");
        using var secondUdp = new PacketPeerUdp();
        ExpectError(secondUdp.Bind(port: port, bindAddress: "127.0.0.1"), Exact(Error.PortInUse, Error.Unavailable), "ports: PacketPeerUDP on a taken port");
        udp.Close();

        using var enet = new ENetMultiplayerPeer();
        ExpectError(enet.CreateServer(port: 0), Error.Ok, "ports: ENet on a free port");
        port = enet.Host.GetLocalPort();
        using var peer = new ENetMultiplayerPeer();
        ExpectError(Quietly(() => peer.CreateServer(port: port)), Exact(Error.PortInUse, Error.CantCreate), "ports: ENetMultiplayerPeer on a taken port");
        using var connection = new ENetConnection();
        ExpectError(Quietly(() => connection.CreateHostBound(bindAddress: "*", bindPort: port)), Exact(Error.PortInUse, Error.CantCreate), "ports: ENetConnection on a taken port");
        // With the setting off nothing tells the loop that the port is taken.
        if (_on)
        {
            int next = port;
            while (next < port + 10 && Quietly(() => peer.CreateServer(port: next)) == Error.PortInUse)
            {
                next++;
            }
            Expect(next > port && peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected, "ports: the loop of the guide ends on a free port");
            peer.Close();
        }
        enet.Close();
        _finished++;
    }

    /// <summary>REQ-8. With the setting off, .tres gives another error than .res.</summary>
    private void TestSave()
    {
        foreach ((string extension, Error before) in new[] { ("tres", Error.CantOpen), ("res", Error.FileCantOpen) })
        {
            string path = Dir + "/save." + extension;
            DirAccess.MakeDirRecursiveAbsolute(path: path);
            Error expected = Exact(Error.FileIsDirectory, before);
            ExpectError(Quietly(() => ResourceSaver.Save(resource: new Resource(), path: path)), expected, $"save: .{extension} onto a folder, save()");
            ExpectError(Quietly(() => ResourceSaver.SaveResult(resource: new Resource(), path: path).Error), expected, $"save: .{extension} onto a folder, save_result()");
        }
        _finished++;
    }

    /// <summary>
    /// REQ-24. The first request may be finished already, so the second one is canceled.
    /// Without threads (a web export built without them) a save is over when the call returns: Cancel() does nothing then.
    /// </summary>
    private async Task TestCanceledSave()
    {
        SaveRequest first = ResourceSaver.SaveThreadedRequest(resource: new Resource(), path: Dir + "/canceled.res");
        SaveRequest second = ResourceSaver.SaveThreadedRequest(resource: new Resource(), path: Dir + "/canceled.res");
        second.Cancel();
        if (OS.HasFeature(tagName: "threads"))
        {
            ExpectError(second.Result.Error, Exact(Error.Canceled, Error.Skip), "canceled: SaveRequest");
        }
        else
        {
            ExpectList([(int)second.State, (int)second.Result.Error, FileAccess.FileExists(path: Dir + "/canceled.res") ? 1 : 0], [(int)SaveRequest.StateEnum.Finished, (int)Error.Ok, 1], "canceled: SaveRequest without threads is saved already");
        }
        await WaitUntil(() => first.State != SaveRequest.StateEnum.Running);
        ExpectEqual((int)first.State, (int)SaveRequest.StateEnum.Finished, "canceled: the first save ends");
        _finished++;
    }

    /// <summary>REQ-24.</summary>
    private async Task TestCanceledTable()
    {
        Write(Dir + "/rows.csv", "name,hp\nOrc,1\n");
        var table = new DataTableContainer();
        AddChild(node: table);
        var errors = new List<int>();
        table.LoadFinished += error => errors.Add((int)error);
        ExpectError(table.LoadTable(path: Dir + "/rows.csv"), Error.Ok, "canceled: load_table() starts");
        table.CancelLoad();
        await WaitUntil(() => errors.Count > 0);
        ExpectList(errors, [(int)Exact(Error.Canceled, Error.Skip)], "canceled: DataTableContainer");
        table.QueueFree();
        _finished++;
    }

    /// <summary>REQ-24: a canceled request, and one that ended before the screen opened.</summary>
    private async Task TestTransitionScreen()
    {
        var node = new Node();
        using var next = new PackedScene();
        next.Pack(path: node);
        node.Free();
        ResourceSaver.Save(resource: next, path: Dir + "/next.tscn");

        foreach (bool canceled in new[] { true, false })
        {
            var screen = new TransitionScreen { NextScene = Dir + "/next.tscn", FadeInDuration = 0.0, FadeOutDuration = 0.0 };
            LoadRequest request = screen.GetLoadProgress();
            LoadRequest step = request.AddCustom(name: "server");
            if (canceled)
            {
                request.Cancel();
            }
            else
            {
                request.Start();
                step.Finish();
                await WaitUntil(() => !request.IsRunning());
            }
            var errors = new List<int>();
            screen.LoadFailed += error => errors.Add((int)error);
            ulong id = screen.GetInstanceId();
            // The screen reports the error over several frames, then it frees itself.
            Engine.PrintErrorMessages = false;
            GetTree().Root.AddChild(node: screen);
            await WaitUntil(() => !IsInstanceIdValid(id: id));
            Engine.PrintErrorMessages = true;
            if (canceled)
            {
                ExpectList(errors, [(int)Exact(Error.Canceled, Error.Skip)], "canceled: TransitionScreen");
            }
            else
            {
                ExpectList(errors, [(int)Exact(Error.NotStarted, Error.Skip)], "not started: TransitionScreen");
            }
        }
        Expect(IsInsideTree(), "canceled: the current scene stays");
        _finished++;
    }

    /// <summary>REQ-25.</summary>
    private async Task TestHttpServer()
    {
        if (!HttpServer.IsAvailable())
        {
            GD.Print("  SKIP  HTTPServer (no servers on this platform)");
            _finished++;
            return;
        }
        using var server = new HttpServer();
        ExpectError(server.Listen(port: 0), Error.Ok, "HTTPServer: listen() on a free port");
        ExpectError(Quietly(() => server.Listen(port: 0)), Exact(Error.AlreadyRunning, Error.AlreadyInUse), "HTTPServer: listen() twice");

        var responses = new List<HttpServerResponse>();
        server.AddRoute(method: HttpClient.Method.Get, pattern: "/", callable: Callable.From<HttpServerRequest, HttpServerResponse>((_, response) => responses.Add(response)));
        // Without its client, the server would close the connection.
        var clients = new List<StreamPeerTcp>();
        foreach (int count in new[] { 1, 2 })
        {
            var client = new StreamPeerTcp();
            clients.Add(client);
            client.ConnectToHost(host: "127.0.0.1", port: server.GetLocalPort());
            await WaitUntil(() => client.Poll() != Error.Ok || client.GetStatus() != StreamPeerSocket.Status.Connecting);
            client.PutData(data: Encoding.UTF8.GetBytes("GET / HTTP/1.1\r\nHost: localhost\r\n\r\n"));
            await WaitUntil(() => responses.Count == count);
        }
        if (ExpectEqual(responses.Count, 2, "HTTPServer: two requests wait for their answer"))
        {
            ExpectError(responses[0].SendText(statusCode: 200, text: "text"), Error.Ok, "HTTPServer: the first answer");
            ExpectError(responses[0].SendText(statusCode: 200, text: "text"), Exact(Error.AlreadyDone, Error.Unavailable), "HTTPServer: send_text() after the answer");
            ExpectError(Quietly(() => responses[0].SetHeader(name: "X-Test", value: "1")), Exact(Error.AlreadyDone, Error.AlreadyInUse), "HTTPServer: set_header() after the answer");
            server.Stop();
            ExpectError(responses[1].SendText(statusCode: 200, text: "text"), Exact(Error.Closed, Error.Unavailable), "HTTPServer: send_text() after stop()");
        }
        server.Stop();
        clients.ForEach(client => client.Dispose());
        _finished++;
    }

    /// <summary>REQ-25.</summary>
    private void TestDatabase()
    {
        using var db = new SQLiteDatabase();
        ExpectError(db.Open(path: Dir + "/items.db"), Error.Ok, "database: open a new one");
        ExpectError(db.Execute(sql: "CREATE TABLE items (id INTEGER)"), Error.Ok, "database: create a table");
        db.Close();
        ExpectError(db.Open(path: Dir + "/items.db", mode: SQLiteDatabase.OpenMode.ReadOnly), Error.Ok, "database: open it read-only");
        var rows = new Godot.Collections.Array { new Godot.Collections.Dictionary { ["id"] = 1 } };
        ExpectError(Quietly(() => SQLiteSerializer.SerializeToTable(db: db, table: "items", value: rows)), Exact(Error.ReadOnly, Error.FileCantWrite), "database: write to a read-only one");
        db.Close();
        _finished++;
    }

    /// <summary>REQ-1, REQ-8.</summary>
    private async Task TestFullDisk()
    {
        string folder = OS.GetEnvironment(variable: "GODOT_TEST_FULL_DISK");
        if (folder == "")
        {
            GD.Print("  SKIP  full disk (GODOT_TEST_FULL_DISK is not set)");
            _finished++;
            return;
        }
        // Random bytes stay large when they are compressed.
        using var crypto = new Crypto();
        byte[] data = crypto.GenerateRandomBytes(size: 8 * 1024 * 1024);
        string path = folder.PathJoin("specific_errors.bin");
        using (FileAccess file = FileAccess.Open(path: path, flags: FileAccess.ModeFlags.Write))
        {
            if (Expect(file != null, "full disk: the file opens"))
            {
                file.StoreBuffer(buffer: data);
                file.Flush();
                ExpectError(file.GetError(), Exact(Error.FileDiskFull, Error.FileCantWrite), "full disk: FileAccess after flush()");
            }
        }
        DirAccess.RemoveAbsolute(path: path);

        using var resource = new Resource();
        resource.SetMeta(name: "data", value: data);
        foreach (string extension in new[] { "tres", "res" })
        {
            path = folder.PathJoin("specific_errors." + extension);
            ExpectError(Quietly(() => ResourceSaver.Save(resource: resource, path: path)), Exact(Error.FileDiskFull, Error.CantCreate), $"full disk: ResourceSaver.save(), .{extension}");
            DirAccess.RemoveAbsolute(path: path);
        }
        foreach (ResourceSaver.SaverFlags flags in new[] { ResourceSaver.SaverFlags.None, ResourceSaver.SaverFlags.Compress })
        {
            SaveRequest request = ResourceSaver.SaveThreadedRequest(resource: resource, path: path, flags: flags);
            await WaitUntil(() => request.State != SaveRequest.StateEnum.Running);
            ExpectError(request.Result.Error, Exact(Error.FileDiskFull, Error.FileCantWrite), $"full disk: SaveRequest, {(flags == ResourceSaver.SaverFlags.None ? "plain" : "compressed")}");
            DirAccess.RemoveAbsolute(path: path);
        }
        _finished++;
    }

    /// <summary>The error that a function of the engine must give: <paramref name="specific"/> with the setting on, <paramref name="before"/> with it off.</summary>
    private Error Exact(Error specific, Error before) => _on ? specific : before;

    private static Error Own(Error error) => error;

    /// <summary>CraftItem() of the guide.</summary>
    private Error CraftItem()
    {
        if (!_recipeUnlocked)
        {
            return Error.Locked;
        }
        if (_wood < 3)
        {
            return Error.NotEnough;
        }
        if (_items.Count >= 10)
        {
            return Error.Full;
        }
        _wood -= 3;
        _items.Add(item: "chair");
        return Error.Ok;
    }

    private Error Craft(bool unlocked, int woodCount, int itemCount)
    {
        _recipeUnlocked = unlocked;
        _wood = woodCount;
        _items.Clear();
        _items.AddRange(Enumerable.Repeat("chair", itemCount));
        return CraftItem();
    }

    /// <summary>The caller of the guide. A switch needs constants, so it also shows that the new values are some.</summary>
    private static string Message(Error error)
    {
        switch (error)
        {
            case Error.Ok:
                return "You made a chair.";
            case Error.Locked:
                return "You do not know this recipe yet.";
            case Error.NotEnough:
                return "You need 3 wood.";
            case Error.Full:
                return "Your inventory is full.";
            default:
                return "That did not work.";
        }
    }

    private static Error OpenError(string path, FileAccess.ModeFlags mode)
    {
        using FileAccess file = FileAccess.Open(path: path, flags: mode);
        return file != null ? Error.Ok : FileAccess.GetOpenError();
    }

    private static Error LoadError(string fileName) => Quietly(() => ResourceLoader.LoadResult(path: Dir + "/" + fileName).Error);

    private static void Write(string path, string text)
    {
        using FileAccess file = FileAccess.Open(path: path, flags: FileAccess.ModeFlags.Write);
        file.StoreString(@string: text);
    }

    private void Protect(bool enabled)
    {
        if (_windows)
        {
            FileAccess.SetReadOnlyAttribute(file: Protected, ro: enabled);
        }
        else
        {
            const FileAccess.UnixPermissionFlags Read = FileAccess.UnixPermissionFlags.ReadOwner;
            FileAccess.SetUnixPermissions(file: Protected, permissions: enabled ? Read : Read | FileAccess.UnixPermissionFlags.WriteOwner);
        }
    }

    /// <summary>With everything in it. A run that was stopped can leave the protected file.</summary>
    private void RemoveFolder(string path)
    {
        if (!DirAccess.DirExistsAbsolute(path: path))
        {
            return;
        }
        if (FileAccess.FileExists(path: Protected))
        {
            Protect(false);
        }
        foreach (string fileName in DirAccess.GetFilesAt(path: path))
        {
            DirAccess.RemoveAbsolute(path: path + "/" + fileName);
        }
        foreach (string folderName in DirAccess.GetDirectoriesAt(path: path))
        {
            RemoveFolder(path + "/" + folderName);
        }
        DirAccess.RemoveAbsolute(path: path);
    }

    /// <summary>Ends after ten seconds at the latest, then the next check fails.</summary>
    private async Task WaitUntil(Func<bool> condition)
    {
        ulong end = Time.GetTicksMsec() + 10000;
        while (!condition() && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    /// <summary>For a call that reports an error on purpose. FAIL lines are errors too, so they are on again right after it.</summary>
    private static T Quietly<T>(Func<T> action)
    {
        Engine.PrintErrorMessages = false;
        try
        {
            return action();
        }
        finally
        {
            Engine.PrintErrorMessages = true;
        }
    }

    // Numbers, as in the output of Test.gd.
    private bool ExpectError(Error actual, Error expected, string message) => ExpectEqual((int)actual, (int)expected, message);

    private bool ExpectList(IEnumerable<int> actual, IEnumerable<int> expected, string message)
        => ExpectEqual($"[{string.Join(", ", actual)}]", $"[{string.Join(", ", expected)}]", message);
}
