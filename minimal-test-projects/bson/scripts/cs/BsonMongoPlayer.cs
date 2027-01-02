using Godot;

namespace TruelyInteractive.Bson;

/// <summary>A record of MongoDB. Each property is called exactly as the field in the file, so that saving keeps the names.
/// Same as scripts/gd/bson_mongo_player.gd.</summary>
public partial class BsonMongoPlayer : RefCounted
{
    [Export] public Godot.Collections.Dictionary _id { get; set; } // ObjectId
    [Export] public string playerName { get; set; }
    [Export] public int gold { get; set; }
    [Export] public long xp { get; set; }
    [Export] public double speed { get; set; }
    [Export] public Godot.Collections.Dictionary price { get; set; } // decimal128
    [Export] public Godot.Collections.Dictionary changed { get; set; } // timestamp
    [Export] public Godot.DateTime lastVisit { get; set; }
    [Export] public byte[] picture { get; set; }
}
