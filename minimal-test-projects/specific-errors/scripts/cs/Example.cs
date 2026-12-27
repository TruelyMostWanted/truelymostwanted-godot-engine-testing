using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.SpecificErrors;

/// <summary>Minimal example of Specific errors: a crafting menu and a save menu with steps 1 and 3 to 6 of the wiki guide. Same as scripts/gd/Example.gd.</summary>
public partial class Example : Control
{
    private bool _recipeUnlocked;
    private int _wood;
    private Godot.Collections.Array<string> _items = new();

    private PanelContainer _craftFailed;
    private Label _message;
    private Button _craftClose;
    private PanelContainer _saveFailed;
    private Label _saveTitle;
    private Label _saveCause;
    private Button _tryAgain;
    private Button _saveClose;

    public override async void _Ready()
    {
        _craftFailed = GetNode<PanelContainer>(path: "CraftFailed");
        _message = GetNode<Label>(path: "CraftFailed/VBoxContainer/Cause");
        _craftClose = GetNode<Button>(path: "CraftFailed/VBoxContainer/Buttons/Close");
        _saveFailed = GetNode<PanelContainer>(path: "SaveFailed");
        _saveTitle = GetNode<Label>(path: "SaveFailed/VBoxContainer/Title");
        _saveCause = GetNode<Label>(path: "SaveFailed/VBoxContainer/Cause");
        _tryAgain = GetNode<Button>(path: "SaveFailed/VBoxContainer/Buttons/TryAgain");
        _saveClose = GetNode<Button>(path: "SaveFailed/VBoxContainer/Buttons/Close");
        _craftClose.Pressed += _craftFailed.Hide;
        _saveClose.Pressed += _saveFailed.Hide;
        _tryAgain.Pressed += OnSavePressed;
        CleanUp();  // A stopped run leaves its files.
        // 1. Return a fitting error from your own function
        await Craft();
        _recipeUnlocked = true;
        await Craft();
        _wood = 3;
        _items.Resize(newSize: 10);
        await Craft();
        _items.Clear();
        await Craft();
        // 3. to 5. Saving fails, because the file is protected. "Try again" works, because the protection is gone by then.
        SaveGame(text: "{}");
        ProtectSave(on: true);
        OnSavePressed();
        ProtectSave(on: false);
        await Closed(panel: _saveFailed);
        // 6. Load a save from a newer version
        WriteNewerSave();
        LoadNewerSave();
        await Closed(panel: _saveFailed);
        CleanUp();
        if (DisplayServer.GetName() == "headless")
        {
            GetTree().Quit();
        }
    }

    private async Task Craft()
    {
        OnCraftPressed();
        GD.Print(_message.Text);
        await Closed(panel: _craftFailed);
    }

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

    private void OnCraftPressed()
    {
        _craftFailed.Show();
        _craftClose.GrabFocus();
        Error error = CraftItem();
        switch (error)
        {
            case Error.Ok:
                _message.Text = "You made a chair.";
                _craftFailed.Hide();
                break;
            case Error.Locked:
                _message.Text = "You do not know this recipe yet.";
                break;
            case Error.NotEnough:
                _message.Text = "You need 3 wood.";
                break;
            case Error.Full:
                _message.Text = "Your inventory is full.";
                break;
            default:
                _message.Text = "That did not work.";
                GD.PushError($"Crafting failed: {error}");
                break;
        }
    }

    private Error SaveGame(string text)
    {
        using FileAccess file = FileAccess.Open(path: "user://save.json", flags: FileAccess.ModeFlags.Write);
        if (file == null)
        {
            return FileAccess.GetOpenError();
        }
        file.StoreString(@string: text);
        file.Flush();
        return file.GetError();
    }

    private void OnSavePressed()
    {
        Error error = SaveGame(text: "{}");
        if (error == Error.Ok)
        {
            _saveFailed.Hide();
            return;
        }
        ShowSaveFailed(title: "The game was not saved", error: error);
        if (GD.ErrorBase(error: error) == Error.FileCantWrite)
        {
            GD.Print("Writing failed.");  // Also for a full disk.
        }
    }

    private void LoadNewerSave()
    {
        // The engine prints why loading failed. Here that is expected, so it stays out of the output.
        Engine.PrintErrorMessages = false;
        ResourceLoadResult result = ResourceLoader.LoadResult(path: "user://save.tres");
        Engine.PrintErrorMessages = true;
        if (result.Error == Error.TooNew)
        {
            ShowSaveFailed(title: "The game was not loaded", error: result.Error);  // The file is fine, do not delete it.
        }
    }

    private void ShowSaveFailed(string title, Error error)
    {
        _saveTitle.Text = title;
        _saveCause.Text = Explain(error: error);
        GD.Print(_saveCause.Text);
        _tryAgain.Visible = error != Error.TooNew;  // Trying again does not help there.
        _saveFailed.Show();
        if (_tryAgain.Visible)
        {
            _tryAgain.GrabFocus();
        }
        else
        {
            _saveClose.GrabFocus();
        }
    }

    private string Explain(Error error)
    {
        switch (error)
        {
            case Error.FileDiskFull:
                return "The disk is full. Free some space and try again.";
            case Error.FileNoPermission:
                return "The game may not write to its folder.";
            case Error.FileAlreadyInUse:
                return "Another program uses the save file. Close it and try again.";
            case Error.TooNew:
                return "This save was made with a newer version of the game.";
            default:
                GD.PushError($"Saving failed: {error}");
                return "Saving failed.";
        }
    }

    // Waits until the player closes the panel. Without a window, the button with the focus is pressed instead.
    private async Task Closed(PanelContainer panel)
    {
        if (!panel.Visible)
        {
            return;
        }
        if (DisplayServer.GetName() == "headless")
        {
            GetViewport().GuiGetFocusOwner().CallDeferred(method: GodotObject.MethodName.EmitSignal, args: BaseButton.SignalName.Pressed);
        }
        await ToSignal(source: panel, signal: CanvasItem.SignalName.Hidden);
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);  // A panel shown again from inside its own signal stays empty.
    }

    private static void ProtectSave(bool on)
    {
        if (OS.GetName() == "Windows")
        {
            FileAccess.SetReadOnlyAttribute(file: "user://save.json", ro: on);
        }
        else if (on)
        {
            FileAccess.SetUnixPermissions(file: "user://save.json", permissions: FileAccess.UnixPermissionFlags.ReadOwner);
        }
        else
        {
            FileAccess.SetUnixPermissions(file: "user://save.json", permissions: FileAccess.UnixPermissionFlags.ReadOwner | FileAccess.UnixPermissionFlags.WriteOwner);
        }
    }

    private static void WriteNewerSave()
    {
        using FileAccess file = FileAccess.Open(path: "user://save.tres", flags: FileAccess.ModeFlags.Write);
        file.StoreString(@string: "[gd_resource type=\"Resource\" format=999]\n\n[resource]\n");
    }

    private static void CleanUp()
    {
        if (FileAccess.FileExists(path: "user://save.json"))
        {
            ProtectSave(on: false);
            DirAccess.RemoveAbsolute(path: "user://save.json");
        }
        if (FileAccess.FileExists(path: "user://save.tres"))
        {
            DirAccess.RemoveAbsolute(path: "user://save.tres");
        }
    }
}
