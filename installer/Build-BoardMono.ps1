#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Baseline,
    [Parameter(Mandatory)][string]$OutDir,
    [string]$Dotnet = 'dotnet',
    [string]$OfflineSource
)
$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$work = [IO.Path]::GetFullPath($OutDir)
if (Test-Path -LiteralPath $work) { throw 'Use a fresh output directory. Installed programs are never build inputs.' }
$baselineFile = (Get-Item -LiteralPath $Baseline)
$pin=Get-Content -LiteralPath (Join-Path $root '.ci/offline-runtime.json') -Raw | ConvertFrom-Json
if ($baselineFile.Attributes -band [IO.FileAttributes]::ReparsePoint -or
    (Get-FileHash -LiteralPath $baselineFile.FullName -Algorithm SHA256).Hash -ne $pin.sha256) {
    throw 'Expected the approved offline program-only runtime.'
}
$inputDir = [IO.Directory]::CreateDirectory((Join-Path $work 'original')).FullName
$targetDir = [IO.Directory]::CreateDirectory((Join-Path $work 'compatible')).FullName
$source = Join-Path $inputDir 'MonoMod.Utils.dll'
$target = Join-Path $targetDir 'MonoMod.Utils.dll'
$original = '9d1495f147ac93c4f81f84538c1a326e8f8a6aefc78d6289d798f3ce1162c5e9'
$accepted = '751d0ac33ef4cbd510be4520a82754e7b64135bd64cf1d11c539b7d6555895ac'
$zip=[IO.Compression.ZipFile]::OpenRead($baselineFile.FullName)
try {
    $member=$zip.GetEntry('app/payload/BepInEx/core/MonoMod.Utils.dll')
    if ($null -eq $member -or $member.Length -notin 187392,187904) { throw 'Unexpected loader size.' }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($member, $source, $false)
} finally { $zip.Dispose() }
$hash=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
if ($hash -eq $accepted) {
    Copy-Item -LiteralPath $source -Destination $target
} elseif ($hash -eq $original) {
    $options=@()
    if ($OfflineSource) { $options += "-p:RestoreSources=$OfflineSource" }
    $project = Join-Path $PSScriptRoot 'MonoModCompatibility/MonoModCompatibility.csproj'
    & $Dotnet build $project -c Release --artifacts-path "$work/build" -p:NuGetAudit=false @options --nologo -v:q
    if ($LASTEXITCODE) { throw 'Could not build the compatibility tool.' }
    $bin=Join-Path $work 'build/bin/MonoModCompatibility/release'
    if ((Get-FileHash -LiteralPath (Join-Path $bin 'Mono.Cecil.dll')).Hash -ne '7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6') {
        throw 'Unexpected metadata library.'
    }
    $tool=Join-Path $bin 'MonoModCompatibility.exe'
    if ($IsWindows) { & $tool $source $target } else { & mono $tool $source $target }
    if ($LASTEXITCODE) { throw 'Could not produce the reviewed loader.' }
} else { throw 'Unknown MonoMod revision. A new source review is required.' }
if ((Get-FileHash -LiteralPath $target).Hash -ne $accepted -or (Get-FileHash -LiteralPath $source).Hash -ne $hash) {
    throw 'Input or output hash mismatch.'
}
Write-Output "Checked compatible input: $target"
