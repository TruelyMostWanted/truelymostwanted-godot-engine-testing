#!/usr/bin/env bash
# run.sh - editor checks and pictures of Tile Cell Statistics (#2729). Not part of run-checks.ps1: they need a window.
# Usage: [LOOK=dark|light|200] run.sh <godot mono console exe> <output folder>
# Runs pt_2729 and then pt_2729_restart in the same fresh project, so the second one proves what the editor remembers.
# Pictures: <output>/<look>/. Console: <output>/logs/<scenario>.txt. Read the ERROR lines printed here. 180 s at most per scenario.
set -u
[ $# -ge 2 ] || { sed -n '2,5p' "$0"; exit 2; }
exe=$1; mkdir -p "$2"; out=$(cd "$2" && { pwd -W 2>/dev/null || pwd; })
look=${LOOK:-dark}
case $look in dark) preset=Default scale=1.0 id=2 ;; light) preset=Light scale=1.0 id=2 ;; 200) preset=Default scale=2.0 id=6 ;; *) echo "unknown look $look"; exit 2 ;; esac
here=$(cd "$(dirname "$0")" && pwd); feature="$here/.."; red=0
[ -f "$exe" ] || { echo "no engine: $exe"; exit 2; }
run="$out/run"; project="$run/project"; addon="$project/addons/playtest"
rm -rf "$run"; mkdir -p "$addon" "$run/data/Godot" "$out/logs" "$out/$look" "$project/scenes"
cp "$feature/../shared-tile-cells/playtests/plugin.gd" "$here"/*.gd "$addon/" || exit 2
cp -r "$feature/resources" "$project/" || exit 2
cp "$feature"/scenes/level*.tscn "$project/scenes/" || exit 2
printf '[gd_resource type="EditorSettings" format=3]\n\n[resource]\ninterface/editor/localization/editor_language = "en"\ninterface/theme/style = "Modern"\ninterface/theme/color_preset = "%s"\ninterface/editor/appearance/custom_display_scale = %s\ninterface/editor/appearance/display_scale = %s\n' $preset $scale $id > "$run/data/Godot/editor_settings-4.8.tres"
export APPDATA="$run/data" XDG_CONFIG_HOME="$run/data"
settings='config_version=5\n\n[application]\n\nconfig/name="pt_2729"\nconfig/features=PackedStringArray("4.8")\n\n[dotnet]\n\nproject/assembly_name="playtest"\n'
printf "$settings" > "$project/project.godot"
timeout 180 "$exe" --headless --path "$project" --import > "$out/logs/import.txt" 2>&1 || { echo "RED   import"; red=1; }
printf '\n[editor_plugins]\n\nenabled=PackedStringArray("res://addons/playtest/plugin.cfg")\n' >> "$project/project.godot"
for n in pt_2729 pt_2729_restart; do
  log="$out/logs/$n.txt"
  printf '[plugin]\nname="playtest"\ndescription=""\nauthor=""\nversion="1"\nscript="%s.gd"\n' "$n" > "$addon/plugin.cfg"
  timeout 180 "$exe" --path "$project" --editor --single-window --resolution 1700x1000 -- "scenario=$n" "out=$out/$look" > "$log" 2>&1; code=$?
  fails=$(grep -cE '^PT .*FAIL ' "$log"); ends=$(grep -c 'scenario end' "$log")
  if [ $code = 0 ] && [ "$fails" = 0 ] && [ "$ends" = 1 ]; then state=GREEN; else state=RED; red=$((red + 1)); fi
  echo "$state $n: exit $code, end $ends, PASS $(grep -cE '^PT .*PASS ' "$log"), FAIL $fails"
  grep -E '^PT .*FAIL ' "$log"
  sed 's/\x1b\[[0-9;]*m//g' "$log" | grep -v '^PT ' | grep -E 'ERROR|WARNING' | sort | uniq -c
done
[ $red = 0 ]
