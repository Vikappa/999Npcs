#!/usr/bin/env bash
# Build the DummyForge package from the current source tree (since 29 dicembre
# 2026 the source permanently includes tools/dummyforge-chain.patch) in a
# private tML source/save tree. The instrumented probe in tools/dummy.sh is
# separate from this build.
set -euo pipefail
if [[ $# != 1 || $1 != /*.tmod ]]; then
    echo "Usage: bash tools/build-dummy.sh /absolute/path/DummyForge.tmod" >&2
    exit 2
fi
cd "$(dirname "$0")/.."
project="$PWD"
tml=$(realpath -e "${TML:-$HOME/snap/steam/common/.local/share/Steam/steamapps/common/tModLoader}")
src=$(realpath -e "${DUMMYFORGE:-$project/../DummyForge}")
dest=$(realpath -m "$1")
if [[ $dest == "$src"/* || -d $dest ]]; then
    echo "Select a package path outside the DummyForge source tree" >&2
    exit 2
fi
mkdir -p .test
run=$(mktemp -d "$project/.test/build-dummy-XXXXXX")
echo "Building DummyForge from $src in $run"
cd "$run"
mkdir -p src/DummyForge home empty save/Mods
unset NINENPCS_CI NINENPCS_REPLAY NINENPCS_DUMMY NINENPCS_TEST_PORT_FILE
export HOME="$run/home" XDG_DATA_HOME="$run/home/data" XDG_CONFIG_HOME="$run/home/config"
export XDG_CACHE_HOME="$run/home/cache" DOTNET_CLI_HOME="$HOME" DOTNET_NOLOGO=1
ln -s "$tml"/{Content,Libraries,dotnet} .
cp "$tml"/tModLoader.{dll,deps.json,runtimeconfig*.json} "$tml/tMLMod.targets" .
cp -RL "$src"/{Config,Content,Localization,Systems,UI,*.cs,*.png,*.txt} src/DummyForge/
timeout 180 ./dotnet/dotnet tModLoader.dll -server -nosteam -tmlsavedirectory "$run/save" \
    -savedirectory "$run/save" -steamworkshopfolder "$run/empty" -build "$run/src/DummyForge" \
    >build.log 2>&1 || { tail -50 build.log; exit 1; }
tail -5 build.log
mkdir -p "$(dirname "$dest")"
cp save/Mods/DummyForge.tmod "$dest"
sha256sum "$dest"
