#!/usr/bin/env bash
# run.sh - pictures and editor checks of Shared Tile Cells (#786). Not part of run-checks.ps1: they need a window.
# Usage: [LOOKS="dark light 200"] run.sh <godot mono console exe> <output folder> [scenario...]
# Default: every scenario, dark. Each run gets a fresh project and fresh editor settings, one engine at a time, 180 s at most.
# Pictures: <output>/<look>/<scenario>_<state>.png. Console: <output>/logs/<look>_<scenario>.txt. Read the ERROR lines printed here.
set -u
[ $# -ge 2 ] || { sed -n '2,6p' "$0"; exit 2; }
exe=$1; mkdir -p "$2"; out=$(cd "$2" && { pwd -W 2>/dev/null || pwd; }); shift 2
here=$(cd "$(dirname "$0")" && pwd); red=0
[ -f "$exe" ] || { echo "no engine: $exe"; exit 2; }
[ $# -gt 0 ] || set -- pt_1761 pt_1765 pt_786_dock pt_786_view pt_786_game
for look in ${LOOKS:-dark}; do
  case $look in dark) preset=Default scale=1.0 id=2 ;; light) preset=Light scale=1.0 id=2 ;; 200) preset=Default scale=2.0 id=6 ;; *) echo "unknown look $look"; exit 2 ;; esac
  for n in "$@"; do
    run="$out/run/${look}_$n"; addon="$run/project/addons/playtest"; log="$out/logs/${look}_$n.txt"
    rm -rf "$run"; mkdir -p "$addon" "$run/data/Godot" "$out/logs" "$out/$look"
    cp "$here/plugin.gd" "$here/level.gd" "$here/$n.gd" "$addon/" || exit 2
    printf '[plugin]\nname="playtest"\ndescription=""\nauthor=""\nversion="1"\nscript="%s.gd"\n' "$n" > "$addon/plugin.cfg"
    printf 'config_version=5\n\n[application]\n\nconfig/name="%s"\nconfig/features=PackedStringArray("4.8")\n\n[dotnet]\n\nproject/assembly_name="playtest"\n' "$n" > "$run/project/project.godot"
    printf '[gd_resource type="EditorSettings" format=3]\n\n[resource]\ninterface/editor/localization/editor_language = "en"\ninterface/theme/style = "Modern"\ninterface/theme/color_preset = "%s"\ninterface/editor/appearance/custom_display_scale = %s\ninterface/editor/appearance/display_scale = %s\n' $preset $scale $id > "$run/data/Godot/editor_settings-4.8.tres"
    export APPDATA="$run/data" XDG_CONFIG_HOME="$run/data"
    timeout 180 "$exe" --headless --path "$run/project" --import > "$out/logs/${look}_$n.import.txt" 2>&1 || { echo "RED   $look $n: import"; red=$((red + 1)); }
    if [ "$n" = pt_786_game ]; then
      timeout 180 "$exe" --path "$run/project" --script "res://addons/playtest/$n.gd" -- "out=$out/$look" > "$log" 2>&1; code=$?
    else
      printf '\n[editor_plugins]\n\nenabled=PackedStringArray("res://addons/playtest/plugin.cfg")\n' >> "$run/project/project.godot"
      timeout 180 "$exe" --path "$run/project" --editor --single-window --resolution 1700x1000 -- "scenario=$n" "out=$out/$look" > "$log" 2>&1; code=$?
    fi
    fails=$(grep -cE '^PT .*FAIL ' "$log"); ends=$(grep -c 'scenario end' "$log")
    if [ $code = 0 ] && [ "$fails" = 0 ] && [ "$ends" = 1 ]; then state=GREEN; else state=RED; red=$((red + 1)); fi
    echo "$state $look $n: exit $code, end $ends, PASS $(grep -cE '^PT .*PASS ' "$log"), FAIL $fails"
    grep -E '^PT .*FAIL ' "$log"
    sed 's/\x1b\[[0-9;]*m//g' "$log" | grep -v '^PT ' | grep -E 'ERROR|WARNING' | sort | uniq -c
  done
done
[ $red = 0 ]
