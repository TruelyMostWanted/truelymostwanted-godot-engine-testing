using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TruelyInteractive.Checks;

namespace TruelyInteractive.FreeSprites;

/// <summary>
/// Checks of Free Sprites: SpriteLayer, PlacedSprites, SpriteSet and SpriteSetEntry, by requirement of
/// https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/issues/1500. Same tests as scripts/gd/Test.gd.
/// </summary>
public partial class Test : FeatureTest
{
    private const string Nature = "res://resources/nature.tres";
    private const string Forest = "res://resources/forest.tres";
    private const int Oak = 0;
    private const int Pine = 1;
    private const int Stone = 2;
    private const int Soldier = 3;

    private readonly SpriteSet _nature = GD.Load<SpriteSet>(Nature);

    protected override async Task RunTests()
    {
        TestEntryValues();
        TestEntryKinds();
        TestFlipAndColor();
        TestListsAsFiles();
        TestLevelStartsAgain();
        await TestChangesWhileRunning();
        TestFramesOfAnimations();
        await TestEndOfAnimation();
        TestSpeedWithoutJump();
        await TestEndAtHalfSpeed();
        TestQuadrants();
        TestFindSprites();
        if (DisplayServer.GetName() == "headless")
        {
            GD.Print("  SKIP  the pictures of REQ-1, REQ-2, REQ-6, REQ-7, REQ-9 and REQ-11: skipped, no window");
            return;
        }
        await TestSamePictureAsNodes();
        await TestOrderBetweenPixels();
        await TestPicturesOfEntries();
        await TestSameFramesAsNode();
    }

    private void TestEntryValues()
    {
        var entry = new SpriteSetEntry();
        entry.Texture = GD.Load<Texture2D>("res://resources/oak.png");
        entry.Size = new Vector2(64, 96);
        entry.OriginRatio = new Vector2(0.5f, 0.5f);
        var carpet = new SpriteSetEntry();
        carpet.Texture = GD.Load<Texture2D>("res://resources/stone.png");
        carpet.YSortOrigin = -40;
        var spriteSet = new SpriteSet();
        int large = spriteSet.AddEntry(entry);
        int flat = spriteSet.AddEntry(carpet);
        SpriteLayer layer = AddLayer(this, spriteSet);
        int tree = layer.PlacedSprites.AddSprite(new Vector2(100, 100), large);
        ExpectEqual(layer.GetSpriteRect(tree), new Rect2(68, 52, 64, 96), "REQ-6: an entry has its own size and standing point");
        int below = layer.PlacedSprites.AddSprite(new Vector2(100, 120), flat);
        ExpectSame(layer.GetSpritesInRect(new Rect2(0, 0, 200, 200)), [below, tree], "REQ-6: the sort point puts the carpet behind the tree");
        carpet.YSortOrigin = 0;
        ExpectSame(layer.GetSpritesInRect(new Rect2(0, 0, 200, 200)), [tree, below], "REQ-6: without it the carpet is in front");
        layer.Free();
    }

    private void TestEntryKinds()
    {
        var part = new AtlasTexture();
        part.Atlas = GD.Load<Texture2D>("res://resources/soldier.png");
        part.Region = new Rect2(0, 40, 24, 40);
        var entry = new SpriteSetEntry();
        entry.Texture = part;
        var spriteSet = new SpriteSet();
        spriteSet.AddEntry(entry);
        SpriteLayer layer = AddLayer(this, _nature);
        int stone = layer.PlacedSprites.AddSprite(new Vector2(100, 100), Stone);
        ExpectEqual(layer.GetSpriteRect(stone), new Rect2(84, 82, 32, 20), "REQ-7: an entry shows an image");
        int soldier = layer.PlacedSprites.AddSprite(new Vector2(100, 100), Soldier);
        ExpectEqual(layer.GetSpriteRect(soldier), new Rect2(88, 64, 24, 40), "REQ-7: an entry shows animations");
        layer.SpriteSet = spriteSet;
        int cut = layer.PlacedSprites.AddSprite(new Vector2(100, 100), 0);
        ExpectEqual(layer.GetSpriteRect(cut), new Rect2(88, 60, 24, 40), "REQ-7: an entry shows a part of an image");
        layer.Free();
    }

