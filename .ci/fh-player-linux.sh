#!/usr/bin/env bash
# Two isolated jobs. Only an approved ZIP digest is signed outside these jobs.
# Input files are mounted read-only by the publisher. No signing key or client DLLs.
set -euo pipefail
umask 077
[[ $(id -u) != 0 && $(ls /sys/class/net) == lo && $(dotnet --version) == 10.0.402 ]]
[[ $FH_PUBLIC =~ ^[a-f0-9]{40}$ && $FH_VERSION =~ ^0\.9\.0-preview\.[1-9][0-9]*$ ]]
[[ $FH_PHASE == candidate || $FH_PHASE == seal ]]
[[ $FH_PACK_SHA =~ ^[a-f0-9]{64}$ && $FH_INPUT_SHA =~ ^[a-f0-9]{64}$ ]]
echo "$FH_PACK_SHA  /input/source.pack" | sha256sum -c --strict
echo "$FH_INPUT_SHA  /input/materials.tgz" | sha256sum -c --strict
mkdir -p /tmp/{src,home,feed,py,packages,work,materials,build}
tar --no-same-owner -xzf /input/py311.tgz -C /tmp/py
tar --no-same-owner -xf /input/feed.tar -C /tmp/feed
(cd /tmp/feed && sha256sum -c --quiet --strict SHA256SUMS.txt)
tar --no-same-owner -xzf /input/materials.tgz -C /tmp/materials
(cd /tmp/materials && sha256sum -c --quiet --strict SHA256SUMS)
cat > /tmp/py/bin/python3 <<'PYTHON'
#!/bin/sh
export PYTHONHOME=/tmp/py PYTHONDONTWRITEBYTECODE=1
export LD_LIBRARY_PATH=/tmp/py/lib:/tmp/py:/opt/mono/usr/lib
exec /tmp/py/bin/python3.11 "$@"
PYTHON
chmod 700 /tmp/py/bin/python3
export MONO_PATH=/opt/mono/usr/lib/mono/4.5 MONO_GAC_PREFIX=/opt/mono/usr MONO_CFG_DIR=/tmp/mono-etc
mkdir /tmp/mono-etc
cp -a /opt/mono/etc/mono /tmp/mono-etc/
sed 's|\$mono_libdir|/opt/mono/usr/lib|g' /opt/mono/etc/mono/config > /tmp/mono-etc/mono/config
(cd /opt/mono/glibc && sha256sum --check --quiet --strict checks)
export LD_LIBRARY_PATH=/opt/mono/usr/lib
export PATH=/tmp/py/bin:/opt/mono/glibc:/opt/mono/usr/bin:$PATH
export HOME=/tmp/home DOTNET_CLI_HOME=/tmp/home DOTNET_ROOT=/usr/share/dotnet TMPDIR=/tmp/work
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
export NUGET_PACKAGES=/tmp/packages DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_PROCESSOR_COUNT=2
export RestoreSources=/tmp/feed RestoreConfigFile=/tmp/nuget.config NuGetAudit=false
export ArenaCardPool=black-empire SOLOSTONE_RELEASE_TAG="platform-v$FH_VERSION"
export LANG=C.UTF-8 LC_ALL=C.UTF-8
export DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1 UseSharedCompilation=false
printf '<configuration><packageSources><clear/><add key="offline" value="/tmp/feed"/></packageSources></configuration>' >/tmp/nuget.config
cd /tmp/src
git init -q
git index-pack --stdin < /input/source.pack
git checkout --detach -q "$FH_PUBLIC"
ulimit -c 0
test "$(git rev-parse HEAD)" = "$FH_PUBLIC"
test -z "$(git status --porcelain)"
echo "CI $FH_PHASE $FH_PUBLIC $(git rev-parse 'HEAD^{tree}') $SOLOSTONE_RELEASE_TAG"
echo "SDK $(dotnet --version) / interfaces $(ls /sys/class/net) / uid $(id -u)"
unset HOU_TESTER_HOST HOU_TESTER_BOARD_KEY HOU_BOARD_SIGNER_PROFILE TestHooks SOLOSTONE_PRIVATE_TESTS
m=/tmp/materials
b=/tmp/build
common=(-c Release -p:DebugSymbols=false -p:DebugType=none -p:NuGetAudit=false -p:Deterministic=true -p:PathMap=/tmp/src=/_/ -clp:ErrorsOnly -v:q)
if [[ $FH_PHASE == candidate ]]; then
    mkdir "$b/windows-x64"
    dotnet run --project server/tests/SoloStone.Platform.Tests -c Release --artifacts-path "$b/platform-tests"
    python3 -B installer/compose_runtime.py --baseline "$m/baseline.zip" \
        --components "$m/components" --launcher "$m/launcher" --unicode-loader "$m/MonoMod.Utils.dll" \
        --version "$FH_VERSION" --revision "$FH_PUBLIC" --output "$b/runtime.zip" > "$b/pins.json"
    dotnet run --project installer/ArenaCardIndex -c Release --artifacts-path "$b/index" -- "$b/catalog.tsv" "$m/names.json"
    python3 -B tools/constructed_ids.py "$m/names.json" --check
    # Use the same CRLF data as the reviewed Windows arena build after a full row comparison.
    python3 -B - <<'PY'
