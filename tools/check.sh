#!/usr/bin/env bash
# Developer-only test. The delivered tmod uses the normal Mods menu.
set -euo pipefail
cd "$(dirname "$0")/.."
project="$PWD"
TML="${TML:-$HOME/snap/steam/common/.local/share/Steam/steamapps/common/tModLoader}"
WS="${WORKSHOP:-$TML/../../workshop/content/1281930}"
cal="$WS/2824688072/2026.6/CalamityMod.tmod"
music="$WS/2824688266/2025.12/CalamityModMusic.tmod"
thor="$WS/2909886416/2026.10/ThoriumMod.tmod"
if [[ "$1" == matrix || "$1" == reload ]]; then
    if [[ "$1" == matrix ]]; then shift; fi
    if (( $# == 0 )); then
        set -- none thorium calamity both dummy dummy-thorium dummy-calamity dummy-both
    fi
    # Freeze one copy across all cases, even if a concurrent build updates out/.
    mkdir -p .test
    bundle=$(mktemp -d "$project/.test/bundle-XXXXXX")
    cp out/NineNpcs.tmod "$bundle/"
    for mode in "$@"; do
        if [[ $mode == dummy || $mode == dummy-* ]]; then
            if [[ -n ${DUMMY_TMOD:-} ]]; then
                cp "$DUMMY_TMOD" "$bundle/DummyForge.tmod"
            else
                bash tools/build-dummy.sh "$bundle/DummyForge.tmod"
            fi
            break
        fi
    done
    sha256sum "$bundle"/*.tmod | tee "$bundle/sha256.txt"
    unset NINENPCS_CI NINENPCS_REPLAY NINENPCS_DUMMY NINENPCS_TEST_PORT_FILE

    require_log() {
        grep -Fq "$2" "$1" || { echo "Missing '$2' in $PWD/$1" >&2; exit 1; }
    }

    verify_case() {
        local log proof
        local chains=("EaterOfWorlds mode=0 67" "EaterOfWorlds mode=1 72" "EaterOfWorlds mode=2 72" "Destroyer mode=0 82")
        if grep -qx CalamityMod expected.txt; then
            chains+=("DevourerOfGods mode=0 102" "DesertScourge mode=0 17" "StormWeaver mode=0 31"
                "AquaticScourge mode=0 31" "Thanatos mode=0 102")
            require_log capture.log '[NineNpcs]: ASTRUM PASSED: 51 parts and split into two chains of 26'
        fi
        if grep -qx ThoriumMod expected.txt; then
            chains+=("FrostWurm mode=0 24" "VoltEel mode=0 18" "Moray mode=0 9")
        fi
        for log in capture.log replay.log; do
            # tML may silently disable a mod on load. Check the actual set on both sides.
            sed -n 's/.*\[tML\]: Adding Content: \([^ ]*\) .*/\1/p' "$log" | LC_ALL=C sort > "$log.mods"
            diff -u expected.txt "$log.mods"
            require_log "$log" 'Mod Load Completed'
            require_log "$log" '[NineNpcs]: Network configuration checks OK'
            if grep -qx CalamityMod expected.txt; then require_log "$log" '[NineNpcs]: CalamityMod:'; fi
            if grep -qx ThoriumMod expected.txt; then require_log "$log" '[NineNpcs]: ThoriumMod:'; fi
            if grep -qx DummyForge expected.txt; then require_log "$log" '[NineNpcs]: DummyForge ·'; fi
            if [[ $mode == tcp || $mode == tcpplus || $mode == extras ]]; then
                require_log "$log" '[NineNpcs]: BossesAsNPCs · 1 '
                require_log "$log" '[NineNpcs]: AlchemistNPCLite · 5 '
                grep -q 'NineNpcs.*CalValEX · [1-9]' "$log"
                if [[ $mode == tcpplus ]]; then require_log "$log" '[NineNpcs]: MarriageMod · 2 '; fi
            fi
            if grep -E '/(ERROR|FATAL)\]' "$log"; then exit 1; fi
        done
        for proof in "${chains[@]}"; do
            require_log capture.log "[NineNpcs]: CHAIN PASSED $proof parts,"
        done
        require_log capture.log '[NineNpcs]: WORMS PASSED'
        require_log capture.log '[NineNpcs]: Network boundary checks OK'
        require_log capture.log '[NineNpcs]: SyncNPC packet checks OK, 999 slots'
        require_log capture.log '[NineNpcs]: SELFTEST PASSED: 999 NPCs'
        require_log replay.log '[NineNpcs]: REPLAY PASSED: 999 NPCs'
        grep -E '\[NineNpcs\]: .*PASSED' capture.log replay.log
        echo "PASS $mode $run" | tee -a "$bundle/results.txt"
    }

    for mode in "$@"; do
        case "$mode" in
            none|dummy) mods=() ;;
            thorium|dummy-thorium) mods=("$thor") ;;
            calamity|dummy-calamity) mods=("$cal" "$music") ;;
            both|dummy-both|reload) mods=("$thor" "$cal" "$music") ;;
            extras|tcp|tcpplus) mods=("$thor" "$cal" "$music"
                "$WS/2689434541/2026.10/BossesAsNPCs.tmod"
                "$WS/2599842771/2025.10/AlchemistNPCLite.tmod"
                "$WS/2824688804/2026.6/CalValEX.tmod") ;;
            *) echo "Unknown configuration: $mode" >&2; exit 2 ;;
        esac
        if [[ $mode == dummy || $mode == dummy-* ]]; then mods+=("$bundle/DummyForge.tmod"); fi
        if [[ $mode == tcpplus ]]; then mods+=("$WS/3809660102/2026.8/MarriageMod.tmod"); fi
        (
            run=$(mktemp -d "$project/.test/$mode-XXXXXX")
            echo "Testing $mode in $run"
            cd "$run"
            mkdir -p home empty save/Mods
            export HOME="$run/home" XDG_DATA_HOME="$run/home/data" XDG_CONFIG_HOME="$run/home/config"
            export XDG_CACHE_HOME="$run/home/cache" DOTNET_CLI_HOME="$HOME" DOTNET_NOLOGO=1
            for path in Content Libraries dotnet; do ln -s "$TML/$path" "$path"; done
            cp "$TML"/tModLoader.{dll,deps.json,runtimeconfig.json,runtimeconfig.dev.json} .
            cp "$bundle/NineNpcs.tmod" save/Mods/
            names=(ModLoader NineNpcs)
            {
                printf '["NineNpcs"'
                for mod in "${mods[@]}"; do
                    test -f "$mod" || { echo "Missing $mod" >&2; exit 1; }
                    ln -s "$mod" save/Mods/
                    name=$(basename "$mod" .tmod)
                    names+=("$name")
                    if [[ $mode != reload ]]; then printf ',"%s"' "$name"; fi
                done
                printf ']\n'
            } >save/Mods/enabled.json
            printf '%s\n' "${names[@]}" | LC_ALL=C sort >expected.txt
            if [[ $mode == reload ]]; then
                python3 "$project/tools/reload.py"
                exit
            fi
            export NINENPCS_CI=1
            args=(tModLoader.dll -server -nosteam -steamworkshopfolder "$run/empty" -testservermodloading NineNpcs)
            if [[ $mode == extras ]]; then
                # Preserve the optional file-based capture/replay regression.
                for pass in capture replay; do
                    if [[ $pass == capture ]]; then export NINENPCS_REPLAY=0; else export NINENPCS_REPLAY=1; fi
                    timeout 240 ./dotnet/dotnet "${args[@]}" -tmlsavedirectory "$run/save" -savedirectory "$run/save" \
                        >"$pass.stdout" 2>&1 || { tail -30 "$pass.stdout"; exit 1; }
                    cp tModLoader-Logs/server.log "$pass.log"
                done
            else
                export NINENPCS_TEST_PORT_FILE="$run/test.port"
                mkdir -p peer/home
                cp -a save peer/
                cp tModLoader.* peer/
                for path in Content Libraries dotnet; do ln -s "$TML/$path" "peer/$path"; done
                NINENPCS_REPLAY=0 timeout 300 ./dotnet/dotnet "${args[@]}" -tmlsavedirectory "$run/save" \
                    -savedirectory "$run/save" >capture.stdout 2>&1 &
                server=$!
                trap 'kill "$server" 2>/dev/null || true' EXIT
                for ((i=0;i<600;i++)); do
                    if [[ -s test.port ]]; then break; fi
                    if ! kill -0 "$server" 2>/dev/null; then tail -30 capture.stdout; exit 1; fi
                    sleep 0.2
                done
                test -s test.port || { tail -30 capture.stdout; exit 1; }
                echo "TCP loopback ready"
                (
                    cd peer
                    export HOME="$run/peer/home" XDG_DATA_HOME="$run/peer/home/data" XDG_CONFIG_HOME="$run/peer/home/config"
                    export XDG_CACHE_HOME="$run/peer/home/cache" DOTNET_CLI_HOME="$HOME"
                    NINENPCS_REPLAY=1 timeout 175 ./dotnet/dotnet "${args[@]}" -tmlsavedirectory "$run/peer/save" \
                        -savedirectory "$run/peer/save" >replay.stdout 2>&1
                ) || { tail -30 peer/replay.stdout; tail -30 capture.stdout; exit 1; }
                wait "$server" || { tail -30 capture.stdout; exit 1; }
                trap - EXIT
                cp tModLoader-Logs/server.log capture.log
                cp peer/tModLoader-Logs/server.log replay.log
            fi
            verify_case
        )
    done
    exit
