using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;
using GodotDictionary = Godot.Collections.Dictionary;

namespace TruelyInteractive.SavedHttpResponses;

/// <summary>Full API test of Saved HTTP Responses (HttpResponse as a resource). Same tests as scripts/gd/Test.gd.
/// No real network: a loopback TcpServer answers every request with a fixed response.</summary>
public partial class Test : FeatureTest
{
    private const string TresPath = "user://saved_http_responses_check.tres";
    private const string ResPath = "user://saved_http_responses_check.res";
    private const string BrokenPath = "user://saved_http_responses_broken.tres";
    private const string MissingPath = "user://saved_http_responses_missing.tres";
    private const string ResponseBody = "{\"ok\":true,\"items\":[1,2]}";
    private const int MaxFrames = 600;

    private readonly TcpServer _server = new();
    private readonly List<byte> _buffer = [];
    private StreamPeerTcp _peer;
    private int _port;

    protected override async Task RunTests()
    {
        TestNewResponse();
        TestFillFromScript();
        TestDuplicate();
        TestErrorAnswers();
        TestSaveAndLoad();
        TestLoadAgain();
        _server.Listen(0, "127.0.0.1");
        _port = _server.GetLocalPort();
        await TestOldReadingCalls();
        await TestSameFunction();
        await TestRemoveSecretHeader();
        _server.Stop();
        TestMissingAndBrokenFile();
        foreach (string path in new[] { TresPath, ResPath, BrokenPath })
        {
            DirAccess.RemoveAbsolute(path);
        }
    }

    private void TestNewResponse()
    {
        var response = new HttpResponse();
        ExpectEqual(response.Result, HttpRequest.Result.Success, "a new response has Result.Success");
        ExpectEqual(response.StatusCode, 200, "a new response has status 200");
        ExpectEqual(response.Headers.Count, 0, "a new response has no headers");
        ExpectEqual(response.RawHeaders.Length, 0, "a new response has no header lines");
        ExpectEqual(response.Body.Length, 0, "a new response has an empty body");
        ExpectEqual(response.Text, "", "a new response has an empty text");
        Expect(response.Target == null, "a new response has no target");
        Expect(response.IsSuccess(), "a new response is a success");
        Expect(response.IsClass("Resource"), "a response is a Resource");
    }

    private void TestFillFromScript()
    {
        var response = new HttpResponse();
        response.Result = HttpRequest.Result.Timeout;
        response.StatusCode = 503;
        response.RawHeaders = ["Content-Type: text/plain"];
        response.Text = "hello";
        ExpectEqual(response.Result, HttpRequest.Result.Timeout, "Result can be set");
        ExpectEqual(response.StatusCode, 503, "StatusCode can be set");
        Expect(response.RawHeaders.SequenceEqual(new[] { "Content-Type: text/plain" }), "RawHeaders can be set");
        ExpectEqual(response.Headers.Count, 1, "Headers has one header");
        ExpectEqual((string)response.Headers["content-type"], "text/plain", "Headers follows RawHeaders");
        ExpectEqual(response.Text, "hello", "Text can be set");
        Expect(response.Body.SequenceEqual(Encoding.UTF8.GetBytes("hello")), "Body follows Text");

        response.Body = Encoding.UTF8.GetBytes("hi");
        ExpectEqual(response.Text, "hi", "Text follows Body");
        response.Headers = new GodotDictionary { { "X-Count", 3 } };
        ExpectEqual(response.GetHeader("x-count"), "3", "Headers can be set, a number becomes a text");
        response.SetHeader("Content-Type", "application/json");
        ExpectEqual(response.GetHeader("content-type"), "application/json", "SetHeader adds a header");
        response.RemoveHeader("CONTENT-TYPE");
        ExpectEqual(response.GetHeader("Content-Type", "none"), "none", "RemoveHeader removes a header without case");
    }

    private void TestDuplicate()
    {
        var response = new HttpResponse();
        response.StatusCode = 404;
        response.Text = "a";
        var copy = (HttpResponse)response.Duplicate();
        copy.Text = "b";
        Expect(copy != response, "Duplicate gives another object");
        ExpectEqual(copy.StatusCode, 404, "Duplicate keeps the status");
        ExpectEqual(copy.Text, "b", "the copy has its own text");
        ExpectEqual(response.Text, "a", "the original keeps its text");
    }

