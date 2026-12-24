// QuestStepCs.cs
using Godot;

/// <summary>A step of a quest. It waits until the game continues through one of its exits.</summary>
[Tool]
[GlobalClass]
public partial class QuestStepCs : FlowNode
{
    private string[] _exits = ["done"];

    [Export] public string Text { get; set; } = "";

    [Export]
    public string[] Exits
    {
        get => _exits;
        set
        {
            _exits = value;
            NotifyPortsChanged();
        }
    }

    public override string _GetTitle() => Text;

    public override Godot.Collections.Array<FlowPort> _GetInputPorts() => [CreatePort(name: "in")];

    public override Godot.Collections.Array<FlowPort> _GetOutputPorts()
    {
        var ports = new Godot.Collections.Array<FlowPort>();
        foreach (string exit in Exits)
        {
            ports.Add(item: CreatePort(name: exit));
        }
        return ports;
    }

    public override FlowGraphPlayback.EnterResult _Enter(FlowGraphPlayback playback) => FlowGraphPlayback.EnterResult.Wait;

    private static FlowPort CreatePort(string name)
    {
        return new FlowPort { Name = name, Kind = FlowPort.PortKind.Flow };
    }
}
