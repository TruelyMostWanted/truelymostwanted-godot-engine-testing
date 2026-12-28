# #699 mapping: folder | guide | issues

Since #895 this repository holds examples only: the unit-test projects and benchmarks are removed (last commit with them: `757828f`),
unit tests are written in C++ in the engine repository. C++ GDExtensions of guides are in `minimal-test-projects/<guide>/native/`.

Source: origin/main of the old layout; guides from wiki page names; issues from the old `<issue>-<type>-<name>` folder prefixes in history (engine issues), else commit subjects (`?`).

| folder | guide | issues | moved |
|---|---|---|---|
| accessibility-settings | accessibility-settings | #27 | #706 |
| achievements | achievements | #652,#659 | #706 |
| array-capacity | array-capacity | #661,#662 | #706 |
| audio-bus-settings | audio-bus-settings | #16 | #706 |
| audio-commands | audio-commands | #75 | #706 |
| audio-device-option-button | audio-device-option-button | #500 | #706 |
| audio-device-settings | audio-device-settings | #16 | #706 |
| audio-files | audio-files | #102,#103,#104 | #699 |
| audio-mixer | audio-mixer | #74 | #706 |
| audio-player-fades-and-playlists | audio-player-fades-and-playlists | #362 | #706 |
| audio-track-information | audio-track-information | #363 | #706 |
| cached-resource-paths | cached-resource-paths | #37 | #706 |
| callable-server | callable-server | #599 | #706 |
| camera-3d-settings | camera-3d-settings | #28 | #706 |
| cfg | cfg | #612 | #706 |
| children-of-a-type | children-of-a-type | #239 | #706 |
| commands | commands | #646,#647,#650 | #706 |
| container-separation | container-separation | #600 | #706 |
| csv | csv | #5,#68,#279 | #706 |
| data-edit | data-edit | #584 | #706 |
| data-file-inspector | data-file-inspector | #278,#361 | #708 |
| data-schemas | data-schemas | #277 | #708 |
| data-table-grid | data-table-grid | #479,#527,#533,#553 | #708 |
| data-tables | data-tables | #478,#480,#497,#526,#552,#554,#555 | #708 |
| database-dock | data-docks | #481 | #708 |
| dataset-dock | data-docks | #481 | #708 |
| dialogue-and-cutscenes | dialogue-and-cutscenes | #486 | #708 |
| dialogue-graphs | dialogue-graphs | #259 | #708 |
| dialogue-speakers | dialogue-speakers | #483 | #708 |
| engine-settings | engine-settings | #26 | #708 |
| file-manifests | file-manifests | #7,#8 | #708 |
| flex-container | flex-container | #473 | #708 |
| flow-graph-debugger | flow-graph-debugger | #276 | #708 |
| flow-graph-formats | flow-graph-formats | #258 | #708 |
| flow-graph-playback | flow-graph-playback | #256 | #708 |
| flow-graphs | flow-graphs | #255 | #708 |
| font-files | font-files | #96,#365 | #708 |
| graphics-presets | graphics-presets | #25 | #708 |
| http-requests | http-requests | #100 | #708 |
| http-server | http-server | #687 | #709 |
| image-files | image-files | #101 | #708 |
| ini | ini | #5,#68 | #709 |
| input-icons | input-icons | #198 | #709 |
| input-map-settings | input-map-settings | #18,#172,#191 | #709 |
| input-settings | input-settings | #19 | #709 |
| json | json | #5,#68 | #709 |
| language-settings | language-settings | #17 | #709 |
| large-data-tables | large-data-tables | #557 | #709 |
| load-requests | load-requests | #488,#489,#490,#492 | #709 |
| load-results | load-results | #70 | #709 |
| loader-index | loader-index | #34,#53,#367 | #709 |
| locale-channels | locale-channels | #357 | #709 |
| locale-option-button | locale-option-button | #414 | #709 |
| localization-catalogs | localization-catalogs | #341 | #709 |
| localization-editor | localization-editor | #346 | #709 |
| localization | localization | #344 | #709 |
| localized-text | localized-text | #345 | #709 |
| markdown | markdown-validation | #617 | #709 |
| mask-2d | mask2d | #627 | #709 |
| node-tables | node-tables | #614 | #709 |
| opus-audio | opus-audio | #195,#199 | #710 |
| packed-array-views | packed-array-views | #670,#681,#682 | #706 |
| path-prefixes | path-prefixes | #3 | #710 |
| pck-packages | pck-packages | #10,#85,#86 | #710 |
| performance-recorder | performance-recorder | #78,#79,#80 | #710 |
| physics-intersect-rays | physics-intersect-rays | #684 | #710 |
| process-memory | process-memory | #77 | #710 |
| record-readers-and-writers | record-readers-and-writers | #73 | #710 |
| recursive-directory-listing | recursive-directory-listing | #39 | #710 |
| render-effect-settings | render-effect-settings | #24 | #710 |
| render-quality-settings | render-quality-settings | #21 | #710 |
| resource-database | resource-database | #9 | #710 |
| resource-format-limits | resource-format-limits | #2,#367 | #710 |
| resource-paths | resource-paths | #1 | #710 |
| scene-formats | scene-formats | #95 | #710 |
| scene-transitions | scene-transitions | #491 | #710 |
| screenshots | screenshots | #237 | #710 |
| seeds | seeds | #11 | #710 |
| settings-servers | settings-servers | #15,#71,#189 | #699 |
| shadow-settings | shadow-settings | #23 | #710 |
| simple-resource-formats | simple-resource-formats | #35 | #710 |
| sprite-sheet | sprite-sheet | #50,#51 | #710 |
| sqlite | sqlite | #252 | #712 |
| statistics | statistics | #651,#659 | #712 |
| streaming-assets | streaming-assets | #88,#89,#90,#91 | #712 |
| subtitle-display | subtitle-display | #324,#446 | #712 |
| subtitle-player | subtitle-player | #260 | #712 |
| subtitles-dock | subtitles-dock | #487 | #712 |
| subtitles | subtitles | #227,#233,#322 | #712 |
| text-files | text-files | #612 | #712 |
| text-insertion | text-insertion | #342 | #712 |
| text-localization | text-localization | #343 | #712 |
| text-serialization | text-serialization | #5,#68,#268 | #712 |
| text-to-speech | text-to-speech | #12,#76 | #712 |
| texture-settings | texture-settings | #22 | #712 |
| texture-streaming-settings | texture-streaming-settings | #22 | #712 |
| tile-map-path-graph-debug | tile-map-path-graph-debug | #283 | #712 |
| tile-map-pathfinding | tile-map-pathfinding | #282 | #712 |
| tile-map-quadrants | tile-map-quadrants | #613 | #712 |
| tileset-coordinate-axes | tileset-coordinate-axes | #228 | #712 |
| timers | timers | #379 | #712 |
| toml | toml | #36 | #713 |
| truely-version | truely-version | #265 | #713 |
| tts-persona-settings | tts-persona-settings | #29 | #713 |
| user-class-rows-csharp | load-rows-into-your-own-classes | #591 | #713 |
| user-class-rows-gdextension | load-rows-into-your-own-classes | #592 | #661 |
| user-class-rows | load-rows-into-your-own-classes | #590,#591,#592 | #713 |
| video-files | video-files | #105 | #713 |
| viewport-registry | viewport-registry | #251 | #713 |
| webm-video | webm-video | #196,#200,#201 | #699 |
| window-settings | window-settings | #20 | #713 |
| world-space-progress-bars | world-space-progress-bars | #285 | #713 |
| xml | xml | #68 | #713 |
| xr-settings | xr-settings | #30 | #713 |
| yaml | yaml | #155 | #713 |