from pathlib import Path
fresh=Path("/tmp/build/catalog.tsv")
known=Path("/tmp/materials/catalog.tsv")
if fresh.read_bytes().replace(b"\r\n", b"\n") != known.read_bytes().replace(b"\r\n", b"\n"):
    raise SystemExit("card index does not match approved desktop")
fresh.write_bytes(known.read_bytes())
PY
    dotnet build server/tests/SoloStone.Server.Rules.Tests --artifacts-path "$b/proof" -p:EngineSource=true "${common[@]}"
    proof="$b/proof/bin/SoloStone.Server.Rules.Tests/release/SoloStone.Server.Rules.Tests.dll"
    dotnet "$proof" --card-coverage-index "$b/catalog.tsv"
    dotnet "$proof" --card-coverage-report "$b/report"
    python3 -B tools/wild_coverage.py "$b/catalog.tsv" "$m/names.json" "$b/coverage" \
        --profiles "$b/report/printing-profiles.black-empire.tsv" --native-plays "$m/native-play-ids.txt" \
        --classic-coverage "$m/classic-plays.tsv"
    export FreeCardIndex="$b/catalog.tsv" FreeProjection="$m/peer"
    dotnet build installer/FreeHearthstone.Cli --artifacts-path "$b/cli" "${common[@]}"
    pwsh -NoProfile -File server/Build-Lab.ps1 -OutDir "$b/publish"
    pwsh -NoProfile -File server/Pack-Lab.ps1 -OutDir "$b/package" -WindowsBuild "$b/publish"
    cp "$b/runtime.zip" "$b/package/SoloStone-Sandbox-win-x64.zip"
    (cd "$b/package" && sha256sum SoloStone-Sandbox-win-x64.zip >> SHA256SUMS.txt)
    pwsh -NoProfile -File installer/Build-ClientSetup.ps1 -Directory "$b/package" -Role play \
        -Endpoint '127.0.0.1:17890' -ArenaBundle "$m/solostone-arena.exe" -ArenaCardIndex "$b/catalog.tsv"
    cp "$b/package/SoloStone-Play.exe" "$b/windows-x64/FreeHearthstone.exe"
    cp "$b/cli/bin/FreeHearthstone.Cli/release/fh.exe" "$b/windows-x64/fh.exe"
    printf '[]' > "$b/windows-x64/FreeHearthstone.servers.json"
    python3 -B tools/check_build_paths.py "$b/windows-x64/FreeHearthstone.exe" "$b/windows-x64/fh.exe" \
        "$m/components/SoloStone.Plugin.dll" "$m/components/SabberStoneCore.dll" \
        "$b/publish/player/SoloStone.MatchLab.dll" "$m/peer/FreeHearthstone.PeerBoard.dll"
    localplay=$(find /tmp/work -path '*/practice/SoloStone.LocalPlay.dll' -print)
    test -f "$localplay"
    # Host only the shipped managed stdio API on Linux. Windows Forms and native
    # runtime files in the win-x64 publish directory cannot be loaded by Linux.
    dotnet build .ci/stdio-probe/Probe.csproj "${common[@]}" -o "$b/probe"
    cp "$(dirname "$localplay")"/{SoloStone.*.dll,SabberStoneCore.dll} "$b/probe/"
    cmp "$localplay" "$b/probe/SoloStone.LocalPlay.dll"
    cat > "$b/probe/stdio" <<'RUN'
