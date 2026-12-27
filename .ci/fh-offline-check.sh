#!/usr/bin/env bash
# Disposable non-root Linux SDK container. Only vetted source + toolchains are mounted.
set -euo pipefail
umask 077
test "$(id -u)" != 0
test "$(ls /sys/class/net)" = lo
test "$(dotnet --version)" = 10.0.402
mkdir -p /tmp/{src,home,feed,py,packages,work}
tar --no-same-owner -xzf /input/source.tgz -C /tmp/src
tar --no-same-owner -xzf /input/py311.tgz -C /tmp/py
tar --no-same-owner -xf /input/feed.tar -C /tmp/feed
(cd /tmp/feed && sha256sum -c --quiet --strict SHA256SUMS.txt)
cat > /tmp/py/bin/python3 <<'PYTHON'
#!/bin/sh
export PYTHONHOME=/tmp/py PYTHONDONTWRITEBYTECODE=1
export LD_LIBRARY_PATH=/tmp/py/lib:/tmp/py:/opt/mono/usr/lib
exec /tmp/py/bin/python3.11 "$@"
PYTHON
chmod 700 /tmp/py/bin/python3
export MONO_PATH=/opt/mono/usr/lib/mono/4.5 MONO_GAC_PREFIX=/opt/mono/usr MONO_CFG_DIR=/opt/mono/etc
# The distribution Mono binary resolves $mono_libdir to its package prefix under /usr.
# Resolve the DLL map in this job's tmpfs, keeping the host and approved inputs read-only.
mkdir -p /tmp/mono-etc
cp -a /opt/mono/etc/mono /tmp/mono-etc/
sed 's|\$mono_libdir|/opt/mono/usr/lib|g' /opt/mono/etc/mono/config > /tmp/mono-etc/mono/config
test -f /opt/mono/usr/lib/libmono-native.so
grep -q 'target="/opt/mono/usr/lib/libmono-native.so"' /tmp/mono-etc/mono/config
export MONO_CFG_DIR=/tmp/mono-etc
export LD_LIBRARY_PATH=/opt/mono/usr/lib
export PATH=/tmp/py/bin:/opt/mono/usr/bin:$PATH
# Optional ABI-matched loader for the approved offline Mono package. This is scoped to
# mono only. The SDK, Python and the host keep their normal loader and libc.
if [[ -f /opt/mono/glibc/checks && -x /opt/mono/glibc/mono ]]; then
    (cd /opt/mono/glibc && sha256sum --check --quiet --strict checks)
    export PATH=/opt/mono/glibc:$PATH
fi
export HOME=/tmp/home DOTNET_CLI_HOME=/tmp/home DOTNET_ROOT=/usr/share/dotnet TMPDIR=/tmp/work
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
export NUGET_PACKAGES=/tmp/packages DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1 DOTNET_PROCESSOR_COUNT=2
export RestoreSources=/tmp/feed RestoreConfigFile=/tmp/nuget.config NuGetAudit=false
export ArenaCardPool=black-empire
printf '<configuration><packageSources><clear/><add key="offline" value="/tmp/feed"/></packageSources></configuration>' >/tmp/nuget.config
cd /tmp/src
printf 'SDK %s / interfaces %s / uid %s\n' "$(dotnet --version)" "$(ls /sys/class/net)" "$(id -u)"
python3 --version
mono --version |head -1
echo 'CI: release gate negative tests'
python3 -B tools/test_release_gate.py
python3 -B tools/test_gateway_accounts.py
echo 'PASS gateway account provisioning'
echo 'PASS release gate safeguards'
echo "CI: isolated community and compatibility tests"
python3 tests/run.py --ci --suite installer-python --suite client-setup --suite community-puzzles --suite player-downloads \
   --suite puzzle-native --suite play-settings-save --suite collection-settings \
   --suite server-core --suite server-protocol --suite server-rules --suite server-integration --suite fx-harmony \
   --artifacts /tmp/qa -j 2
echo 'CI: historical card pool'
ArenaCardPool=violet-hold dotnet run --project server/tests/FreeHearthstone.Community.Tests -c Release --artifacts-path /tmp/historical
echo 'CI: gateway binaries'
dotnet publish server/src/SoloStone.PlayerGateway -c Release -r linux-x64 --self-contained true \
   --artifacts-path /tmp/build -p:DebugType=none -p:DebugSymbols=false -v:q -o /tmp/gateway
for name in SoloStone.PlayerGateway.dll SoloStone.Server.Protocol.dll SoloStone.PlayerGateway.deps.json SoloStone.PlayerGateway.runtimeconfig.json; do
    cp "/tmp/gateway/$name" /output/
done
(cd /output && sha256sum -- *.dll *.json > hashes.txt)
echo 'PASS FreeHearthstone isolated tests and Linux gateway'
