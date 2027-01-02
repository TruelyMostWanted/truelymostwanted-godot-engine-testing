using Godot;

namespace TruelyInteractive.RonFormat;

/// <summary>
/// Example of RON: a Rust program wrote enemies.ron and boss.ron. The game loads them, changes `hp` and saves them,
/// and the Rust program reads them again (../../rust/README.md). Same as scripts/gd/Example.gd.
/// Wiki: https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/RON
/// </summary>
public partial class Example : Node
{
    private const string Folder = "user://ron/cs/";

    public override void _Ready()
    {
        DirAccess.MakeDirRecursiveAbsolute(path: Folder);
        ChangePlainData();
        ChangeOwnClass();
        ChangeBoss();
        ReadBevyScene();
        GD.Print("Saved in ", ProjectSettings.GlobalizePath(path: Folder));
        GetTree().Quit();
    }

    // Plain data: dictionaries and lists
    private static void ChangePlainData()
    {
        var enemies = RonDeserializer.DeserializeFromFile(path: "res://ron/resources/enemies.ron").AsGodotArray();
        var orc = enemies[0].AsGodotDictionary();
        GD.Print(orc["name"], " has ", orc["hp"], " hp"); // Orc has 12 hp
        GD.Print(orc["attack"]); // Fire(5) is { "$tuple": "Fire", "values": [5] }
        orc["hp"] = 15;
        RonSerializer.SerializeToFile(path: Folder + "enemies_plain.ron", value: enemies);
    }

    // Your own class
    private static void ChangeOwnClass()
    {
        var enemies = new Godot.Collections.Array<RonEnemy>();
        RonDeserializer.DeserializeFromFileInto(path: "res://ron/resources/enemies.ron", target: enemies);
        RonEnemy orc = enemies[0];
        GD.Print(orc.Name, " stands at ", orc.Position, " and drops ", orc.Loot[50]); // Orc stands at (4, 2) and drops Axe
        orc.Hp = 15;
        RonSerializer.SerializeToFile(path: Folder + "enemies_class.ron", value: enemies);
    }

    // A file with an extension: its first line is #![enable(unwrap_newtypes)]
    private static void ChangeBoss()
    {
        var file = GD.Load<Ron>(path: "res://ron/resources/boss.ron");
        var boss = file.Data.AsGodotDictionary().Duplicate();
        boss["hp"] = 600;
        // The new file needs the same first line, else Rust refuses it.
        var options = new RonOptions();
        options.Extensions = file.Extensions;
        RonSerializer.SerializeToFile(path: Folder + "boss.ron", value: boss, options: options);
    }

    // A scene of the Bevy engine: its entities have numbers as keys
    private static void ReadBevyScene()
    {
        var scene = RonDeserializer.DeserializeFromFile(path: "res://ron/resources/bevy_scene.scn.ron").AsGodotDictionary();
        var entity = scene["entities"].AsGodotDictionary()[4294967297].AsGodotDictionary();
        var components = entity["components"].AsGodotDictionary();
        GD.Print(components["bevy_ecs::name::Name"]); // joe
        GD.Print(components["world_serialization::ComponentA"].AsGodotDictionary()["y"]); // 2.0
    }
}
