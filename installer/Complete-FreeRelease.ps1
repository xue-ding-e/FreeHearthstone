#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$InputDelivery,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$SigningKeyName,
    [switch]$ReceiptOnly
)
# Run on the publisher's Windows host after Build-FreeHearthstone -Distribution. Never
# export key material or rewrite an earlier release. No network publishing happens here.
$ErrorActionPreference='Stop'
if (!$IsWindows) { throw 'A Windows publisher profile is required.' }
$source=(Resolve-Path -LiteralPath "$PSScriptRoot/..").Path
$inputDir=(Resolve-Path -LiteralPath $InputDelivery).Path
$stage=[IO.Path]::GetFullPath($Output)
if ((Test-Path -LiteralPath $stage) -or $stage.StartsWith($source+'\',[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Choose a new output directory outside the source tree.'
}
$meta=Get-Content -LiteralPath "$inputDir/BUILD.json" -Raw | ConvertFrom-Json -AsHashtable
$head=git -C $source rev-parse HEAD
if ($LASTEXITCODE -or $meta.source -cne $head -or (git -C $source status --porcelain) -or
    $meta.archive -cne 'FreeHearthstone-Windows-x64.zip' -or
    $meta.version -cnotmatch '^platform-v[0-9]+\.[0-9]+\.[0-9]+(-preview\.[1-9][0-9]*)?$') {
    throw 'The release must come from this exact clean public checkout.'
}
$version=$meta.version.Substring('platform-v'.Length)
$asset=Get-Item -LiteralPath "$inputDir/$($meta.archive)"
$sha=(Get-FileHash -LiteralPath $asset.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
if ($asset.Attributes -band [IO.FileAttributes]::ReparsePoint -or $asset.Length -ne $meta.bytes -or
    $sha -cne $meta.sha256 -or $asset.Length -gt 512MB) {throw 'The archive does not match BUILD.json.'}
$zip=[IO.Compression.ZipFile]::OpenRead($asset.FullName)
try {
    $seen=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $zip.Entries) {
        $member=$meta.members[$entry.FullName]
        if (!$seen.Add($entry.FullName) -or !$member -or $entry.Length -ne $member.bytes) {throw 'Invalid member list.'}
        if ($entry.FullName -ceq 'FreeHearthstone.servers.json' -and
            ($entry.Length -ne 2 -or $member.sha256 -cne '4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945')) {
            throw 'Refusing to sign a public package containing a server preset.'
        }
        $stream=$entry.Open()
        try {
            if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) -ne $member.sha256) {
                throw 'Archive member differs from the reviewed input.'
            }
        } finally { $stream.Dispose() }
    }
    if ($seen.Count -ne $meta.members.Count -or !$seen.Contains('FreeHearthstone.exe') -or
        !$seen.Contains('FreeHearthstone.servers.json') -or !$seen.Contains('licenses/NOTICE')) {throw 'Incomplete Windows release.'}
} finally { $zip.Dispose() }
$body=[Text.Encoding]::ASCII.GetBytes((@('FreeHearthstone/windows-x64/1',$meta.version,
    $asset.Length.ToString([Globalization.CultureInfo]::InvariantCulture),$sha,'') -join [char]10))
$provider=[Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
$key=[Security.Cryptography.CngKey]::Open($SigningKeyName,$provider)
try {
    if ($key.ExportPolicy -ne [Security.Cryptography.CngExportPolicies]::None) {throw 'Expected a non-exportable key.'}
    $rsa=[Security.Cryptography.RSACng]::new($key)
    try {
        $pin=[Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
        $verifier=Get-Content -LiteralPath "$PSScriptRoot/SoloStone.ClientSetup/SignedUpdates.cs" -Raw
        if ($rsa.KeySize -ne 3072 -or !$verifier.Contains($pin)) {throw 'Signing identity and client do not match.'}
        $alg=[Security.Cryptography.HashAlgorithmName]::SHA256
        $padding=[Security.Cryptography.RSASignaturePadding]::Pkcs1
        $signature=$rsa.SignData($body,$alg,$padding)
        if (!$rsa.VerifyData($body,$signature,$alg,$padding)) {throw 'Signing check failed.'}
    } finally { $rsa.Dispose() }
} finally { $key.Dispose() }
$delivery=[IO.Directory]::CreateDirectory("$stage/delivery").FullName
if (!$ReceiptOnly) {
    [IO.File]::Copy($asset.FullName,"$delivery/$($meta.archive)",$false)
    [IO.File]::Copy("$inputDir/BUILD.json","$delivery/BUILD.json",$false)
}
$channel=Join-Path $delivery 'windows-x64.txt'
$receipt=[Text.Encoding]::ASCII.GetBytes([Convert]::ToBase64String($signature)+[char]10)
$out=[IO.File]::Open($channel,[IO.FileMode]::CreateNew)
try {
    $out.Write($body,0,$body.Length)
    $out.Write($receipt,0,$receipt.Length)
    $out.Flush($true)
} finally { $out.Dispose() }
if ($ReceiptOnly) {
    Write-Output "Signed ZIP receipt only for $version. Return the receipt to the isolated packaging job."
    return
}
& "$PSScriptRoot/Build-FreeLaunchers.ps1" -Stage $stage -Version $version -Revision $head -SignedFeed $channel
if ($LASTEXITCODE) {throw 'The Windows launchers failed verification.'}
Write-Output "Prepared $version. Distribute only delivery after verification. The ZIP receipt does not sign the EXE files with Authenticode."
