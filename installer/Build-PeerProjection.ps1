#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Stage,
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$refs = Join-Path $project 'references/game'
$root = [IO.Path]::GetFullPath($Stage)
$out = Join-Path $root 'peer'
if (Test-Path -LiteralPath $out) { throw 'Use a fresh staging directory.' }
$artifacts = Join-Path $root 'private-peer-build'
& $Dotnet build (Join-Path $project 'server/native/FreeHearthstone.PeerBoard') -c Release --artifacts-path $artifacts -p:NuGetAudit=false -p:DebugSymbols=false -p:DebugType=none -p:CopyLocalLockFileAssemblies=true --nologo -v:q -clp:ErrorsOnly
if ($LASTEXITCODE) { throw 'Peer adapter build failed.' }
$bin = Join-Path $artifacts 'bin/FreeHearthstone.PeerBoard/release'
[void][IO.Directory]::CreateDirectory($out)
foreach ($item in '0Harmony.dll','FreeHearthstone.PeerBoard.dll') {
    [IO.File]::Copy((Join-Path $bin $item),(Join-Path $out $item),$false)
}
# Do not stage the native references themselves. The runtime reads the verified local copy only.
$known = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'tested-client.json') -Raw | ConvertFrom-Json -AsHashtable)
$refsToPin = @('Assembly-CSharp.dll','blizzard.bgsclient.dll','blizzard.bgssdk.dll','Blizzard.T5.Core.dll',
    'Blizzard.T5.Game.dll','Blizzard.T5.JobQueue.dll','Blizzard.T5.MiniJSON.dll','Blizzard.T5.ServiceLocator.dll',
    'UnityEngine.CoreModule.dll','UnityEngine.dll','UnityEngine.IMGUIModule.dll','UnityEngine.InputLegacyModule.dll',
    'UnityEngine.PhysicsModule.dll','UnityEngine.ScreenCaptureModule.dll')
$lines = foreach ($name in $refsToPin) {
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $refs $name)).Hash
    if ((Get-FileHash -LiteralPath (Join-Path $bin $name)).Hash -ne $hash) { throw "Build reference mismatch $name" }
    if ($name -in 'Assembly-CSharp.dll','blizzard.bgsclient.dll' -and ($known | ConvertTo-Json -Depth 8) -notmatch $hash) {
        throw "Unapproved build reference $name"
    }
    "$hash  $name"
}
[IO.File]::WriteAllLines((Join-Path $out 'references.sha256'),[string[]]$lines,[Text.Encoding]::ASCII)
Write-Output "Verified $($lines.Count) local references. Staged only adapter, Harmony and checksums."
