#!/bin/bash
# run.sh <godot-console-exe>: imports and exports this folder as a PCK ("Export all resources"), then runs m.gd from the PCK.
G="$1"; [ -n "$G" ] || { echo "usage: run.sh <godot console exe>"; exit 2; }
W=$(mktemp -d); cp -r "$(dirname "$0")"/. "$W"/ && cd "$W" || exit 2
timeout 200 "$G" --headless --path . --import > import.log 2>&1
timeout 200 "$G" --headless --path . --export-pack W out.pck > export.log 2>&1
mkdir -p run && cp out.pck run/ && cd run
timeout 60 "$G" --headless --main-pack out.pck -s res://m.gd > ../run.log 2>&1
code=$?
cat ../run.log | grep -aE "PASS|FAIL|passed|ERROR|WARNING" | cut -c1-200
cd /; rm -rf "$W"
exit $code
