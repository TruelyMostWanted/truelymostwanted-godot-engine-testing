using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.NodeTags;

/// <summary>
/// Full API test of Node Tags. Same tests as scripts/gd/Test.gd.
/// The tag names are in project.godot: enemy (1), flying (2), burning (4), boss (8).
/// TestWrongNames() prints four expected errors.
/// </summary>
public partial class Test : FeatureTest
{
    private const string OldScene = "[gd_scene format=3]\n\n[node name=\"Old\" type=\"Node\"]\n\n[node name=\"Child\" type=\"Node\" parent=\".\"]\n";

    /// <summary>Set to 6 in test_cs.tscn.</summary>
    [Export(PropertyHint.LayersNodeTags)] public ulong Targets { get; set; }

    /// <summary>Collects the messages of the errors and warnings, from any thread.</summary>
    private partial class ErrorCatcher : Logger
    {
        public List<string> Messages { get; } = new();

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (Messages)
            {
                Messages.Add(rationale);
            }
        }
    }

    /// <summary>A script with its own names must still load (REQ-12).</summary>
    private partial class OwnTags : CharacterBody2D
    {
        public List<string> Tags { get; } = new();

        public bool HasTag(string tag) => Tags.Contains(tag);

        public void AddTag(string tag) => Tags.Add(tag);
    }

    protected override Task RunTests()
    {
        TestOneTag();
        TestMasksAndNames();
        TestLists();
        TestInspectorField();
        TestSaveAndLoad();
        TestOldScene();
        TestOwnNames();
        TestWrongNames();
        return Task.CompletedTask;
    }

    private void TestOneTag()
    {
        var node = new Node();
        ExpectEqual(node.NodeTags, 0UL, "a new node has no tags");
        node.SetNodeTag(name: "enemy", enabled: true);
        node.SetNodeTag(name: "flying", enabled: true);
        ExpectEqual(node.NodeTags, 3UL, "SetNodeTag adds a tag and keeps the others");
        Expect(node.HasNodeTag(name: "flying") && !node.HasNodeTag(name: "boss"), "HasNodeTag");
        node.SetNodeTag(name: "flying", enabled: true);
        node.SetNodeTag(name: "boss", enabled: false);
        ExpectEqual(node.NodeTags, 3UL, "adding twice or removing a missing tag does nothing");
        node.SetNodeTag(name: "flying", enabled: false);
        ExpectEqual(node.NodeTags, 1UL, "SetNodeTag removes only this tag");
        var child = new Node();
        node.AddChild(child);
        ExpectEqual(child.NodeTags, 0UL, "a child has no tags of its parent");
        node.Free();
    }

    private void TestMasksAndNames()
    {
        ExpectEqual(Node.GetNodeTagMask(names: new[] { "flying", "burning" }), 6UL, "GetNodeTagMask");
        ExpectEqual(Node.GetNodeTagMask(names: System.Array.Empty<string>()), 0UL, "GetNodeTagMask of no names");
        ExpectEqual(Join(Node.GetNodeTagNames(mask: 3UL)), "enemy,flying", "GetNodeTagNames");
        ExpectEqual(Node.GetNodeTagNames(mask: 0UL).Length, 0, "GetNodeTagNames of 0");

        var node = new Node { NodeTags = 3UL };
        Expect(node.HasAnyNodeTag(mask: 6UL), "HasAnyNodeTag: one of the tags is enough");
        Expect(!node.HasAllNodeTags(mask: 6UL), "HasAllNodeTags: every tag is needed");
        Expect(node.HasAllNodeTags(mask: 2UL), "HasAllNodeTags: more tags are allowed");
        Expect(!node.HasAnyNodeTag(mask: 0UL) && !node.HasAllNodeTags(mask: 0UL), "no tag chosen matches nothing");

        // A save game stores names.
        var saved = new Godot.Collections.Dictionary { ["tags"] = Node.GetNodeTagNames(mask: 5UL) };
        var data = Json.ParseString(jsonString: Json.Stringify(data: saved)).AsGodotDictionary();
        node.NodeTags = 0;
        foreach (string tag in data["tags"].AsStringArray())
        {
            node.SetNodeTag(name: tag, enabled: true);
        }
        ExpectEqual(node.NodeTags, 5UL, "tags come back from a save game");
        node.Free();
    }

    private void TestLists()
    {
        Node first = AddNode(parent: this, name: "First", tags: 0UL);
        Node inner = AddNode(parent: first, name: "Inner", tags: 0UL);
        Node second = AddNode(parent: this, name: "Second", tags: 0UL);
        var outside = new Node { NodeTags = 6UL };
        // Tagged from bottom to top: the list still goes from top to bottom.
        second.NodeTags = 6UL;
        inner.NodeTags = 4UL;
        first.NodeTags = 2UL;

        ExpectEqual(Names(GetTree().GetNodesWithAnyTag(mask: 6UL)), "First,Inner,Second", "GetNodesWithAnyTag, without nodes outside the tree");
        ExpectEqual(Names(GetTree().GetNodesWithAllTags(mask: 6UL)), "Second", "GetNodesWithAllTags");
        Expect(GetTree().GetNodesWithAnyTag(mask: 0UL).Count == 0 && GetTree().GetNodesWithAllTags(mask: 0UL).Count == 0, "no tag chosen lists nothing");
        ExpectEqual(GetTree().GetNodesWithAnyTag(mask: 8UL).Count, 0, "no node has the tag");

        inner.SetNodeTag(name: "burning", enabled: false);
        inner.SetNodeTag(name: "boss", enabled: true);
        Expect(inner.HasNodeTag(name: "boss"), "the next check knows the change");
        ExpectEqual(Names(GetTree().GetNodesWithAnyTag(mask: 8UL)), "Inner", "the next list knows the change");
        RemoveChild(second);
        ExpectEqual(Names(GetTree().GetNodesWithAnyTag(mask: 6UL)), "First", "a removed node is missing");
        AddChild(second);
        ExpectEqual(Names(GetTree().GetNodesWithAnyTag(mask: 14UL)), "First,Inner,Second", "an added node is listed at the end");
        MoveChild(second, first.GetIndex());
        ExpectEqual(Names(GetTree().GetNodesWithAnyTag(mask: 14UL)), "Second,First,Inner", "a moved node is listed at its new place");

        // From the bottom: freeing First would free Inner too.
        foreach (Node node in Enumerable.Reverse(source: GetTree().GetNodesWithAnyTag(mask: 14UL)))
        {
            node.SetNodeTag(name: "flying", enabled: false);
            node.Free();
        }
        ExpectEqual(GetTree().GetNodesWithAnyTag(mask: 14UL).Count, 0, "tags change and nodes are freed while walking the list");
        outside.Free();
    }

    private void TestInspectorField()
    {
        ExpectEqual(Targets, 6UL, "the field of my script comes from the scene");
        long hint = -1;
        foreach (Godot.Collections.Dictionary property in GetPropertyList())
        {
            if (property["name"].AsString() == nameof(Targets))
            {
                hint = property["hint"].AsInt64();
            }
        }
        ExpectEqual(hint, (long)PropertyHint.LayersNodeTags, "the field of my script has the grid of the node tags");
    }

    private void TestSaveAndLoad()
    {
        var root = new Node { Name = "Root" };
        Node bat = AddNode(parent: root, name: "Bat", tags: 3UL);
        Node last = AddNode(parent: root, name: "Last", tags: 1UL << 63);
        bat.Owner = root;
        last.Owner = root;
        const string path = "user://node_tags_saved.tscn";
        var scene = new PackedScene();
        ExpectEqual(scene.Pack(path: root), Error.Ok, "pack the scene");
        ExpectEqual(ResourceSaver.Save(resource: scene, path: path), Error.Ok, "save the scene");
        string text = FileAccess.GetFileAsString(path: path);
        Expect(text.Contains("node_tags = 3\n"), "the scene stores the number");
        Expect(text.Contains("node_tags = -9223372036854775808"), "tag 64 is stored as a negative number");
        Node loaded = ResourceLoader.Load<PackedScene>(path: path, cacheMode: ResourceLoader.CacheMode.Ignore).Instantiate();
        ExpectEqual(loaded.NodeTags, 0UL, "a node without tags stays without");
        ExpectEqual(loaded.GetNode("Bat").NodeTags, 3UL, "tags come back");
        ExpectEqual(loaded.GetNode("Last").NodeTags, 1UL << 63, "tag 64 comes back");
        loaded.Free();
        root.Free();
        DirAccess.RemoveAbsolute(path: path);
    }

    private void TestOldScene()
    {
        const string path = "user://node_tags_old.tscn";
        using (FileAccess file = FileAccess.Open(path: path, flags: FileAccess.ModeFlags.Write))
        {
            file.StoreString(OldScene);
        }
        Node loaded = ResourceLoader.Load<PackedScene>(path: path, cacheMode: ResourceLoader.CacheMode.Ignore).Instantiate();
        Expect(loaded.NodeTags == 0 && loaded.GetNode("Child").NodeTags == 0, "an old scene loads without tags");
        var again = new PackedScene();
        ExpectEqual(again.Pack(path: loaded), Error.Ok, "pack the old scene");
        ExpectEqual(ResourceSaver.Save(resource: again, path: path), Error.Ok, "save the old scene again");
        Expect(!FileAccess.GetFileAsString(path: path).Contains("node_tags"), "the old scene gets no new line");
        loaded.Free();
        DirAccess.RemoveAbsolute(path: path);
    }

    private void TestOwnNames()
    {
        var own = new OwnTags();
        own.AddTag(tag: "elite");
        Expect(own.HasTag(tag: "elite") && own.Tags.Count == 1, "own Tags, HasTag() and AddTag() still work");
        ExpectEqual(own.NodeTags, 0UL, "own tags are not node tags");
        own.Free();
    }

    private void TestWrongNames()
    {
        var node = new Node { NodeTags = 1UL };
        var catcher = new ErrorCatcher();
        OS.AddLogger(logger: catcher);

        Expect(!node.HasNodeTag(name: "bos"), "HasNodeTag of a wrong name is false");
        ExpectError(catcher: catcher, word: "bos");
        node.SetNodeTag(name: "burnin", enabled: true);
        ExpectError(catcher: catcher, word: "burnin");
        ExpectEqual(Node.GetNodeTagMask(names: new[] { "flyng", "burning" }), 0UL, "one wrong name turns the whole mask into 0");
        ExpectError(catcher: catcher, word: "flyng");
        Expect(!node.HasNodeTag(name: ""), "HasNodeTag of an empty name is false");
        ExpectError(catcher: catcher, word: "");
        ExpectEqual(node.NodeTags, 1UL, "wrong names change nothing");

        node.HasAnyNodeTag(mask: 0UL);
        node.HasAllNodeTags(mask: 0UL);
        GetTree().GetNodesWithAnyTag(mask: 0UL);
        GetTree().GetNodesWithAllTags(mask: 0UL);
        ExpectEqual(catcher.Messages.Count, 0, "no tag chosen is no error");

        OS.RemoveLogger(logger: catcher);
        node.Free();
    }

    /// <summary>Exactly one error since the last call, with the word in its message.</summary>
    private void ExpectError(ErrorCatcher catcher, string word)
    {
        string message = $"Node tag \"{word}\" does not exist.";
        Expect(catcher.Messages.Count == 1 && catcher.Messages[0].StartsWith(message), $"one error that names \"{word}\"");
        catcher.Messages.Clear();
    }

    private static Node AddNode(Node parent, string name, ulong tags)
    {
        var node = new Node { Name = name, NodeTags = tags };
        parent.AddChild(node);
        return node;
    }

    private static string Join(string[] names) => string.Join(separator: ",", value: names);

    private static string Names(Godot.Collections.Array<Node> nodes) => string.Join(separator: ",", values: nodes.Select(node => node.Name.ToString()));
}
