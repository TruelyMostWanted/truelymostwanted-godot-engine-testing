using Godot;

namespace TruelyInteractive.RecordClips;

/// <summary>Example of Record clips: the jump game records itself, steps 1 to 6 of the wiki guide. Same as scripts/gd/Example.gd.</summary>
/// <remarks>Step 1: the action record_clip is in the Input Map. Step 2: the game is in Game/View, so the bar is not in the clip.</remarks>
public partial class Example : VBoxContainer
{
    // Step 3: show what happens.
    private Label _status;
    private Button _showButton;
    private Button _downloadButton;
    private Button _recordButton;
    private string _clipPath = "";

    public override void _Ready()
    {
        _status = GetNode<Label>(path: "Bar/Status");
        _showButton = GetNode<Button>(path: "Bar/Show");
        _recordButton = GetNode<Button>(path: "Bar/Record");
        _downloadButton = GetNode<Button>(path: "Bar/Download");
        _status.Text = "Press R to record";
        _showButton.Hide();
        _downloadButton.Hide();
        _showButton.Pressed += OnShowPressed;
        _downloadButton.Pressed += OnDownloadPressed;
        _recordButton.Pressed += OnRecordPressed;
        ClipRecorderServer.StateChanged += OnStateChanged;
        ClipRecorderServer.RecordingSaved += OnRecordingSaved;
        ClipRecorderServer.RecordingFailed += OnRecordingFailed;
        // Step 5: show every saved clip.
        ClipRecorderServer.RecordingSaved += ShowClip;
        // As in the mockup: the text of a failed clip is red.
        ClipRecorderServer.RecordingFailed += ColorFailedText;
        ClipRecorderServer.StateChanged += ClearLastClip;
        // A headless run has no picture, so nothing can be recorded: print how things are and end.
        if (DisplayServer.GetName() == "headless")
        {
            PrintWithoutPicture();
            GetTree().Quit();
        }
    }

    public override void _ExitTree()
    {
        ClipRecorderServer.StateChanged -= OnStateChanged;
        ClipRecorderServer.RecordingSaved -= OnRecordingSaved;
        ClipRecorderServer.RecordingFailed -= OnRecordingFailed;
        ClipRecorderServer.RecordingSaved -= ShowClip;
        ClipRecorderServer.RecordingFailed -= ColorFailedText;
        ClipRecorderServer.StateChanged -= ClearLastClip;
    }

    // Step 1: record with one key.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(action: "record_clip"))
        {
            OnRecordPressed();
        }
    }

    public override void _Process(double delta)
    {
        if (ClipRecorderServer.IsRecording())
        {
            int seconds = (int)ClipRecorderServer.GetRecordingLength();
            _status.Text = $"Recording {seconds / 60}:{seconds % 60:00}";
        }
    }

    private void OnRecordPressed()
    {
        if (ClipRecorderServer.IsRecording())
        {
            ClipRecorderServer.StopRecording();
            return;
        }
        _showButton.Hide();
        _downloadButton.Hide();
        // Step 2: only the game. A browser records no SubViewport as WebM, so the web starts the GIF of step 4.
        Error error = OS.HasFeature(tagName: "web")
            ? StartChatGif()
            : ClipRecorderServer.StartRecording(viewport: GetNode<SubViewport>(path: "Game/View"));
        if (error != Error.Ok)
        {
            _status.Text = "No clip possible";
        }
    }

    private void OnStateChanged(ClipRecorderServer.State state)
    {
        _recordButton.Disabled = state == ClipRecorderServer.State.Saving;
        _recordButton.Text = state == ClipRecorderServer.State.Recording ? "Stop" : "Record";
        if (state == ClipRecorderServer.State.Saving)
        {
            _status.Text = "Saving clip...";
        }
    }

    private void OnRecordingSaved(string path)
    {
        _clipPath = path;
        _status.Text = "Clip saved";
        _showButton.Visible = !OS.HasFeature(tagName: "web");
        _downloadButton.Visible = OS.HasFeature(tagName: "web");
    }

    private void OnRecordingFailed(string path, Error error)
    {
        _status.Text = "No clip: " + error;
    }

    private void OnShowPressed()
    {
        OS.ShellShowInFileManager(fileOrDirPath: ProjectSettings.GlobalizePath(path: _clipPath));
    }

    // Step 4: a small GIF for the chat.
    private Error StartChatGif()
    {
        var chatGif = GD.Load<ClipRecordingOptions>(path: "res://record-clips/resources/chat_gif.tres");
        return ClipRecorderServer.StartRecording(viewport: GetNode<SubViewport>(path: "Game/View"), options: chatGif);
    }

    // Step 5: show the clip in the game.
    private void ShowClip(string path)
    {
        if (path.GetExtension() == "gif")
        {
            AnimatedImage image = AnimatedImage.LoadFromFile(path: path);
            GetNode<TextureRect>(path: "Preview").Texture = AnimatedImageTexture.CreateFromAnimatedImage(animatedImage: image);
        }
        else
        {
            var player = GetNode<VideoStreamPlayer>(path: "Player");
            player.Stream = GD.Load<VideoStream>(path: path);
            player.Play();
        }
    }

    // Step 6: in a web export.
    private void OnDownloadPressed()
    {
        byte[] bytes = FileAccess.GetFileAsBytes(path: _clipPath);
        JavaScriptBridge.DownloadBuffer(buffer: bytes, name: _clipPath.GetFile());
    }

    private void PrintWithoutPicture()
    {
        GD.Print("Ready: ", ClipRecorderServer.GetState() == ClipRecorderServer.State.Idle);
        GD.Print("Next clip: ", ClipRecorderServer.MakeRecordingPath(format: ClipRecordingOptions.FormatEnum.Webm));
        var chatGif = GD.Load<ClipRecordingOptions>(path: "res://record-clips/resources/chat_gif.tres");
        GD.Print("chat_gif.tres is a GIF: ", chatGif.Format == ClipRecordingOptions.FormatEnum.Gif);
    }

    private void ColorFailedText(string path, Error error)
    {
        _status.AddThemeColorOverride(name: "font_color", color: new Color("ff9d9d"));
    }

    // A new clip takes the red color and the preview of the last one away.
    private void ClearLastClip(ClipRecorderServer.State state)
    {
        if (state == ClipRecorderServer.State.Recording)
        {
            _status.RemoveThemeColorOverride(name: "font_color");
            GetNode<TextureRect>(path: "Preview").Texture = null;
            GetNode<VideoStreamPlayer>(path: "Player").Stream = null;
        }
    }
}