    private void TestErrorAnswers()
    {
        CheckErrorAnswer(HttpRequest.Result.CantConnect, 0, "no connection");
        CheckErrorAnswer(HttpRequest.Result.Timeout, 0, "time limit reached");
        CheckErrorAnswer(HttpRequest.Result.Success, 404, "404");
        CheckErrorAnswer(HttpRequest.Result.Success, 500, "500");
    }

    private void CheckErrorAnswer(HttpRequest.Result result, int statusCode, string title)
    {
        var response = new HttpResponse();
        response.Result = result;
        response.StatusCode = statusCode;
        Expect(!response.IsSuccess(), $"{title} is no success");
        HttpResponse loaded = SaveAndLoad(response, TresPath);
        Expect(!loaded.IsSuccess(), $"{title} is no success after loading");
        ExpectEqual(loaded.Result, result, $"{title} keeps the result");
        ExpectEqual(loaded.StatusCode, statusCode, $"{title} keeps the status");
    }

    private void TestSaveAndLoad()
    {
        string[] lines = ["Content-Type: application/json", "Set-Cookie: a=1", "set-cookie: b=2"];
        var response = new HttpResponse();
        response.StatusCode = 201;
        response.RawHeaders = lines;
        response.Text = "{\"ok\":true}";
        foreach (string path in new[] { TresPath, ResPath })
        {
            string extension = path.GetExtension();
            HttpResponse loaded = SaveAndLoad(response, path);
            Expect(ResourceLoader.Exists(path), $"{extension}: the file exists");
            ExpectEqual(loaded.Result, HttpRequest.Result.Success, $"{extension}: the same result");
            ExpectEqual(loaded.StatusCode, 201, $"{extension}: the same status");
            Expect(loaded.RawHeaders.SequenceEqual(lines), $"{extension}: the same header lines");
            ExpectEqual(loaded.GetHeader("Set-Cookie"), "a=1, b=2", $"{extension}: repeated headers are joined");
            Expect(loaded.Body.SequenceEqual(response.Body), $"{extension}: the same body");
            ExpectEqual((bool)loaded.GetJson().AsGodotDictionary()["ok"], true, $"{extension}: the body is still JSON");
        }
    }

