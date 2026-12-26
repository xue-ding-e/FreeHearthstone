#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(-preview\.[1-9]\d*)?$')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$ExpectedSha256,
    [Parameter(Mandatory)][string]$Output,
    [string]$SignedFeed
)
$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Build and test the portable player on Windows.' }
$root = (Resolve-Path -LiteralPath "$PSScriptRoot/..").Path
$stage = [IO.Path]::GetFullPath($Output)
if ((Test-Path -LiteralPath $stage) -or $stage.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use a new private stage outside the source tree.'
}
$zip = Get-Item -LiteralPath $Archive
$digest = $ExpectedSha256.ToLowerInvariant()
if ($zip.Length -le 0 -or $zip.Length -gt 512MB -or $zip.Attributes -band [IO.FileAttributes]::ReparsePoint -or
    (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash -ne $digest) {
    throw 'Expected the reviewed Windows distribution ZIP and its SHA-256.'
}
$feed = ''
if ($SignedFeed) {
    $file = Get-Item -LiteralPath $SignedFeed
    if ($file.Length -gt 2048 -or $file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Invalid release receipt.' }
    $feed = $file.FullName
    $lines = [IO.File]::ReadAllLines($feed)
    if ($lines.Length -ne 5 -or $lines[1] -cne "platform-v$Version" -or
        $lines[2] -cne [string]$zip.Length -or $lines[3] -cne $digest) { throw 'Receipt does not match the requested release.' }
}
[void][IO.Directory]::CreateDirectory($stage)
$previousTemp = $env:TEMP
$previousTmp = $env:TMP
Push-Location -LiteralPath $root
try {
    $env:TEMP = $env:TMP = $stage
    $options = @("-p:PathMap=$root=/_/", "-p:PackageZip=$($zip.FullName)", "-p:PackageSha256=$digest",
        "-p:PortableVersion=$Version", "-p:SignedFeed=$feed")
    & dotnet build "$PSScriptRoot/FreeHearthstone.Portable" -c Release --artifacts-path "$stage/private" -v:q -p:NuGetAudit=false @options
    if ($LASTEXITCODE) { throw 'Portable build failed.' }
    $name = 'FreeHearthstone-Portable.exe'
    $exe = Join-Path $stage "private/bin/FreeHearthstone.Portable/release/$name"
    # Run the deliverable outside bin so no generated .config or SDK file can mask a dependency.
    $single = [IO.Directory]::CreateDirectory("$stage/private/standalone").FullName
    $program = Join-Path $single $name
    [IO.File]::Copy($exe, $program, $false)
    $test = Start-Process -FilePath $program -WorkingDirectory $single -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
    if ($test.ExitCode -ne 0) { throw "Portable package or inner player self-test failed ($($test.ExitCode))." }
    if (@(Get-ChildItem -LiteralPath $single -Force).Count -ne 1) { throw 'Portable self-test left adjacent files.' }
    & python -X utf8 -B "$root/tools/check_build_paths.py" $program
    if ($LASTEXITCODE) { throw 'Portable build paths check failed.' }
    [IO.File]::Move($program, (Join-Path $stage $name))
    $program = Join-Path $stage $name
    $hash = (Get-FileHash -LiteralPath $program -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash) { throw 'Portable copy mismatch.' }
    [IO.File]::WriteAllText("$stage/SHA256SUMS.txt", "$hash  $name" + [char]10, [Text.Encoding]::ASCII)
    Write-Output "Verified $name for $Version. SHA-256 $hash. The embedded ZIP is unchanged."
} finally {
    Pop-Location
    $env:TEMP = $previousTemp
    $env:TMP = $previousTmp
}
