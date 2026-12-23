using Godot;

namespace TruelyInteractive.SavedHttpResponses;

/// <summary>Minimal example of Saved HTTP Responses: the leaderboard of the wiki guide in four states. Same as scripts/gd/Example.gd.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Saved-HTTP-Responses</summary>
/// <remarks>Nothing is sent over the network: every answer is handed in through the signal of the HttpRequest node.</remarks>
public partial class Example : Node
{
    public override void _Ready()
    {
        // True from the second run on. On the web also after a reload of the page.
        bool saved = ResourceLoader.Exists(path: "user://leaderboard.tres");
        GD.Print("Saved board at start: ", saved ? "true" : "false");

        // Write an answer by hand: take a copy, so the sample file stays as it is.
        var sample = GD.Load<HttpResponse>(path: "res://saved-http-responses/resources/board.tres");
        var board = (HttpResponse)sample.Duplicate();

        // Test an error.
        var serverDown = new HttpResponse();
        serverDown.Result = HttpRequest.Result.CantConnect;
        serverDown.StatusCode = 0;

        var notFound = new HttpResponse();
        notFound.StatusCode = 404;
        notFound.SetHeader(name: "Content-Type", value: "application/json");
        notFound.Text = "{\"error\": \"no such board\"}";

        ShowState(title: "Offline at start", response: serverDown);
        ShowState(title: "Online", response: board);
        ShowState(title: "Offline, saved", response: serverDown);
        ShowState(title: "Not found", response: notFound);
        GetTree().Quit();
    }

    private void ShowState(string title, HttpResponse response)
    {
        var scene = GD.Load<PackedScene>(path: "res://saved-http-responses/scenes/leaderboard_cs.tscn");
        Node leaderboard = scene.Instantiate();
        AddChild(node: leaderboard);
        leaderboard.GetNode(path: "HTTPRequest").EmitSignal(HttpRequest.SignalName.ResponseReceived, response);
        int rows = leaderboard.GetNode(path: "Players").GetChildCount();
        GD.Print(title, ": ", rows, " rows, hint: ", leaderboard.GetNode<Label>(path: "Hint").Text);
        leaderboard.Free();
    }
}
