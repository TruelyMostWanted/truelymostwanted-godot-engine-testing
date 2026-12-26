using System;
using Godot;

namespace TruelyInteractive.SetCachedMethods;

/// <summary>PLAY-0, a playtest in the running game: of two slots, only the one whose icon is in memory shows it.</summary>
public partial class PlayCheck : Node
{
    private const string Sword = "user://icons/sword.png";
    private const string Shield = "user://icons/shield.png";

    public override async void _Ready()
    {
        DirAccess.MakeDirRecursiveAbsolute(path: "user://icons");
        bool saved = MakeImage(size: 64, color: Colors.Blue).SavePng(path: Sword) == Error.Ok;
        saved &= MakeImage(size: 64, color: Colors.Red).SavePng(path: Shield) == Error.Ok;
        var placeholder = ImageTexture.CreateFromImage(image: MakeImage(size: 16, color: Colors.White));
        var swordSlot = GetNode<InventorySlot>(path: "SwordSlot");
        var shieldSlot = GetNode<InventorySlot>(path: "ShieldSlot");
        var swordIcon = swordSlot.GetNode<TextureRect>(path: "Icon");
        var shieldIcon = shieldSlot.GetNode<TextureRect>(path: "Icon");
        swordSlot.Placeholder = placeholder;
        swordIcon.Texture = placeholder;
        shieldSlot.Placeholder = placeholder;
        shieldIcon.Texture = placeholder;
        var sword = GD.Load<Texture2D>(path: Sword); // Held until the end, so it stays in memory.
        await ToSignal(source: GetTree(), signal: SceneTree.SignalName.ProcessFrame);

        ulong frame = Engine.GetProcessFrames();
        swordSlot.ShowItem(iconPath: Sword);
        shieldSlot.ShowItem(iconPath: Shield);

        bool swordShown = Shows(icon: swordIcon, size: 64, color: Colors.Blue) && swordIcon.Texture == sword;
        bool shieldWaits = Shows(icon: shieldIcon, size: 16, color: Colors.White) && !ResourceLoader.HasCached(path: Shield);
        bool sameFrame = Engine.GetProcessFrames() == frame;
        bool passed = saved && swordShown && shieldWaits && sameFrame;
        GD.Print($"{(passed ? "PASS" : "FAIL")} [PLAY-0] loaded_icon_shows_at_once (C#): sword shown {swordShown}, shield waits {shieldWaits}, same frame {sameFrame}");
        GC.KeepAlive(sword);
        GetTree().Quit(exitCode: passed ? 0 : 1);
    }

    private static Image MakeImage(int size, Color color)
    {
        Image image = Image.CreateEmpty(width: size, height: size, useMipmaps: false, format: Image.Format.Rgba8);
        image.Fill(color: color);
        return image;
    }

    private static bool Shows(TextureRect icon, int size, Color color) =>
        icon.Texture.GetSize() == new Vector2(x: size, y: size)
        && icon.Texture.GetImage().GetPixel(x: 8, y: 8).IsEqualApprox(color);
}
