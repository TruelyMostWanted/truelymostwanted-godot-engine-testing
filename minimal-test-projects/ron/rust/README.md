# rust: the other program

A small Rust program that shares enemies with the game. It uses the crates [ron](https://github.com/ron-rs/ron) 0.12.3 and serde.

| Command | What it does |
|---|---|
| `cargo run -- write ../resources` | Writes `enemies.ron` and `boss.ron`, the files the game loads. |
| `cargo run -- check <folder>` | Reads the three files the game saved: the orc has 15 `hp`, the boss 600, all else is as it was. |

## Try it

1. Install [Rust](https://www.rust-lang.org/tools/install).
2. Run `res://ron/scenes/example_gd.tscn` or `example_cs.tscn`. The last line it prints is the folder of the saved files.
3. Run `cargo run -- check <that folder>` here.

An enemy you add to `enemies_plain.ron` in the editor is read too, when it stands behind the other two.

## expected_from_game

These three files were **written by hand** from the rules of the [guide](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/RON): this is what the game should save. They are no output of the game. GitHub Actions checks them with this program, so the rules are tested without the engine.

The scene of the Bevy engine in `../resources` has its source and license in `LICENSE.bevy_scene.txt`.
