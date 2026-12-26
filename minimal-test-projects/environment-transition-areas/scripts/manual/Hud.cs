using System.Globalization;
using System.Threading.Tasks;
using Godot;

namespace TruelyInteractive.EnvironmentTransitionAreas;

/// <summary>Shows the chosen seconds, what changes into what, and how far it is.</summary>
public partial class Hud : CanvasLayer
{
    private static readonly Color Chosen = new(r: 1.0f, g: 0.78f, b: 0.36f);
    private static readonly Color NotChosen = new(r: 0.75f, g: 0.78f, b: 0.84f, a: 0.75f);

    private Label _looks;
    private Label _time;
    private ProgressBar _bar;
    private Label _cause;

    public override void _Ready()
    {
        _looks = GetNode<Label>(path: "Change/Lines/Top/Looks");
        _time = GetNode<Label>(path: "Change/Lines/Top/Time");
        _bar = GetNode<ProgressBar>(path: "Change/Lines/Bar");
        _cause = GetNode<Label>(path: "Change/Lines/Cause");
        ShowTour(isOn: false);
    }

    public void ShowChoice(int index)
    {
        for (int i = 0; i < 3; i++)
        {
            GetNode("Seconds").GetChild<Control>(idx: i).Modulate = i == index ? Chosen : NotChosen;
        }
    }

    /// <summary>No change runs.</summary>
    public void ShowLook(string title)
    {
        _looks.Text = title;
        _time.Text = "";
        _bar.Value = 0.0;
        _cause.Text = "Space starts the next change, the forest at the end of the road starts one too";
    }

    public void ShowChange(string from, string to, string cause)
    {
        _looks.Text = $"{from}  →  {to}";
        _cause.Text = cause;
    }

    public void ShowProgress(float elapsed, float duration)
    {
        _time.Text = string.Create(provider: CultureInfo.InvariantCulture, handler: $"{elapsed:F1} / {duration:F0} s");
        _bar.Value = elapsed / duration;
    }

    public void ShowTour(bool isOn)
    {
        GetNode<Control>(path: "Tour").Visible = isOn;
    }

    /// <summary>1 is black, 0 is clear.</summary>
    public async Task Fade(float alpha)
    {
        Tween tween = CreateTween();
        tween.TweenProperty(@object: GetNode(path: "Fade"), property: "color:a", finalVal: alpha, duration: 0.5);
        await ToSignal(source: tween, signal: Tween.SignalName.Finished);
    }
}