Guide notes (resolved by topic, not `?`): database-dock, dataset-dock -> data-docks; mask-2d -> mask2d; markdown -> markdown-validation; user-class-rows* -> load-rows-into-your-own-classes. Issue numbers below 100 in commit subjects were engine PR numbers and were dropped.

Note user-class-rows (#713): `user-class-rows` and `user-class-rows-csharp` were one unit-test project (`Test.cs` derived from `TestCsharp`, the C# part of -csharp) and one guide (`ExampleCsharp` has its own scene `example_csharp_cs.tscn`, not run by the runner). `user-class-rows-gdextension` moved with #661 (the `Array(int)` constructor that made `Array(Variant)` ambiguous in godot-cpp's `typed_array.hpp`, MSVC error C2440, became the static `Array.with_capacity()`): the sources are in `unit-test-projects/load-rows-into-your-own-classes/native/`, built by `tools/run-project.ps1` before the import; its tests are `scripts/gd/TestNative.gd`, the base of `Test.gd`; the guide example `ExampleNative.gd` has its own scene `example_native_gd.tscn`, not run by the runner. -csharp had only test_cs, -gdextension only test_gd.

## Not feature folders
Resolved by #695; the old project folder is gone.
- `checks`: FeatureTest base and run scripts, no guide. Replaced by `tools/`; deleted.
- `_feature-template`: template. Replaced by `tools/templates/guide/`; deleted.
- `threaded-save-bench`: benchmark of #689 (PERFORMANCE), no guide, no feature API. Removed with #895.
- `canvas-culling`: only `sprites.tscn`/`y_sort.tscn`, no `test_*`; PERFORMANCE #620. Removed with #895.
- Count by origin/main: 116 feature rows.

## Wiki guides without a folder
Flow-Graph-Editor, Folder-Colors, Property-Filter, Keep-Comments-YAML, INI-Dock, Data-Grid, Data-Formats-Tree-Model (Video-* pages are moved stubs). Recommendation: list them as "no project" (editor UI or covered by another row, e.g. Data-Grid by data-table-grid, INI-Dock by ini) so "every feature has a sample" stays checkable.

## Open Questions
- `cfg`: no CFG guide page, only Class-CFG; no own issue, #612 is shared. Recommendation: guide `cfg` (format class like ini/json), write the wiki guide in its batch, keep #612.
- `http-server`, `packed-array-views`, `physics-intersect-rays`: wiki guides of these names exist; resolved, no question.
- `truely-version`: no guide yet. Recommendation: new short guide `truely-version` (not releases/building, those are process pages); keep #265.
