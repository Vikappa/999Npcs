#!/usr/bin/env bash
# Builds DummyForge once from source with a private test probe. No workshop
# discovery, live save or listening server. Each case gets its own tML home.
set -euo pipefail
cd "$(dirname "$0")/.."
project="$PWD"
tml=$(realpath -e "${TML:-$HOME/snap/steam/common/.local/share/Steam/steamapps/common/tModLoader}")
df=$(realpath -e "${DUMMYFORGE:-$project/../DummyForge}")
nine=$(realpath -e "${NINENPCS_TMOD:-$project/out/NineNpcs.tmod}")
ws=$(realpath -m "${WORKSHOP:-$tml/../../workshop/content/1281930}")
cal="$ws/2824688072/2026.6/CalamityMod.tmod"
music="$ws/2824688266/2025.12/CalamityModMusic.tmod"
thor="$ws/2909886416/2026.10/ThoriumMod.tmod"
if (( $# == 0 )); then set -- none thorium calamity both; fi
mkdir -p .test
run=$(mktemp -d "$project/.test/dummy-XXXXXX")
echo "Test folder $run"
unset NINENPCS_CI NINENPCS_REPLAY NINENPCS_TEST_PORT_FILE
prepare_engine() {
    mkdir -p "$1"/{home,empty,save/Mods}
    cd "$1"
    export HOME="$PWD/home" XDG_DATA_HOME="$PWD/home/data" XDG_CONFIG_HOME="$PWD/home/config"
    export XDG_CACHE_HOME="$PWD/home/cache" DOTNET_CLI_HOME="$HOME" DOTNET_NOLOGO=1
    ln -s "$tml"/{Content,Libraries,dotnet} .
    cp "$tml"/tModLoader.{dll,deps.json,runtimeconfig*.json} "$tml/tMLMod.targets" .
    args=(tModLoader.dll -server -nosteam -tmlsavedirectory "$PWD/save" -savedirectory "$PWD/save"
        -steamworkshopfolder "$PWD/empty")
}

prepare_engine "$run"
mkdir -p src/DummyForge
cp "$nine" save/Mods/NineNpcs.tmod
cp -R "$df"/{Config,Content,Localization,Systems,UI,*.cs,*.png,build.txt,description.txt} src/DummyForge/
if [[ "${DUMMY_PATCH:-0}" == 1 ]]; then
    if grep -q "RequiredParts" src/DummyForge/Systems/ResidentBossSpace.cs 2>/dev/null; then
        echo "DummyForge source already contains the chain patch; testing it as-is"
    else
        echo "Testing the proposed DummyForge patch on the temporary copy only"
        patch --batch --forward --fuzz=0 -p1 -d src/DummyForge < "$project/tools/dummyforge-chain.patch"
    fi
    export DUMMY_SPECIAL=1
fi
# Only this temporary copy has access to internal profile and world methods.
cp "$project/tools/dummy.cs.txt" src/DummyForge/NineProbe.cs
timeout 180 ./dotnet/dotnet "${args[@]}" -build "$run/src/DummyForge" > build.log 2>&1 ||
    { tail -50 build.log; exit 1; }
tail -4 build.log
sha256sum save/Mods/{NineNpcs,DummyForge}.tmod

for mode in "$@"; do
    case "$mode" in
        none) mods=() ;;
        thorium) mods=("$thor") ;;
        calamity) mods=("$cal" "$music") ;;
        both) mods=("$cal" "$music" "$thor") ;;
        *) echo "Usage: bash tools/dummy.sh [none|thorium|calamity|both] ..." >&2; exit 2 ;;
    esac
    prepare_engine "$run/$mode"
    cp "$run"/save/Mods/{NineNpcs,DummyForge}.tmod save/Mods/
    {
        printf '["NineNpcs","DummyForge"'
        for path in "${mods[@]}"; do
            test -f "$path"
            ln -s "$path" save/Mods/
            printf ',"%s"' "$(basename "$path" .tmod)"
        done
        printf ']\n'
    } > save/Mods/enabled.json
    export NINENPCS_DUMMY="$mode"
    log=tModLoader-Logs/server.log
    timeout 240 ./dotnet/dotnet "${args[@]}" -testservermodloading DummyForge > launch.log 2>&1 ||
        { grep -E 'DummyForge.*PROBE' "$log" || true; tail -30 launch.log; exit 1; }
    grep -E 'NineNpcs.*DummyForge|DummyForge.*PROBE|Mod Load Completed' "$log"
    grep -q 'DummyForge.*PROBE PASSED' "$log"
    grep -q 'Mod Load Completed' "$log"
done