    private void TestLoadAgain()
    {
        foreach (string path in new[] { TresPath, ResPath })
        {
            string extension = path.GetExtension();
            var oldAnswer = new HttpResponse();
            oldAnswer.StatusCode = 404;
            oldAnswer.RawHeaders = ["X-Old: 1"];
            oldAnswer.Text = "old";
            ExpectEqual(ResourceSaver.Save(oldAnswer, path), Error.Ok, $"{extension}: the old answer is saved");
            var cached = (HttpResponse)ResourceLoader.Load(path);
            ExpectEqual(cached.StatusCode, 404, $"{extension}: the old answer is loaded");
            ExpectEqual(ResourceSaver.Save(new HttpResponse(), path), Error.Ok, $"{extension}: the new answer is saved");
            var loaded = (HttpResponse)ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Replace);
            Expect(loaded == cached, $"{extension}: CacheMode.Replace updates the answer in memory");
            ExpectEqual(loaded.StatusCode, 200, $"{extension}: the old status is gone");
            ExpectEqual(loaded.RawHeaders.Length, 0, $"{extension}: the old headers are gone");
            ExpectEqual(loaded.Text, "", $"{extension}: the old body is gone");
        }
    }

    private async Task TestOldReadingCalls()
    {
        HttpResponse response = await Receive();
        ExpectEqual(response.Result, HttpRequest.Result.Success, "received: Result");
        ExpectEqual(response.StatusCode, 200, "received: StatusCode");
        Expect(response.IsSuccess(), "received: IsSuccess");
        ExpectEqual(response.GetHeader("X-Echo"), "yes", "received: GetHeader");
        ExpectEqual(response.GetHeader("X-Missing", "none"), "none", "received: GetHeader with a default");
        ExpectEqual((string)response.Headers["x-echo"], "yes", "received: Headers");
        Expect(response.RawHeaders.Contains("X-Echo: yes"), "received: RawHeaders");
        ExpectEqual(response.GetText(), ResponseBody, "received: GetText");
        Expect(response.Body.SequenceEqual(Encoding.UTF8.GetBytes(ResponseBody)), "received: Body");
        double[] items = response.GetJson().AsGodotDictionary()["items"].AsGodotArray<double>().ToArray();
        Expect(items.SequenceEqual(new[] { 1.0, 2.0 }), "received: GetJson");
        Expect(response.Target == null, "received: Request() has no target");
    }

    private async Task TestSameFunction()
    {
        string expected = "0 200 yes " + ResponseBody;
        HttpResponse received = await Receive();
        HttpResponse loaded = SaveAndLoad(received, TresPath);
        ExpectEqual(Describe(received), expected, "a function reads the received answer");
        ExpectEqual(Describe(loaded), expected, "the same function reads the loaded answer");
        ExpectEqual(received.GetClass(), "HTTPResponse", "the received answer is an HTTPResponse");
        ExpectEqual(loaded.GetClass(), "HTTPResponse", "the loaded answer is an HTTPResponse");
    }

    private async Task TestRemoveSecretHeader()
    {
        HttpResponse response = await Receive();
        response.Headers.Remove("set-cookie");
        ExpectEqual(response.GetHeader("Set-Cookie"), "session=abc", "Headers is a copy, Remove() changes nothing");
        response.RemoveHeader("Set-Cookie");
        ExpectEqual(response.GetHeader("Set-Cookie"), "", "RemoveHeader removes the secret");
        ExpectEqual(ResourceSaver.Save(response, TresPath), Error.Ok, "the answer without the secret is saved");
        string fileText = FileAccess.GetFileAsString(TresPath);
        Expect(!fileText.Contains("Set-Cookie"), "the file has no Set-Cookie");
        Expect(!fileText.Contains("session=abc"), "the file has no secret");
        Expect(fileText.Contains("X-Echo: yes"), "the file still has the other headers");
    }

    private void TestMissingAndBrokenFile()
    {
        Expect(!ResourceLoader.Exists(MissingPath), "the missing file does not exist");
        using (var file = FileAccess.Open(BrokenPath, FileAccess.ModeFlags.Write))
        {
            file.StoreString("this is no resource");
        }
        GD.Print("the next errors are expected (REQ-12)");
        Resource missing = ResourceLoader.Load(MissingPath, "", ResourceLoader.CacheMode.Ignore);
        Resource broken = ResourceLoader.Load(BrokenPath, "", ResourceLoader.CacheMode.Ignore);
        Expect(missing == null, "a missing file loads as null");
        Expect(broken == null, "a broken file loads as null");
    }

    private static string Describe(HttpResponse response)
    {
        return $"{(int)response.Result} {response.StatusCode} {response.GetHeader("X-Echo")} {response.GetText()}";
    }

    private HttpResponse SaveAndLoad(HttpResponse response, string path)
    {
        ExpectEqual(ResourceSaver.Save(response, path), Error.Ok, $"save as .{path.GetExtension()}");
        return (HttpResponse)ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Ignore);
    }

    private async Task<HttpResponse> Receive()
    {
        var http = new HttpRequest();
        AddChild(http);
        var responses = new List<HttpResponse>();
        http.ResponseReceived += responses.Add;
        http.Request($"http://127.0.0.1:{_port}/");
        for (int frames = 0; responses.Count == 0 && frames < MaxFrames; frames++)
        {
            PollServer();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        http.QueueFree();
        return responses[0];
    }

    /// <summary>Accepts a connection, reads one request without a body and answers it with a fixed response.</summary>
    private void PollServer()
    {
        if (_server.IsConnectionAvailable())
        {
            _peer = _server.TakeConnection();
            _buffer.Clear();
        }
        if (_peer == null)
        {
            return;
        }
        _peer.Poll();
        int available = _peer.GetAvailableBytes();
        if (available > 0)
        {
            _buffer.AddRange(_peer.GetData(available)[1].AsByteArray());
        }
        if (!Encoding.UTF8.GetString(_buffer.ToArray()).Contains("\r\n\r\n"))
        {
            return;
        }
        string[] lines =
        [
            "HTTP/1.1 200 OK",
            "Content-Type: application/json",
            "X-Echo: yes",
            "Date: Fri, 18 Dec 2026 19:04:11 GMT",
            "Set-Cookie: session=abc",
            $"Content-Length: {ResponseBody.Length}",
            "Connection: close",
            "",
            ResponseBody,
        ];
        _peer.PutData(Encoding.UTF8.GetBytes(string.Join("\r\n", lines)));
        _buffer.Clear();
        _peer = null;
    }
}
