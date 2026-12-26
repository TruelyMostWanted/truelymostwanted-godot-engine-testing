#!/usr/bin/env bash
# run.sh <Godot console exe with .NET of the feature>
# Headless: builds the C#, imports, then runs PLAY-0 in GDScript and in C#, beside each other.
# One line per check. Ends with 1 on a red or missing check, a failed build or import, or an ERROR in a console.
# Works on a copy with its own user folders, so this folder and the settings of the user stay as they are.
# NuGet cache: NUGET_PACKAGES when set, else a new one in the copy. Takes no build lock: the caller holds it.
exe=${1:?usage: run.sh <godot console exe>}
[ -f "$exe" ] || { echo "run.sh: no such file: $exe"; exit 1; }
exe=$(cd "$(dirname "$exe")" && pwd)/$(basename "$exe")
here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
win() { if command -v cygpath > /dev/null; then cygpath -m "$1"; else echo "$1"; fi; }
mkdir "$work/project"
cp -r "$here"/. "$work/project"
rm -rf "$work/project/.godot"
export NUGET_PACKAGES=${NUGET_PACKAGES:-$(win "$work")/packages}
export DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false

# The C# packages beside the engine under test, else the local feed of nuget.config.
nupkgs=$(dirname "$exe")/GodotSharp/Tools/nupkgs
[ -d "$nupkgs" ] && sed -i "s#value=\"../../../nuget-local\"#value=\"$(win "$nupkgs")\"#" "$work/project/nuget.config"

errors='^(SCRIPT |USER |USER SCRIPT )?ERROR|Parse Error|Unhandled [Ee]xception'
red=0

# godot <name> <seconds> <folder of the project> <arguments...>: own user folders, log and exit code by name
godot() {
	local name=$1 seconds=$2 project=$3
	shift 3
	mkdir -p "$work/user-$name"
	APPDATA=$(win "$work/user-$name") LOCALAPPDATA=$(win "$work/user-$name") \
		timeout "$seconds" "$exe" --headless --audio-driver Dummy --path "$(win "$work/$project")" "$@" > "$work/$name.log" 2>&1
	echo $? > "$work/$name.code"
}

# judge <name> <checks that must have a line...>
judge() {
	local name=$1 log=$work/$1.log code check
	code=$(cat "$work/$1.code")
	shift
	grep -E '^(PASS|FAIL) ' "$log"
	grep -qE '^FAIL ' "$log" && red=1
	for check in "$@"; do
		grep -qE "^(PASS|FAIL) (\[PLAY-[0-9]\] )?$check([ :]|$)" "$log" || { echo "FAIL $check ($name): no result"; red=1; }
	done
	[ "$code" = 0 ] || { echo "FAIL $name: exit $code"; tail -5 "$log"; red=1; }
	if grep -qE "$errors" "$log"; then
		echo "FAIL $name: $(grep -cE "$errors" "$log") error lines in the console"
		grep -A3 -E "$errors" "$log" | head -20
		red=1
	fi
}

if ! timeout 240 dotnet build "$(win "$work/project")/SetCachedMethods.csproj" -nologo -v q -nodeReuse:false -p:UseSharedCompilation=false --disable-build-servers > "$work/build.log" 2>&1; then
	echo "FAIL C# build"; grep -E 'error' "$work/build.log" | sort -u | head -15; exit 1
fi
godot import 180 project --import
judge import

godot game-gd 60 project res://scenes/test_gd.tscn &
godot game-cs 60 project res://scenes/test_cs.tscn &
wait
judge game-gd loaded_icon_shows_at_once
judge game-cs loaded_icon_shows_at_once

echo "run.sh: $([ $red = 0 ] && echo GREEN || echo RED), ${SECONDS}s"
exit $red