    private void TestFlipAndColor()
    {
        SpriteLayer layer = AddLayer(this, _nature);
        PlacedSprites sprites = layer.PlacedSprites;
        int oak = sprites.AddSprite(new Vector2(100, 100), Oak);
        ExpectEqual(layer.GetSpriteRect(oak), new Rect2(84, 57, 32, 48), "REQ-11: the picture before the flip");
        sprites.SetSpriteFlipH(oak, true);
        sprites.SetSpriteFlipV(oak, true);
        sprites.SetSpriteModulate(oak, Color.Color8(255, 128, 0));
        Expect(sprites.IsSpriteFlippedH(oak) && sprites.IsSpriteFlippedV(oak), "REQ-11: a sprite is flipped on both axes");
        ExpectEqual(layer.GetSpriteRect(oak), new Rect2(84, 95, 32, 48), "REQ-11: the flip mirrors around the feet");
        Expect(sprites.GetSpriteModulate(oak).IsEqualApprox(Color.Color8(255, 128, 0)), "REQ-11: a sprite has its own color");
        layer.Free();
    }

    private void TestListsAsFiles()
    {
        // Copies of their own, because the changes must not reach the other checks.
        var spriteSet = ResourceLoader.Load<SpriteSet>(Nature, "", ResourceLoader.CacheMode.Ignore);
        var forest = ResourceLoader.Load<PlacedSprites>(Forest, "", ResourceLoader.CacheMode.Ignore);
        ExpectSame(spriteSet.GetEntryIds(), [Oak, Pine, Stone, Soldier], "REQ-12: nature.tres holds four entries");
        ExpectEqual(spriteSet.FindEntry("soldier"), Soldier, "REQ-12: an entry keeps its name in the file");
        ExpectEqual(forest.GetSpriteCount(), 8, "REQ-12: forest.tres holds eight sprites");

        SpriteLayer first = AddLayer(this, spriteSet);
        SpriteLayer second = AddLayer(this, spriteSet);
        first.PlacedSprites = forest;
        second.PlacedSprites = forest;
        int oak = forest.GetSpriteIds()[0];
        forest.SetSpritePosition(oak, new Vector2(300, 300));
        ExpectEqual(first.GetSpriteRect(oak), new Rect2(284, 257, 32, 48), "REQ-12: a moved sprite moves in the first layer");
        ExpectEqual(second.GetSpriteRect(oak), new Rect2(284, 257, 32, 48), "REQ-12: and in the second layer");
        spriteSet.GetEntry(Oak).Size = new Vector2(64, 100);
        ExpectEqual(first.GetSpriteRect(oak), new Rect2(268, 210, 64, 100), "REQ-12: a changed entry changes the first layer");
        ExpectEqual(second.GetSpriteRect(oak), new Rect2(268, 210, 64, 100), "REQ-12: and the second layer");
        first.Free();
        second.Free();

        ExpectEqual(ResourceSaver.Save(spriteSet, "user://nature.tres"), Error.Ok, "REQ-12: a SpriteSet is saved as a file");
        ExpectEqual(ResourceSaver.Save(forest, "user://forest.tres"), Error.Ok, "REQ-12: a PlacedSprites is saved as a file");
        var loadedSet = ResourceLoader.Load<SpriteSet>("user://nature.tres", "", ResourceLoader.CacheMode.Ignore);
        var loadedForest = ResourceLoader.Load<PlacedSprites>("user://forest.tres", "", ResourceLoader.CacheMode.Ignore);
        ExpectEqual(loadedSet.GetEntry(Oak).Size, new Vector2(64, 100), "REQ-12: the saved entry has its new size");
        Expect(loadedForest.SpriteData.SequenceEqual(forest.SpriteData), "REQ-12: the saved sprites are the same");
        DirAccess.RemoveAbsolute("user://nature.tres");
        DirAccess.RemoveAbsolute("user://forest.tres");
    }