fi
if [[ "$1" == scan || "$1" == trace ]]; then
    if [[ "$1" == trace ]]; then export NINENPCS_TRACE=1; fi
    shift
    dotnet build tools/Audit.csproj -c Release --source "$HOME/.nuget/packages" -p:NuGetAudit=false
    if (( $# == 0 )); then
        set -- "$WS/2689434541/2026.10/BossesAsNPCs.tmod" "$WS/2599842771/2025.10/AlchemistNPCLite.tmod" \
            "$WS/2824688804/2026.6/CalValEX.tmod" "$WS/3809660102/2026.8/MarriageMod.tmod"
    fi
    dotnet tools/bin/Release/net10.0/Audit.dll --scan "$@"
    exit
fi
if [[ "$1" == audit ]]; then
    dotnet build tools/Audit.csproj -c Release --source "$HOME/.nuget/packages" -p:NuGetAudit=false
    dotnet tools/bin/Release/net10.0/Audit.dll "$project" "$TML/tModLoader.dll" "$cal" "$thor"
    exit
fi
mkdir -p .test out
run="$(mktemp -d "$project/.test/run-XXXXXX")"
echo "Test folder $run"
mkdir -p "$run"/{src,home,empty,save/Mods}
# Keep a stable modSource in the release package for tML's icon preview.
source_dir="$project/NineNpcs"
if [[ "$1" != official ]]; then
    cp -r NineNpcs "$run/src/"
    source_dir="$run/src/NineNpcs"
fi
cd "$run"
export HOME="$run/home" XDG_DATA_HOME="$run/home/data" XDG_CONFIG_HOME="$run/home/config"
export DOTNET_CLI_HOME="$HOME" DOTNET_NOLOGO=1
for path in Content Libraries dotnet; do ln -s "$TML/$path" "$path"; done
cp "$TML"/tModLoader.{dll,deps.json,runtimeconfig.json,runtimeconfig.dev.json} "$TML/tMLMod.targets" .
args=(tModLoader.dll -server -nosteam -tmlsavedirectory "$run/save" -savedirectory "$run/save" -steamworkshopfolder "$run/empty")
./dotnet/dotnet "${args[@]}" -build "$source_dir" > build.log 2>&1 || { tail -60 build.log; exit 1; }
tail -10 build.log
if [[ "$1" == patterns ]]; then
    cp -r "$project/tools/SlotExamples" "$run/src/"
    ./dotnet/dotnet "${args[@]}" -build "$run/src/SlotExamples" > example.log 2>&1 || { tail -30 example.log; exit 1; }
    echo '["NineNpcs","SlotExamples"]' >save/Mods/enabled.json
elif [[ "$1" == sample ]]; then
    for path in "$WS/2689434541/2026.10/BossesAsNPCs.tmod" "$WS/2599842771/2025.10/AlchemistNPCLite.tmod" "$WS/3809660102/2026.8/MarriageMod.tmod"; do
        ln -s "$path" save/Mods/
    done
    echo '["NineNpcs","AlchemistNPCLite","BossesAsNPCs","MarriageMod"]' >save/Mods/enabled.json
elif [[ "$1" == official ]]; then
    for mod in "$cal" "$thor" "$music"; do ln -s "$mod" save/Mods/; done
    echo '["NineNpcs","ThoriumMod","CalamityMod","CalamityModMusic"]' >save/Mods/enabled.json
else
    echo '["NineNpcs"]' >save/Mods/enabled.json
fi
unset NINENPCS_TEST_PORT_FILE NINENPCS_REPLAY
export NINENPCS_CI=1
timeout 240 ./dotnet/dotnet "${args[@]}" -testservermodloading NineNpcs > launch.log 2>&1 || {
    tail -45 launch.log
    tail -35 tModLoader-Logs/server.log
    exit 1
}
grep -Ei '\[NineNpcs\]|Mod Load Completed|\[Main Thread/ERROR\]' tModLoader-Logs/server.log | tail -30
grep -q 'NineNpcs.*SELFTEST PASSED' tModLoader-Logs/server.log
grep -q 'Mod Load Completed' tModLoader-Logs/server.log
if grep -E '/(ERROR|FATAL)\]' tModLoader-Logs/server.log; then exit 1; fi
if [[ "$1" == patterns ]]; then
    grep 'SlotExamples.*PATTERNS PASSED' tModLoader-Logs/server.log
fi
if [[ "$1" == official ]]; then
    grep -q 'NineNpcs.*CalamityMod 2.2.4' tModLoader-Logs/server.log
    grep -q 'NineNpcs.*ThoriumMod 1.7.3.0' tModLoader-Logs/server.log
    cp tModLoader-Logs/server.log capture.log
    NINENPCS_REPLAY=1 timeout 240 ./dotnet/dotnet "${args[@]}" -testservermodloading NineNpcs > replay.log 2>&1 || {
        tail -40 replay.log
        exit 1
    }
    grep 'NineNpcs.*REPLAY PASSED' tModLoader-Logs/server.log
    grep -q 'Mod Load Completed' tModLoader-Logs/server.log
    if grep -E '/(ERROR|FATAL)\]' tModLoader-Logs/server.log; then exit 1; fi
    if [[ -f "$project/out/NineNpcs.tmod" ]]; then
        previous="$(sha256sum "$project/out/NineNpcs.tmod" | cut -d ' ' -f 1)"
        mkdir -p "$project/backups/$previous"
        cp "$project/out/NineNpcs.tmod" "$project/backups/$previous/"
    fi
    cp save/Mods/NineNpcs.tmod "$project/out/"
fi
