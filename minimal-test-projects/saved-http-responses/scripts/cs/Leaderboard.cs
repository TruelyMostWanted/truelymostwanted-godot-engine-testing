using Godot;

namespace TruelyInteractive.SavedHttpResponses;

/// <summary>The leaderboard of the wiki guide: shows an answer of the server, saves it, and shows the saved one when no answer comes.</summary>
public partial class Leaderboard : Control
{
    private const string SavedPath = "user://leaderboard.tres";

    public override void _Ready()
    {
        var http = GetNode<HttpRequest>(path: "HTTPRequest");
        http.ResponseReceived += OnResponseReceived;
        // http.Request(url: "https://example.com/api/leaderboard");
    }

    private void ShowBoard(HttpResponse response)
    {
        var data = response.GetJson().AsGodotDictionary();
        foreach (Variant entry in data["players"].AsGodotArray())
        {
            var player = entry.AsGodotDictionary();
            var row = new HBoxContainer();
            var nameLabel = new Label { Text = player["name"].AsString(), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(node: nameLabel);
            var scoreLabel = new Label { Text = player["score"].AsInt32().ToString() };
            row.AddChild(node: scoreLabel);
            GetNode(path: "Players").AddChild(node: row);
        }
    }

    private void OnResponseReceived(HttpResponse response)
    {
        if (response.IsSuccess())
        {
            ShowBoard(response: response);
            response.RemoveHeader(name: "Set-Cookie");
            Error error = ResourceSaver.Save(resource: response, path: SavedPath);
            if (error != Error.Ok)
            {
                GD.PushWarning("Leaderboard not saved: ", error);
            }
        }
        else
        {
            ShowSavedBoard();
        }
    }

    private void ShowSavedBoard()
    {
        var hint = GetNode<Label>(path: "Hint");
        if (!ResourceLoader.Exists(path: SavedPath))
        {
            hint.Text = "No connection. Play online once to see the board.";
            return;
        }
        var saved = ResourceLoader.Load(path: SavedPath) as HttpResponse;
        if (saved == null)
        {
            hint.Text = "The saved board is broken.";
            return;
        }
        ShowBoard(response: saved);
        hint.Text = "No connection. Board from " + saved.GetHeader(name: "Date", @default: "an earlier day");
    }
}