    private void TestLevelStartsAgain()
    {
        var level = GD.Load<PackedScene>("res://scenes/level.tscn");
        Node world = level.Instantiate();
        AddChild(world);
        PlacedSprites trees = world.GetNode<SpriteLayer>("Trees").PlacedSprites;
        PlacedSprites forest = world.GetNode<SpriteLayer>("Forest").PlacedSprites;
        trees.RemoveSprite(1);
        forest.RemoveSprite(2);
        ExpectSame(trees.GetSpriteIds(), [0, 2], "REQ-14: a tree of the scene is felled");
        Expect(!forest.HasSprite(2), "REQ-14: a tree of the file is felled");
        world.Free();

        world = level.Instantiate();
        AddChild(world);
        trees = world.GetNode<SpriteLayer>("Trees").PlacedSprites;
        forest = world.GetNode<SpriteLayer>("Forest").PlacedSprites;
        ExpectSame(trees.GetSpriteIds(), [0, 1, 2], "REQ-14: after a new start the tree of the scene stands again");
        Expect(forest.HasSprite(2), "REQ-14: after a new start the tree of the file stands again");
        ExpectEqual(trees.GetSpritePosition(1), new Vector2(100, 90), "REQ-14: it stands at its old place");
        world.Free();
    }

    private async Task TestChangesWhileRunning()
    {
        SpriteLayer layer = AddLayer(this, _nature);
        PlacedSprites sprites = layer.PlacedSprites;
        var positions = new Vector2[100];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = new Vector2(i * 40, 100);
        }
        int[] ids = sprites.AddSprites(positions, Oak);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ExpectEqual(layer.GetSpritesInRect(new Rect2(-100, 0, 5000, 200)).Length, 100, "REQ-19: one call adds 100 sprites");

        for (int i = 0; i < positions.Length; i++)
        {
            positions[i].Y = 500;
        }
        sprites.SetSpritePositions(ids, positions);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ExpectEqual(layer.GetSpritesInRect(new Rect2(-100, 0, 5000, 200)).Length, 0, "REQ-19: one call moves them all away");
        ExpectSame(layer.GetSpritesInRect(new Rect2(-100, 400, 5000, 200)), ids, "REQ-19: they stand at the new place");

        sprites.SetSpriteEntry(ids[5], Stone);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ExpectEqual(layer.GetSpriteRect(ids[5]).Size, new Vector2(32, 20), "REQ-19: a tree turns into a stone");

