# truelymostwanted-godot-engine-testing

Test project for the custom Godot engine [truelymostwanted-godot-engine](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine).
Every wiki guide of the engine has a folder here with two parts, each in **GDScript and C#**, run with a **Mono build** of the engine:

- **Example**: the hands-on snippets of the guide, in its order. Start here to see how a feature is used.
- **Test**: the full API of the feature (every method, property, signal and enum), as unit tests.

| Meta | Value |
|---|---|
| **Engine** | custom build of `truely-godot-engine` (Godot 4.8 stable, .NET / Mono) |
| **C# SDK** | `Godot.NET.Sdk/4.8.0`, built locally from the engine and served from a local NuGet folder |
| **.NET** | `net11.0` |
| **Feature docs** | [Wiki of the engine](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki) |
| **Workflow** | [`truely/FEATURE-WORKFLOW.md`](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/blob/truely-godot-engine/truely/FEATURE-WORKFLOW.md) in the engine repository |
| **License** | [MIT](LICENSE), except the `JetBrainsMono_*` font files ([SIL OFL 1.1](unit-test-projects/font-files/resources/LICENSE.JetBrainsMono.txt)) and the Godot logo in `icon.svg` and the sample packs (Andrea Calabró, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)) |

## Layout

```
truelymostwanted-godot-engine-testing/
├── .github/                          link to the issues of the engine, CI workflow
├── AGENTS.md / CLAUDE.md             how to work on this repository (people and AI agents)
├── minimal-test-projects/            ONE Godot project (GuidesProject.csproj): the wiki snippets, minimal-test-projects/<guide>/scenes/example_*.tscn
├── unit-test-projects/<guide>/       one Godot project per guide: project.godot, <Pascal>Tests.csproj, feature.cfg ([feature] issues=[15, 71, 189]),
│                                     addons/truely_checks/ (copy of tools/shared/checks), scenes/test_gd.tscn, test_cs.tscn
├── unit-test-projects/benchmarks/    one small Godot project per measurement (not a check, not run by -All): canvas-culling (#620), threaded-save (#689)
├── tools/                            run-checks.ps1, run-project.ps1, new-feature.ps1, sync-shared.ps1, use-engine.ps1
│   ├── shared/checks/                source of FeatureTest (GDScript + C#); tools/run-checks.ps1 fails with DRIFT if a copy differs
│   └── templates/                    unit-test/ and guide/, copied by tools/new-feature.ps1
└── nuget.config, Directory.Build.props, MIGRATION.md
```

