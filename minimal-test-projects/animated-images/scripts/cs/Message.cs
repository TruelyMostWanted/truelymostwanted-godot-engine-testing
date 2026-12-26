using Godot;

namespace TruelyInteractive.AnimatedImages;

/// <summary>One message of the chat: the example of the wiki guide. Same as scripts/gd/Message.gd.</summary>
public partial class Message : HBoxContainer
{
    public override void _Ready() => GetNode<HttpRequest>(path: "Request").RequestCompleted += OnRequestCompleted;

    private void OnRequestCompleted(long result, long code, string[] headers, byte[] body)
    {
        AnimatedImage emote = AnimatedImage.LoadFromBuffer(buffer: body);
        if (emote == null)
        {
            GetNode<Label>(path: "Text").Text = "This picture cannot be shown.";
            return;
        }
        GetNode<TextureRect>(path: "Emote").Texture = AnimatedImageTexture.CreateFromAnimatedImage(animatedImage: emote);
    }
}