        sprites.RemoveSprite(ids[5]);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ExpectEqual(sprites.GetSpriteCount(), 99, "REQ-19: one sprite is removed");
        Expect(!layer.GetSpritesInRect(new Rect2(-100, 400, 5000, 200)).Contains(ids[5]), "REQ-19: the removed sprite is not found");
        layer.Free();
    }

    // Each frame has another width, so the rectangle of the sprite tells which one it shows.
    private void TestFramesOfAnimations()
    {
        SpriteLayer layer = AddLayer(this, MakeWideSet([1.0f, 2.0f, 1.0f]));
        PlacedSprites sprites = layer.PlacedSprites;
        int loop = sprites.AddSprite(Vector2.Zero, 0, "loop");
        int once = sprites.AddSprite(Vector2.Zero, 0, "once");
        int pingPong = sprites.AddSprite(Vector2.Zero, 0, "ping_pong");
        int later = sprites.AddSprite(Vector2.Zero, 0, "loop", 0.2);
        // Time, then the width of each sprite. 10 FPS, the second frame lasts twice as long.
        (double Time, float Loop, float Once, float PingPong, float Later)[] steps =
        [
            (0.05, 8, 8, 8, 8),
            (0.15, 16, 16, 16, 8),
            (0.25, 16, 16, 16, 8),
            (0.35, 24, 24, 24, 16),
            (0.45, 8, 24, 16, 16),
            (0.65, 16, 24, 8, 8),
        ];
        foreach (var step in steps)
        {
            layer.AnimationTime = step.Time;
            ExpectEqual(layer.GetSpriteRect(loop).Size.X, step.Loop, $"REQ-9: a loop starts again, at {step.Time} s");
            ExpectEqual(layer.GetSpriteRect(once).Size.X, step.Once, $"REQ-9: an animation that plays once keeps its last frame, at {step.Time} s");
            ExpectEqual(layer.GetSpriteRect(pingPong).Size.X, step.PingPong, $"REQ-9: ping-pong runs back, at {step.Time} s");
            ExpectEqual(layer.GetSpriteRect(later).Size.X, step.Later, $"REQ-9: a sprite with a later start has its own time, at {step.Time} s");
        }
        layer.Free();
    }

    private async Task TestEndOfAnimation()
    {
        SpriteLayer layer = AddLayer(this, _nature);
        var finished = new List<int>();
        layer.AnimationFinished += sprite => finished.Add((int)sprite);
        layer.PlacedSprites.AddSprite(new Vector2(0, 0), Soldier, "walk");
        int attacker = layer.PlacedSprites.AddSprite(new Vector2(50, 0), Soldier);
        layer.PlaySprite(attacker, "attack");
        layer.AnimationTime = 0.35; // Shortly before the end of the attack, at 0.4 s.
        await WaitUntil(() => finished.Count > 0);
        ExpectSame(finished.ToArray(), [attacker], "REQ-10: the end of the attack names its sprite");
        Expect(layer.AnimationTime >= 0.4, "REQ-10: not before the end");
        layer.AnimationTime = 3.0;
        for (int i = 0; i < 5; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ExpectEqual(finished.Count, 1, "REQ-10: it is told once, and never for a loop");
        layer.Free();
    }

    private void TestSpeedWithoutJump()
    {
        SpriteLayer layer = AddLayer(this, MakeWideSet([1.0f, 1.0f, 1.0f]));
        int sprite = layer.PlacedSprites.AddSprite(Vector2.Zero, 0, "loop");
        layer.AnimationTime = 0.15;
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 16.0f, "REQ-31: the second frame at full speed");
        layer.SetSpriteAnimationSpeed(sprite, 0.5);
        ExpectEqual(layer.PlacedSprites.GetSpriteAnimationSpeed(sprite), 0.5, "REQ-31: a sprite has its own speed");
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 16.0f, "REQ-31: half speed does not make the picture jump");
        layer.AnimationTime = 0.23;
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 16.0f, "REQ-31: at half speed the frame lasts longer");
        layer.AnimationTime = 0.27;
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 24.0f, "REQ-31: then the next frame comes");
        layer.SetSpriteAnimationSpeed(sprite, 0.0);
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 24.0f, "REQ-31: speed 0 does not make the picture jump");
        layer.AnimationTime = 10.0;
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 24.0f, "REQ-31: at speed 0 the sprite stands still");
        layer.SetSpriteAnimationSpeed(sprite, 2.0);
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 24.0f, "REQ-31: double speed does not make the picture jump");
        layer.AnimationTime = 10.06;
        ExpectEqual(layer.GetSpriteRect(sprite).Size.X, 8.0f, "REQ-31: at double speed the next frame comes sooner");
        layer.Free();
    }

    private async Task TestEndAtHalfSpeed()
    {
        SpriteLayer layer = AddLayer(this, _nature);
        var finishedAt = new Dictionary<long, double>();
        layer.AnimationFinished += sprite => finishedAt[sprite] = layer.AnimationTime;
        int normal = layer.PlacedSprites.AddSprite(new Vector2(0, 0), Soldier, "attack");
        int slow = layer.PlacedSprites.AddSprite(new Vector2(50, 0), Soldier, "attack");
        layer.SetSpriteAnimationSpeed(slow, 0.5);
        layer.AnimationTime = 0.35;
        await WaitUntil(() => finishedAt.ContainsKey(normal));
        Expect(!finishedAt.ContainsKey(slow), "REQ-31: at half speed the attack is not over with the other one");
        layer.AnimationTime = Math.Max(layer.AnimationTime, 0.75);
        await WaitUntil(() => finishedAt.ContainsKey(slow));
        Expect(finishedAt.GetValueOrDefault(slow) >= 0.8, "REQ-31: at half speed the end comes after twice the time");
        layer.Free();
    }

    private void TestQuadrants()
    {
        var everywhere = new Rect2(-100, -100, 1000, 1000);
        SpriteLayer layer = AddLayer(this, _nature);
        layer.FirstQuadrant = new Rect2(0, 0, 100, 100);
        int left = layer.PlacedSprites.AddSprite(new Vector2(50, 50), Oak);
        int right = layer.PlacedSprites.AddSprite(new Vector2(105, 50), Oak);
        ExpectEqual(layer.GetQuadrantAt(new Vector2(105, 50)), new Vector2I(1, 0), "REQ-17: the right tree stands in the second quadrant");
        ExpectEqual(layer.GetSpriteAt(new Vector2(95, 30)), right, "REQ-17: its picture reaches into the first one");
        layer.SetQuadrantEnabled(new Vector2I(1, 0), false);
        ExpectSame(layer.GetSpritesInRect(everywhere), [left], "REQ-17: a quadrant goes off");
        ExpectEqual(layer.GetSpriteAt(new Vector2(95, 30)), -1, "REQ-17: the tree is hidden as a whole");

        var packed = new PackedScene();
        packed.Pack(layer);
        ExpectEqual(ResourceSaver.Save(packed, "user://quadrants.tscn"), Error.Ok, "REQ-17: the scene is saved");
        var loaded = ResourceLoader.Load<PackedScene>("user://quadrants.tscn", "", ResourceLoader.CacheMode.Ignore);
        var copy = loaded.Instantiate<SpriteLayer>();
        AddChild(copy);
        Expect(copy.DisabledQuadrants.SequenceEqual([new Vector2I(1, 0)]), "REQ-17: the scene keeps which quadrant is off");
        ExpectSame(copy.GetSpritesInRect(everywhere), [left], "REQ-17: its tree is hidden after loading");
        copy.Free();
        DirAccess.RemoveAbsolute("user://quadrants.tscn");

        layer.SetQuadrantsEnabled(new Rect2I(0, 0, 2, 1), false);
        Expect(layer.GetSpritesInRect(everywhere).Length == 0, "REQ-17: a block goes off");
        layer.SetQuadrantsEnabled(new Rect2I(0, 0, 2, 1), true);
        ExpectSame(layer.GetSpritesInRect(everywhere), [left, right], "REQ-17: a block goes on");
        layer.Free();
    }

    private void TestFindSprites()
    {
        SpriteLayer layer = AddLayer(this, _nature);
        int front = layer.PlacedSprites.AddSprite(new Vector2(100, 110), Oak);
        int back = layer.PlacedSprites.AddSprite(new Vector2(100, 100), Oak);
        int far = layer.PlacedSprites.AddSprite(new Vector2(300, 100), Stone);
        ExpectEqual(layer.GetSpriteAt(new Vector2(100, 90)), front, "REQ-18: the front sprite is under the point");
        ExpectEqual(layer.GetSpriteAt(new Vector2(100, 60)), back, "REQ-18: above it, the one behind is under the point");
        ExpectEqual(layer.GetSpriteAt(new Vector2(200, 90)), -1, "REQ-18: nothing is under an empty point");
        ExpectSame(layer.GetSpritesInRect(new Rect2(90, 80, 20, 20)), [back, front], "REQ-18: a rectangle finds both, the back one first");
        ExpectEqual(layer.GetSpritesInRect(new Rect2(0, 0, 400, 200)).Length, 3, "REQ-18: a large rectangle finds all");
        Expect(layer.GetSpritesInRect(new Rect2(280, 80, 40, 40)).Contains(far), "REQ-18: the stone is found");
        layer.Free();
    }

    private async Task TestSamePictureAsNodes()
    {
        SubViewport layerView = AddViewport(new Vector2I(320, 240));
        SubViewport nodeView = AddViewport(new Vector2I(320, 240));
        Node2D layerWorld = AddWorld(layerView);
        Node2D nodeWorld = AddWorld(nodeView);
        SpriteLayer layer = AddLayer(layerWorld, _nature);
        layer.ProcessMode = ProcessModeEnum.Disabled; // The clock stands still, so the soldiers keep their first frame.
        var nodes = new Node2D();
        nodes.YSortEnabled = true;
        nodeWorld.AddChild(nodes);
        for (int i = 0; i < 80; i++)
        {
            var place = new Vector2(20 + i * 37 % 280, 55 + i * 53 % 160);
            layer.PlacedSprites.AddSprite(place, i % 4);
            nodes.AddChild(MakeNode(i % 4, place));
        }
        foreach (Node2D world in new[] { layerWorld, nodeWorld })
        {
            Sprite2D player = MakeNode(Pine, new Vector2(160, 130));
            player.SelfModulate = Colors.Yellow;
            world.AddChild(player);
        }

        Image ofLayer = await Render(layerView);
        Image ofNodes = await Render(nodeView);
        Expect(ofLayer.GetUsedRect().Area > 40000, "REQ-1: the crowd is drawn");
        Expect(ofLayer.GetData().SequenceEqual(ofNodes.GetData()), "REQ-1, REQ-2: the layer looks like the nodes, between tiles and a player");
        nodeWorld.YSortEnabled = false;
        Image unsorted = await Render(nodeView);
        Expect(!ofLayer.GetData().SequenceEqual(unsorted.GetData()), "REQ-1: without sorting the picture is another one");
        layerView.Free();
        nodeView.Free();
    }

    private async Task TestOrderBetweenPixels()
    {
        float[] distances = [-1.5f, -1.0f, -0.75f, -0.5f, -0.25f, 0.25f, 0.5f, 0.75f, 1.0f, 1.5f];
        SubViewport view = AddViewport(new Vector2I(400, 64));
        var world = new Node2D();
        world.YSortEnabled = true;
        view.AddChild(world);
        SpriteLayer layer = AddLayer(world, _nature);
        for (int i = 0; i < distances.Length; i++)
        {
            var place = new Vector2(20 + i * 40, 40.4f);
            int stone = layer.PlacedSprites.AddSprite(place, Stone);
            layer.PlacedSprites.SetSpriteModulate(stone, Colors.Red);
            Sprite2D node = MakeNode(Stone, place + new Vector2(0, distances[i]));
            node.SelfModulate = Colors.Blue;
            world.AddChild(node);
        }

        Image image = await Render(view);
        for (int i = 0; i < distances.Length; i++)
        {
            Color color = image.GetPixel(20 + i * 40, 32);
            bool nodeInFront = color.B > color.R;
            Expect(nodeInFront == (distances[i] > 0) || Mathf.Abs(distances[i]) < 1.0f, $"REQ-2: the order is right at a distance of {distances[i]} px, or it is less than 1 px");
        }
        view.Free();
    }

    private async Task TestPicturesOfEntries()
    {
        var part = new AtlasTexture();
        part.Atlas = GD.Load<Texture2D>("res://resources/soldier.png");
        part.Region = new Rect2(0, 40, 24, 40);
        var cut = new SpriteSetEntry();
        cut.Texture = part;
        var shader = new Shader();
        shader.Code = "shader_type canvas_item; void fragment() { COLOR = vec4(1.0, 0.0, 1.0, 1.0); }";
        var material = new ShaderMaterial();
        material.Shader = shader;
        var pink = new SpriteSetEntry();
        pink.Texture = GD.Load<Texture2D>("res://resources/oak.png");
        pink.Material = material;
        var spriteSet = new SpriteSet();
        spriteSet.AddEntry(_nature.GetEntry(Oak));
        spriteSet.AddEntry(_nature.GetEntry(Soldier));
        int cutId = spriteSet.AddEntry(cut);
        int pinkId = spriteSet.AddEntry(pink);

        SubViewport view = AddViewport(new Vector2I(320, 120));
        SpriteLayer layer = AddLayer(view, spriteSet);
        layer.ProcessMode = ProcessModeEnum.Disabled;
        PlacedSprites sprites = layer.PlacedSprites;
        int plain = sprites.AddSprite(new Vector2(20, 60), 0);
        int animated = sprites.AddSprite(new Vector2(60, 60), 1);
        int ofSheet = sprites.AddSprite(new Vector2(100, 60), cutId);
        int withMaterial = sprites.AddSprite(new Vector2(140, 60), pinkId);
        int flippedH = sprites.AddSprite(new Vector2(180, 60), 1);
        sprites.SetSpriteFlipH(flippedH, true);
        int flippedV = sprites.AddSprite(new Vector2(220, 60), 0);
        sprites.SetSpriteFlipV(flippedV, true);
        int colored = sprites.AddSprite(new Vector2(260, 60), 0);
        sprites.SetSpriteModulate(colored, Color.Color8(255, 128, 0));

        Image image = await Render(view);
        Image oak = GD.Load<Texture2D>("res://resources/oak.png").GetImage();
        Image soldier = GD.Load<Texture2D>("res://resources/soldier.png").GetImage();
        Image standing = soldier.GetRegion(new Rect2I(0, 0, 24, 40));
        Expect(Shows(image, layer.GetSpriteRect(plain), oak, Colors.White), "REQ-7: the image is drawn");
        Expect(Shows(image, layer.GetSpriteRect(animated), standing, Colors.White), "REQ-7: the first frame of the animation is drawn");
        Expect(Shows(image, layer.GetSpriteRect(ofSheet), soldier.GetRegion(new Rect2I(0, 40, 24, 40)), Colors.White), "REQ-7: the part of the image is drawn");
        Expect(image.GetPixelv((Vector2I)layer.GetSpriteRect(withMaterial).GetCenter()).IsEqualApprox(Colors.Magenta), "REQ-6: the material of the entry is used");
        Expect(!Shows(image, layer.GetSpriteRect(flippedH), standing, Colors.White), "REQ-11: the flipped soldier looks different");
        standing.FlipX();
        Expect(Shows(image, layer.GetSpriteRect(flippedH), standing, Colors.White), "REQ-11: he is flipped from left to right");
        Expect(Shows(image, layer.GetSpriteRect(colored), oak, Color.Color8(255, 128, 0)), "REQ-11: the color is multiplied with the image");
        oak.FlipY();
        Expect(Shows(image, layer.GetSpriteRect(flippedV), oak, Colors.White), "REQ-11: the oak is flipped from top to bottom");
        view.Free();
    }

    private async Task TestSameFramesAsNode()
    {
        SubViewport layerView = AddViewport(new Vector2I(64, 64));
        SubViewport nodeView = AddViewport(new Vector2I(64, 64));
        SpriteLayer layer = AddLayer(layerView, _nature);
        layer.ProcessMode = ProcessModeEnum.Disabled; // The clock stands still between two steps.
        int soldier = layer.PlacedSprites.AddSprite(new Vector2(32, 50), Soldier);
        var node = new AnimatedSprite2D();
        node.SpriteFrames = _nature.GetEntry(Soldier).SpriteFrames;
        node.Centered = false;
        node.Offset = new Vector2(-12, -36);
        node.Position = new Vector2(32, 50);
        nodeView.AddChild(node);
        // Animation, time, then the frame that the node shows at this time: "walk" has 8 FPS, the last frame of "attack" is twice as long.
        (string Animation, double Time, int Frame)[] steps =
        [
            ("walk", 0.05, 0),
            ("walk", 0.15, 1),
            ("walk", 0.3, 2),
            ("walk", 0.4, 3),
            ("walk", 0.55, 0),
            ("attack", 0.05, 0),
            ("attack", 0.15, 1),
            ("attack", 0.25, 2),
            ("attack", 0.35, 2),
            ("attack", 5.0, 2),
        ];
        foreach (var step in steps)
        {
            layer.PlacedSprites.SetSpriteAnimation(soldier, step.Animation);
            layer.AnimationTime = step.Time;
            node.Animation = step.Animation;
            node.Frame = step.Frame;
            Image ofLayer = await Render(layerView);
            Image ofNode = await Render(nodeView);
            Expect(ofLayer.GetData().SequenceEqual(ofNode.GetData()), $"REQ-9: {step.Animation} looks like the AnimatedSprite2D at {step.Time} s");
        }
        layerView.Free();
        nodeView.Free();
    }

    private void ExpectSame(int[] actual, int[] expected, string message)
        => Expect(actual.SequenceEqual(expected), $"{message} (expected {string.Join(", ", expected)}, got {string.Join(", ", actual)})");

    private static SpriteLayer AddLayer(Node parent, SpriteSet spriteSet)
    {
        var layer = new SpriteLayer();
        layer.SpriteSet = spriteSet;
        parent.AddChild(layer);
        return layer;
    }

    // One entry with the animations "loop", "once" and "ping_pong" at 10 FPS. Their frames are 8, 16 and 24 px wide.
    private static SpriteSet MakeWideSet(float[] durations)
    {
        (string Name, SpriteFrames.LoopMode Mode)[] animations =
        [
            ("loop", SpriteFrames.LoopMode.Linear),
            ("once", SpriteFrames.LoopMode.None),
            ("ping_pong", SpriteFrames.LoopMode.Pingpong),
        ];
        var frames = new SpriteFrames();
        foreach (var animation in animations)
        {
            frames.AddAnimation(animation.Name);
            frames.SetAnimationSpeed(animation.Name, 10.0);
            frames.SetAnimationLoopMode(animation.Name, animation.Mode);
            for (int i = 0; i < durations.Length; i++)
            {
                var part = new AtlasTexture();
                part.Atlas = GD.Load<Texture2D>("res://resources/oak.png");
                part.Region = new Rect2(0, 0, 8 * (i + 1), 8);
                frames.AddFrame(animation.Name, part, durations[i]);
            }
        }
        var entry = new SpriteSetEntry();
        entry.SpriteFrames = frames;
        var spriteSet = new SpriteSet();
        spriteSet.AddEntry(entry);
        return spriteSet;
    }

    // Gives up after 5 seconds, then the check behind it is red.
    private async Task WaitUntil(Func<bool> condition)
    {
        ulong end = Time.GetTicksMsec() + 5000;
        while (!condition() && Time.GetTicksMsec() < end)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private SubViewport AddViewport(Vector2I size)
    {
        var view = new SubViewport();
        view.Size = size;
        view.TransparentBg = true;
        view.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        AddChild(view);
        return view;
    }

    // A sorted world with two rows of stone tiles, at y = 90 and y = 170.
    private static Node2D AddWorld(SubViewport view)
    {
        var source = new TileSetAtlasSource();
        source.Texture = GD.Load<Texture2D>("res://resources/stone.png");
        source.TextureRegionSize = new Vector2I(32, 20);
        source.CreateTile(Vector2I.Zero);
        var ground = new TileMapLayer();
        ground.TileSet = new TileSet();
        ground.TileSet.TileSize = new Vector2I(32, 20);
        ground.TileSet.AddSource(source, 0);
        ground.YSortEnabled = true;
        for (int x = 0; x < 10; x++)
        {
            ground.SetCell(new Vector2I(x, 4), 0, Vector2I.Zero);
            ground.SetCell(new Vector2I(x, 8), 0, Vector2I.Zero);
        }
        var world = new Node2D();
        world.YSortEnabled = true;
        world.AddChild(ground);
        view.AddChild(world);
        return world;
    }

    // The Sprite2D that shows the same as a sprite of nature.tres.
    private Sprite2D MakeNode(int entryId, Vector2 place)
    {
        SpriteSetEntry entry = _nature.GetEntry(entryId);
        var node = new Sprite2D();
        node.Texture = entry.SpriteFrames != null ? entry.SpriteFrames.GetFrameTexture(entry.Animation, 0) : entry.Texture;
        node.Centered = false;
        node.Offset = -(node.Texture.GetSize() * entry.OriginRatio).Round();
        node.Position = place;
        return node;
    }

    private async Task<Image> Render(SubViewport view)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return view.GetTexture().GetImage();
    }

    // Only opaque pixels: the others are mixed with the empty background.
    private static bool Shows(Image image, Rect2 rect, Image picture, Color modulate)
    {
        var place = (Vector2I)rect.Position;
        for (int y = 0; y < picture.GetHeight(); y++)
        {
            for (int x = 0; x < picture.GetWidth(); x++)
            {
                Color wanted = picture.GetPixel(x, y);
                if (wanted.A < 1.0f)
                {
                    continue;
                }
                Color difference = image.GetPixel(place.X + x, place.Y + y) - wanted * modulate;
                if (Math.Max(Math.Max(Math.Abs(difference.R), Math.Abs(difference.G)), Math.Abs(difference.B)) > 0.01f)
                {
                    return false;
                }
            }
        }
        return true;
    }
}