`MIGRATION.md` maps every former folder of the old layout to its guide, its issues and the issue that moved it (#696, #695).

```powershell
./tools/run-checks.ps1 -Godot <mono editor exe> -Feature 15            # issue, branch (15-feature-name) or guide name; also runs the guide examples
./tools/run-checks.ps1 -Godot <mono editor exe> -All -Guides -Jobs 4   # every project, four at once
./tools/run-checks.ps1 -Godot <mono editor exe> -Changed               # projects changed since the merge base with origin/main
./tools/new-feature.ps1 -Name path-prefixes -Issues 3                  # unit-test-projects/path-prefixes + minimal-test-projects/path-prefixes
./tools/sync-shared.ps1                                                # after a change in tools/shared/checks
```

`-Feature` runs every project whose `feature.cfg` lists the issue; no match is `MISSING` (exit 1). Godot rewrites a `.csproj`
whose `Sdk` version or `TargetFramework` differs from its own: keep both in the file (`tools/use-engine.ps1` sets the version).

## Getting started

1. Build the engine with Mono, generate the glue and push the C# packages to the local NuGet folder
   (see `truely/FEATURE-WORKFLOW.md`, section 3). The local folder is `../nuget-local` next to this repository
   (`P:/Projects/GitHub/nuget-local`).
   For a release instead of a local build, `tools/use-engine.ps1 -Godot <editor exe>` copies the packages of the
   release (`GodotSharp/Tools/nupkgs`) to the local folder and sets the SDK version in every csproj (e.g. `4.8.0`).
2. Run all unit tests and guide examples:
   ```powershell
   ./tools/run-checks.ps1 -Godot P:/Projects/GitHub/truelymostwanted-godot-engine/bin/godot.windows.editor.x86_64.mono.console.exe -All -Guides -Jobs 4
   ```
   Every scene exits with code 0 (passed) or 1 (failed); an example also fails with `ERROR` in its output. `run-checks.ps1` calls `use-engine.ps1` first,
   so every project builds against the packages of the engine it tests.
3. A benchmark runs on its own, e.g. `godot --path unit-test-projects/benchmarks/threaded-save res://scenes/bench_gd.tscn` (the header of each `Benchmark.gd` names its arguments).

## A new feature

```powershell
./tools/new-feature.ps1 -Name path-prefixes -Issues 3
```

The name is the wiki guide in kebab case (`Path-Prefixes` → `path-prefixes`). This copies `tools/templates/unit-test/` to `unit-test-projects/<name>/`
and `tools/templates/guide/` to `minimal-test-projects/<name>/` and sets the C# namespace (`TruelyInteractive.PathPrefixes`). A change to an existing feature
goes into its existing folders.

Code style of examples and tests: less code is more, every line has a reason, keep it short and simple, and
**one statement per line**, so a reader can follow what happens line by line. Reference: `seeds`.

## Folders

One folder per wiki guide, in `minimal-test-projects/` and in `unit-test-projects/`. Before #384 (engine), the folders were named after the engine branches (`<nn>-feature-…`); the last column lists the issues whose old folders were merged into each one.

| Folder | Wiki guide | Engine issues (old folders `<nn>-…`) |
|---|---|---|
| `accessibility-settings/` | [Accessibility-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Accessibility-Settings) | #27 |
| `action-boards/` | [Action-Boards](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Action-Boards) | #955 |
| `animated-images/` | [Animated-Images](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Animated-Images) | #931 |
| `audio-bus-mute-button/` | [Audio-Bus-Mute-Button](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Bus-Mute-Button) | #953 |
| `application-parameters/` | [Application-Parameters](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Application-Parameters) | #1551 |
| `audio-bus-settings/` | [Audio-Bus-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Bus-Settings) | #16 |
| `audio-commands/` | [Audio-Commands](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Commands) | #75 |
| `audio-commands-on-players/` | [Audio-Commands-On-Players](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Commands-On-Players) | #1589 |
| `audio-device-settings/` | [Audio-Device-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Device-Settings) | #16 |
| `audio-files/` | [Audio-Files](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Files) | #102, #103, #104, #199 |
| `audio-mixer/` | [Audio-Mixer](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Mixer) | #74, #76 |
| `audio-player-fades-and-playlists/` | [Audio-Player-Fades-And-Playlists](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Player-Fades-And-Playlists) | #362 |
| `audio-playlist-navigation/` | [Audio-Playlist-Navigation](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Playlist-Navigation) | #1577 |
| `audio-speakers/` | [Audio-Speakers](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Speakers) | #926 |
| `audio-spectrum-texture/` | [Audio-Spectrum-Texture](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Spectrum-Texture) | #928 |
| `audio-track-information/` | [Audio-Track-Information](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Audio-Track-Information) | #363 |
| `background-data-files/` | [Background-Data-Files](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Background-Data-Files) | #919 |
| `binary-layout-module/` | [Binary-Layout](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Binary-Layout) | #859, #860 |
| `bit-flags/` | [Bit-Flags](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Bit-Flags) | #946 |
| `cached-resource-paths/` | [Cached-Resource-Paths](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Cached-Resource-Paths) | #1, #37 |
| `camera-3d-settings/` | [Camera-3D-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Camera-3D-Settings) | #28 |
| `charts/` | [Charts](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Charts) | #937 |
| `children-of-a-type/` | [Children-of-a-Type](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Children-of-a-Type) | #239 |
| `city-maps/` | [City-Maps](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/City-Maps) | #936 |
| `collision-chunks/` | [Collision-Chunks](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Collision-Chunks) | #934 |
| `color-tokens/` | [Color-Tokens](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Color-Tokens) | #938 |
| `collision-chunks-3d/` | [Collision-Chunks-3D](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Collision-Chunks-3D) | #961 |
| `command-line-runs/` | [Command-Line-Runs](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Command-Line-Runs) | #950 |
| `csv-module/` | [CSV](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/CSV) | #73, #268, #277, #279, #281, #844, #845 |
| `data-file-inspector/` | [Data-File-Inspector](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Data-File-Inspector) | #361 |
| `dates-and-times/` | [Dates-And-Times](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Dates-And-Times) | #920 |
| `device-notifications/` | [Device-Notifications](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Device-Notifications) | #1115 |
| `dialogue-graphs/` | [Dialogue-Graphs](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Dialogue-Graphs) | #259 |
| `draw-batches/` | [Draw-Batches](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Draw-Batches) | #935 |
| `engine-settings/` | [Engine-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Engine-Settings) | #26 |
| `event-boards/` | [Event-Boards](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Event-Boards) | #1239 |
| `file-manifests/` | [File-Manifests](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/File-Manifests) | #7, #8 |
| `flow-graph-debugger/` | [Flow-Graph-Debugger](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Flow-Graph-Debugger) | #276 |
| `flow-graph-formats/` | [Flow-Graph-Formats](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Flow-Graph-Formats) | #258 |
| `flow-graph-playback/` | [Flow-Graph-Playback](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Flow-Graph-Playback) | #256 |
| `flow-graphs/` | [Flow-Graphs](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Flow-Graphs) | #255 |
| `font-files/` | [Font-Files](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Font-Files) | #96, #365 |
| `free-paths-in-2d/` | [Free-Paths-In-2D](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Paths-In-2D) | #933 |
| `free-sprites/` | [Free-Sprites](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Free-Sprites) | #932 |
| `graphics-presets/` | [Graphics-Presets](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Graphics-Presets) | #25 |
| `http-requests/` | [HTTP-Requests](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/HTTP-Requests) | #100 |
| `image-files/` | [Image-Files](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Image-Files) | #101 |
| `ini/` | [INI](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/INI) | #73, #268, #847, #848 |
| `input-icons/` | [Input-Icons](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Input-Icons) | #198 |
| `input-map-settings/` | [Input-Map-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Input-Map-Settings) | #18, #172, #191 |
| `input-settings/` | [Input-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Input-Settings) | #19 |
| `json/` | [JSON](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/JSON) | #5, #73 |
| `language-settings/` | [Language-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Language-Settings) | #17 |
| `load-results/` | [Load-Results](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Load-Results) | #70 |
| `loader-index/` | [Loader-Index](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Loader-Index) | #34, #53 |
| `locale-channels/` | [Locale-Channels](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Locale-Channels) | #344, #357 |
| `localization/` | [Localization](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Localization) |  |
| `localization-catalogs/` | [Localization-Catalogs](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Localization-Catalogs) | #340, #341, #343, #344 |
| `localization-editor/` | [Localization-Editor](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Localization-Editor) | #346 |
| `localized-text/` | [Localized-Text](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Localized-Text) | #345 |
| `measuring-code/` | [Measuring-Code](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Measuring-Code) | #942 |
| `missing-export-files/` | None, the warning names the next step: [#948](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/issues/948) | #948 |
| `opus-audio/` | [Opus-Audio](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Opus-Audio) | #195, #199 |
| `path-prefixes/` | [Path-Prefixes](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Path-Prefixes) | #3 |
| `pck-packages/` | [PCK-Packages](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/PCK-Packages) | #10, #85, #86 |
| `performance-recorder/` | [Performance-Recorder](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Performance-Recorder) | #78, #79, #80 |
| `process-memory/` | [Process-Memory](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Process-Memory) | #77 |
| `range-sliders/` | [Range-Sliders](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Range-Sliders) | #1316 |
| `record-clips/` | [Record-Clips](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Record-Clips) | #958 |
| `recursive-directory-listing/` | [Recursive-Directory-Listing](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Recursive-Directory-Listing) | #39 |
| `render-effect-settings/` | [Render-Effect-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Render-Effect-Settings) | #24 |
| `render-quality-settings/` | [Render-Quality-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Render-Quality-Settings) | #21 |
| `resource-database/` | [Resource-Database](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Resource-Database) | #9 |
| `resource-format-limits/` | [Resource-Format-Limits](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Resource-Format-Limits) | #2 |
| `resource-paths/` | [Resource-Paths](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Resource-Paths) | #367 |
| `responsive-layouts/` | [Responsive-Layouts](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Responsive-Layouts) | #962 |
| `saved-http-responses/` | [Saved-HTTP-Responses](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Saved-HTTP-Responses) | #925 |
| `scene-formats/` | [Scene-Formats](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Scene-Formats) | #95 |
| `screenshot-overlays/` | [Screenshot-Overlays](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Screenshot-Overlays) | #959 |
| `screenshots/` | [Screenshots](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Screenshots) | #237 |
| `seeds/` | [Seeds](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Seeds) | #11 |
| `settings-servers/` | [Settings-Servers](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Settings-Servers) | #15, #189 |
| `shadow-settings/` | [Shadow-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Shadow-Settings) | #23 |
| `simple-resource-formats/` | [Simple-Resource-Formats](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Simple-Resource-Formats) | #35 |
| `skill-trees-quests-and-recipes/` | [Skill-Trees-Quests-And-Recipes](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Skill-Trees-Quests-And-Recipes) | #960 |
| `sprite-sheet/` | [Sprite-Sheet](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Sprite-Sheet) | #50, #51 |
| `sqlite/` | [SQLite](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/SQLite) | #252 |
| `stream-transition-areas/` | [Stream-Transition-Areas](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Stream-Transition-Areas) | #3010 |
| `stream-transitions/` | [Stream-Transitions](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Stream-Transitions) | #952 |
| `streaming-assets/` | [Streaming-Assets](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Streaming-Assets) | #88, #89, #91 |
| `subtitle-player/` | [Subtitle-Player](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Subtitle-Player) | #260, #322 |
| `subtitles/` | [Subtitles](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Subtitles) | #227, #233 |
| `text-insertion/` | [Text-Insertion](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Text-Insertion) | #342 |
| `text-localization/` | [Text-Localization](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Text-Localization) | #343 |
| `text-to-speech/` | [Text-to-Speech](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Text-to-Speech) | #12, #76 |
| `texture-paths/` | [Texture-Paths](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Texture-Paths) | #954 |
| `texture-settings/` | [Texture-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Texture-Settings) | #22 |
| `texture-streaming-settings/` | [Texture-Streaming-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Texture-Streaming-Settings) | #22 |
| `tile-map-path-graph-debug/` | [Tile-Map-Path-Graph-Debug](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Tile-Map-Path-Graph-Debug) | #283 |
| `tile-map-pathfinding/` | [Tile-Map-Pathfinding](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Tile-Map-Pathfinding) | #282 |
| `tileset-coordinate-axes/` | [TileSet-Coordinate-Axes](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/TileSet-Coordinate-Axes) | #228 |
| `toasts/` | [Toasts](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Toasts) | #939 |
| `toml/` | [TOML](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/TOML) | #36, #856, #857 |
| `truely-version/` | Releases | #265 |
| `tts-persona-settings/` | [TTS-Persona-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/TTS-Persona-Settings) | #29 |
| `tween-transitions/` | [Tween-Transitions](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Tween-Transitions) | #963 |
| `video-commands/` | [Video-Commands](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Commands) | #1602 |
| `video-files/` | [Video-Files](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Files) | #105, #200 |
| `video-on-many-surfaces/` | [Video-On-Many-Surfaces](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-On-Many-Surfaces) | #951, #1925, #1929 |
| `video-playlists/` | [Video-Playlists](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Playlists) | #1564 |
| `video-transitions/` | [Video-Transitions](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Video-Transitions) | #1417 |
| `viewport-registry/` | [Viewport-Registry](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Viewport-Registry) | #251 |
| `webm-video/` | [WebM-Video](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/WebM-Video) | #196, #201 |
| `window-settings/` | [Window-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/Window-Settings) | #20 |
| `world-space-progress-bars/` | [World-Space-Progress-Bars](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/World-Space-Progress-Bars) | #285 |
| `xml/` | [XML](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/XML) | #68, #73, #268, #850, #851 |
| `xr-settings/` | [XR-Settings](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/XR-Settings) | #30 |
| `yaml/` | [YAML](https://github.com/TruelyMostWanted/truelymostwanted-godot-engine/wiki/YAML) | #155 |