#!/bin/sh
exec dotnet /tmp/build/probe/Probe.dll "$@"
RUN
    chmod 700 "$b/probe/stdio"
    printf '{"name":"system_info"}\n' | "$b/probe/stdio" jsonl > "$b/tool-info.json"
    python3 -B - <<'PY'
import sys,json,os
from pathlib import Path
sys.path.insert(0,"tools")
from verify_free_client import rpc
row=json.loads(Path("/tmp/build/tool-info.json").read_bytes())
assert row["ok"] and row["result"]["cards"]>17000 and row["result"]["puzzles"]==14
assert row["result"]["version"]==os.environ["SOLOSTONE_RELEASE_TAG"]
rpc(Path("/tmp/build/probe/stdio"))
PY
    python3 -B installer/package_free_windows.py "$b" "$FH_VERSION" "$FH_PUBLIC"
    cp "$b"/delivery/* "$b"/{pins,tool-info}.json /output/
    echo "PASS candidate $FH_PUBLIC $SOLOSTONE_RELEASE_TAG"
else
    test -s /input/windows-x64.txt
    cp /input/{BUILD.json,FreeHearthstone-Windows-x64.zip,windows-x64.txt} /output/
    cd /output
    zip=$PWD/FreeHearthstone-Windows-x64.zip
    sha=$(sha256sum "$zip" | cut -d' ' -f1)
    test "$(sed -n 2p windows-x64.txt)" = "$SOLOSTONE_RELEASE_TAG"
    test "$(sed -n 3p windows-x64.txt)" = "$(stat -c %s "$zip")"
    test "$(sed -n 4p windows-x64.txt)" = "$sha"
    cd /tmp/src
    python3 -B - <<'PY'
import json, hashlib, os, zipfile
from pathlib import Path
p=Path('/output')
data=json.loads((p/'BUILD.json').read_bytes())
assert data['source']==os.environ['FH_PUBLIC'] and data['version']==os.environ['SOLOSTONE_RELEASE_TAG']
assert data['archive']=='FreeHearthstone-Windows-x64.zip'
z=p/data['archive']
assert z.stat().st_size==data['bytes'] and hashlib.sha256(z.read_bytes()).hexdigest()==data['sha256']
with zipfile.ZipFile(z) as ar:
    assert ar.read('FreeHearthstone.servers.json')==b'[]'
    assert len(ar.namelist())==len(data['members']) and set(ar.namelist())==set(data['members'])
    for k,v in data['members'].items():
        raw=ar.read(k)
        assert v==dict(sha256=hashlib.sha256(raw).hexdigest(),bytes=len(raw))
PY
    for kind in Portable Setup;do
        dotnet build "installer/FreeHearthstone.$kind" "${common[@]}" --artifacts-path "$b/wrappers" \
            "-p:PackageZip=$zip" "-p:PackageSha256=$sha" "-p:PortableVersion=$FH_VERSION" \
            "-p:DistributionTag=$SOLOSTONE_RELEASE_TAG" -p:SignedFeed=/output/windows-x64.txt
        cp "$b/wrappers/bin/FreeHearthstone.$kind/release/FreeHearthstone-$kind.exe" /output/
    done
    python3 -B tools/check_build_paths.py /output/FreeHearthstone-{Portable,Setup}.exe
    (cd /output && sha256sum FreeHearthstone-{Windows-x64.zip,Portable.exe,Setup.exe} > SHA256SUMS.txt && sha256sum --check --strict SHA256SUMS.txt)
    echo "PASS seal $FH_PUBLIC $SOLOSTONE_RELEASE_TAG"
fi
