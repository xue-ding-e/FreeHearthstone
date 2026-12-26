#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(-preview\.[1-9]\d*)?$')][string]$Version,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedSha256,
    [string]$SignedFeed
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Build and test the Windows installer on Windows.' }
$root = (Resolve-Path -LiteralPath "$PSScriptRoot/..").Path
$inputZip = (Get-Item -LiteralPath $Archive)
$receipt = if ($SignedFeed) { (Resolve-Path -LiteralPath $SignedFeed).Path } else { '' }
$stage = [IO.Path]::GetFullPath($Output)
if ((Test-Path -LiteralPath $stage) -or $stage.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Choose a fresh private stage outside the repository.'
}
if ($inputZip.Length -gt 512MB -or $inputZip.Attributes -band [IO.FileAttributes]::ReparsePoint -or
    (Get-FileHash -LiteralPath $inputZip.FullName -Algorithm SHA256).Hash -ne $ExpectedSha256) {
    throw 'Expected the reviewed Windows distribution ZIP and its SHA-256.'
}
$zip = [IO.Compression.ZipFile]::OpenRead($inputZip.FullName)
try {
    foreach($member in @('FreeHearthstone.exe','fh.exe','FreeHearthstone.servers.json','licenses/NOTICE')) {
        if (!$zip.GetEntry($member)) { throw "Missing distribution member $member" }
    }
} finally { $zip.Dispose() }
[void][IO.Directory]::CreateDirectory($stage)
$environment = @{ TEMP=$env:TEMP; TMP=$env:TMP }
Push-Location -LiteralPath $root
try {
    $env:TEMP = $env:TMP = $stage
    & dotnet build "$PSScriptRoot/FreeHearthstone.Setup" -c Release --artifacts-path "$stage/private" -v:q -p:NuGetAudit=false `
        "-p:PathMap=$root=/_/" "-p:PackageZip=$($inputZip.FullName)" "-p:DistributionTag=platform-v$Version" "-p:PackageSha256=$ExpectedSha256" "-p:SignedFeed=$receipt"
    if ($LASTEXITCODE) { throw 'Installer build failed.' }
    $exe = Join-Path $stage 'private/bin/FreeHearthstone.Setup/release/FreeHearthstone-Setup.exe'
    $test = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru -Wait -WindowStyle Hidden
    if ($test.ExitCode -ne 0) { throw "Embedded ZIP check failed ($($test.ExitCode))." }
    $program = Join-Path $stage 'FreeHearthstone-Setup.exe'
    [IO.File]::Copy($exe, $program, $false)
    & python -X utf8 -B "$root/tools/check_build_paths.py" $program
    if ($LASTEXITCODE) { throw 'Installer paths check failed.' }
    $hash = (Get-FileHash -LiteralPath $program -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$stage/SHA256SUMS.txt", "$hash  FreeHearthstone-Setup.exe" + [char]10, [Text.Encoding]::ASCII)
    "Verified offline installer for $Version. SHA-256 $hash. This does not sign or publish the file."
} finally {
    Pop-Location
    $env:TEMP = $environment.TEMP
    $env:TMP = $environment.TMP
}
