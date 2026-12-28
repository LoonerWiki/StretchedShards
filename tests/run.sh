#!/bin/bash
# Run the Mono player on a disposable copy with private, muted preferences.
set -eu
cd "$(dirname "$0")/../.."
root=$PWD
if [[ -n ${STRETCHED_SHARDS_IMAGES:-} ]]; then
    export STRETCHED_SHARDS_IMAGES=$(realpath -m -- "$STRETCHED_SHARDS_IMAGES")
fi
tmp=$(mktemp -d "${TMPDIR:-/tmp/opencode}/stretched-shards.XXXXXXXX")
trap 'rm -rf -- "$tmp"' EXIT
plugins=$tmp/BepInEx/plugins
mkdir -p "$plugins" "$tmp/BepInEx/config"
cp -a --reflink=auto BalloonPumpSimulator.x86_64 UnityPlayer.so libdecor*.so* \
    BalloonPumpSimulator_Data libdoorstop.so "Play Modded.sh" "$tmp/"
cp -a BepInEx/core "$tmp/BepInEx/"
cp BepInEx/config/BepInEx.cfg "$tmp/BepInEx/config/"
case "${1:-}" in
    "") StretchedShards/build.sh "$plugins" ;;
    --installed)
        cp BepInEx/plugins/*.dll "$plugins/"
        cp -a --reflink=auto CustomCharacters "$tmp/" ;;
    *) echo "Use $0 [--installed]" >&2; exit 2 ;;
esac
refs=(-r:BepInEx/core/BepInEx.dll -r:BepInEx/core/0Harmony.dll)
for dll in mscorlib System System.Core netstandard Assembly-CSharp UnityEngine \
           UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule; do
    refs+=("-r:BalloonPumpSimulator_Data/Managed/$dll.dll")
done
mcs -noconfig -nostdlib -langversion:7.2 -target:library "${refs[@]}" \
    -out:"$plugins/CheckStretchedShards.dll" StretchedShards/tests/CheckStretchedShards.cs
cd "$tmp"
log=BepInEx/LogOutput.log
if ! timeout 90 bash "$root/CharacterTools/tests/quiet-game.sh" "./Play Modded.sh" -batchmode \
    -noaudio -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$tmp/player.log" \
    >console.log 2>&1 || ! grep -q '^PASS' result.txt ||
    grep -qE '^\[Error|^\[Warning:(Stretched Shards|Printed Shreds)|Exception:' "$log" ||
    grep -qE 'Caught fatal signal|Invalid AABB' player.log; then
    tail -n 25 console.log player.log "$log" result.txt | cut -c1-220
    exit 1
fi
grep -E 'Stretched Shards|Printed Shreds|Carousel:' "$log"
cat result.txt
