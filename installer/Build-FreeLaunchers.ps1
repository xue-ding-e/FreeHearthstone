#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Stage,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string]$Revision,
    [string]$SignedFeed
)
$ErrorActionPreference = 'Stop'
$stageRoot = (Resolve-Path -LiteralPath $Stage).Path
$delivery = Join-Path $stageRoot 'delivery'
$zipName = 'FreeHearthstone-Windows-x64.zip'
$archive = Join-Path $delivery $zipName
$receipt = Get-Content -LiteralPath "$delivery/BUILD.json" -Raw | ConvertFrom-Json
if ($receipt.version -cne "platform-v$Version" -or $receipt.source -cne $Revision -or
    $receipt.archive -cne $zipName -or $receipt.bytes -ne (Get-Item -LiteralPath $archive).Length -or
    $receipt.sha256 -ne (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash) {
    throw 'The ZIP and build receipt must be from this exact release.'
}
$programs = [ordered]@{ portable = 'FreeHearthstone-Portable.exe'; setup = 'FreeHearthstone-Setup.exe' }
foreach ($name in @($programs.Values) + 'SHA256SUMS.txt') {
    if (Test-Path -LiteralPath (Join-Path $delivery $name)) { throw "Refusing to replace $name" }
}
$inputs = @{ Archive = $archive; Version = $Version; ExpectedSha256 = $receipt.sha256 }
if ($SignedFeed) { $inputs.SignedFeed = (Resolve-Path -LiteralPath $SignedFeed).Path }
& "$PSScriptRoot/Build-FreePortable.ps1" @inputs -Output "$stageRoot/portable"
& "$PSScriptRoot/Build-FreeSetup.ps1" @inputs -Output "$stageRoot/setup"
$sums = "$($receipt.sha256)  $zipName" + [char]10
foreach ($kind in $programs.Keys) {
    $name = $programs[$kind]
    $source = Join-Path "$stageRoot/$kind" $name
    $target = Join-Path $delivery $name
    [IO.File]::Copy($source, $target, $false)
    $digest = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($digest -ne (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash) { throw "Copy mismatch for $name" }
    $sums += "$digest  $name" + [char]10
}
if ($receipt.sha256 -ne (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash) { throw 'ZIP changed during packaging.' }
$stream = [IO.File]::Open("$delivery/SHA256SUMS.txt", [IO.FileMode]::CreateNew)
try {
    $bytes = [Text.Encoding]::ASCII.GetBytes($sums)
    $stream.Write($bytes, 0, $bytes.Length)
} finally { $stream.Dispose() }
