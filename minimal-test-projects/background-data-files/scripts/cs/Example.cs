using Godot;

namespace TruelyInteractive.BackgroundDataFiles;

/// <summary>
/// Minimal example of Background Data Files: the snippets of the wiki guide, in order, on a loading screen and in a shop.
/// Headless it runs every step once and quits, with a window it stays open. Same as scripts/gd/Example.gd.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Background-Data-Files
/// </summary>
public partial class Example : VBoxContainer
{
    private const string ItemsPath = "user://items.json";
    private const int Count = 100000;

    // 1. Load with a progress bar

    private Godot.Collections.Array<Item> _items = new();
    private LoadRequest _request;

    private void LoadItems()
    {
        _request = JsonDeserializer.RequestDeserializeFromFileInto(path: "user://items.json", target: _items);
        _request.Changed += () => GetNode<ProgressBar>(path: "Bar").Value = _request.GetRatio();
        _request.Finished += OnLoaded;
        _request.Failed += OnFailed;
    }

    // 2. Show an error

    private void OnFailed(Error error)
    {
        DataResult result = _request.GetResult();
        GetNode<Label>(path: "Message").Text = $"Line {result.GetErrorLine()}: {result.GetErrorMessage()}";
    }

    // 3. Cancel

    private void OnCancelPressed()
    {
        _request.Cancel();
        GetNode<ProgressBar>(path: "Bar").Hide();
    }

    // 4. Finish sooner behind a loading screen

    private void HurryLoad()
    {
        _request.FrameBudgetMsec = 30;
    }

    // 5. Save while the game goes on

    private void SaveItems()
    {
        LoadRequest save = JsonSerializer.RequestSerializeToFile(path: "user://items.json", value: _items);
        var saving = GetNode<Control>(path: "Saving");
        saving.Show();
        save.Finished += saving.Hide;
        save.Failed += error => GetNode<Label>(path: "Message").Text = save.GetResult().GetErrorMessage();
        // Not in the guide: the percentage on the saving sign.
        save.Changed += () => GetNode<Label>(path: "Saving").Text = $"Saving... {Mathf.RoundToInt(save.GetRatio() * 100)} %";
    }

    // The screens around the snippets

    public override void _Ready()
    {
        // The names and the sign look like buttons that cannot be pressed.
        StyleBox box = GetNode<Button>("Cancel").GetThemeStylebox("normal");
        foreach (string path in new[] { "Shop/Sword", "Shop/Shield", "Saving" })
        {
            GetNode<Label>(path).AddThemeStyleboxOverride("normal", box);
        }
        GetNode<ProgressBar>("Bar").ValueChanged += value => GetNode<Label>("Bar/Percent").Text = $"{Mathf.RoundToInt(value * 100)} %";
        GetNode<Button>("Cancel").Pressed += OnCancelPressed;
        GetNode<Button>("Cancel").Pressed += () => ShowScreen("", false, "No items loaded", GetNode<Button>("Load"));
        GetNode<Button>("Cancel").Pressed += () => GetNode<Button>("Load").GrabFocus();
        GetNode<Button>("Retry").Pressed += StartLoad;
        GetNode<Button>("Load").Pressed += StartLoad;
        GetNode<Button>("Shop/Buy").Pressed += Buy;
        WriteItems();
        StartLoad();
        if (DisplayServer.GetName() == "headless")
        {
            RunEveryStep();
        }
    }

    /// <summary>Shows the parts of one screen. The message is the grey text, the button the one below, if any.</summary>
    private void ShowScreen(string title, bool loading, string message, Button button = null)
    {
        GetNode<Label>("Title").Text = title;
        GetNode<Label>("Title").Visible = title.Length > 0;
        GetNode<ProgressBar>("Bar").Visible = loading;
        GetNode<Button>("Cancel").Visible = loading;
        GetNode<Label>("Message").Text = message;
        GetNode<Label>("Message").Visible = !loading;
        GetNode<Button>("Retry").Visible = button == GetNode<Button>("Retry");
        GetNode<Button>("Load").Visible = button == GetNode<Button>("Load");
        GetNode<Control>("Shop").Hide();
    }

    private void StartLoad()
    {
        ShowScreen("Filling the shop", true, "");
        GetNode<ProgressBar>("Bar").Value = 0.0;
        LoadItems();
        HurryLoad();
        // After OnFailed() of the guide, which fills the message.
        _request.Failed += _ => ShowScreen("The shop could not be loaded.", false, GetNode<Label>("Message").Text, GetNode<Button>("Retry"));
    }

    private void OnLoaded()
    {
        ShowScreen("", false, "");
        GetNode<Control>("Shop").Show();
        ShowPrices();
    }

    private void ShowPrices()
    {
        GetNode<Label>("Shop/Sword").Text = $"{_items[0].Name}  {_items[0].Price}";
        GetNode<Label>("Shop/Shield").Text = $"{_items[1].Name}  {_items[1].Price}";
    }

    /// <summary>A sale: the shield gets dearer, and the shop is saved.</summary>
    private void Buy()
    {
        _items[1].Price += 10;
        ShowPrices();
        GetNode<Label>("Saving").Text = "Saving... 0 %";
        SaveItems();
    }

    private static void WriteItems()
    {
        var records = new Godot.Collections.Array();
        for (int id = 1; id <= Count; id++)
        {
            records.Add(new Godot.Collections.Dictionary { ["id"] = id, ["name"] = $"Item {id}", ["price"] = id % 100 });
        }
        records[0] = new Godot.Collections.Dictionary { ["id"] = 1, ["name"] = "Sword", ["price"] = 12 };
        records[1] = new Godot.Collections.Dictionary { ["id"] = 2, ["name"] = "Shield", ["price"] = 9 };
        JsonSerializer.SerializeToFile(ItemsPath, records);
    }

    /// <summary>Headless: an error, a cancel, a full load and a sale.</summary>
    private async void RunEveryStep()
    {
        // The third line of this file is broken.
        _request.Cancel();
        using (var file = FileAccess.Open(ItemsPath, FileAccess.ModeFlags.Write))
        {
            file.StoreString("[\n{ \"id\": 1 },\n{ \"id\": }\n]");
        }
        StartLoad();
        await ToSignal(_request, LoadRequest.SignalName.Failed);
        GD.Print(GetNode<Label>("Title").Text, " ", GetNode<Label>("Message").Text);
        WriteItems();
        GetNode<Button>("Retry").EmitSignal(BaseButton.SignalName.Pressed);
        GetNode<Button>("Cancel").EmitSignal(BaseButton.SignalName.Pressed);
        GD.Print(GetNode<Label>("Message").Text, ": ", _items.Count, " items");
        GetNode<Button>("Load").EmitSignal(BaseButton.SignalName.Pressed);
        await ToSignal(_request, LoadRequest.SignalName.Finished);
        GD.Print("Loaded: ", _items.Count, " items");
        GetNode<Button>("Shop/Buy").EmitSignal(BaseButton.SignalName.Pressed);
        await ToSignal(GetNode<Label>("Saving"), CanvasItem.SignalName.Hidden);
        GD.Print("Saved: ", GetNode<Label>("Shop/Shield").Text);
        GetTree().Quit();
    }
}
