#requires -Version 7.4
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Verifier,
    [Parameter(Mandatory)][string]$DataDirectory,
    [Parameter(Mandatory)][string]$Candidate,
    [Parameter(Mandatory)][ValidateRange(0,2147483646)][int]$ExpectedRevision
)
$ErrorActionPreference = 'Stop'
$hostCli = Get-Item -LiteralPath $Verifier
$realm = Get-Item -LiteralPath $DataDirectory
$draft = Get-Item -LiteralPath $Candidate
if ($hostCli.Name -cne 'SoloStone.Server.Host.exe' -or !$realm.PSIsContainer -or $draft.PSIsContainer) {
    throw 'Supply the trusted host validator executable, an existing realm data folder and a candidate file.'
}
foreach($object in @($hostCli,$realm,$draft)) {
    if($object.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Refusing a linked path.' }
}
if ($draft.Length -lt 2 -or $draft.Length -gt 65536) { throw 'Invalid document size.' }
$target = Join-Path $realm.FullName 'competition.v1.json'
$guard = Join-Path $realm.FullName '.competition-write.lock'
$pending = Join-Path $realm.FullName ('.competition-'+[guid]::NewGuid().ToString('N')+'.tmp')
function Read-ArenaRevision([string]$Path) {
    $checked = Get-Item -LiteralPath $Path
    if ($checked.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Refusing a linked document.' }
    $outcome = & $hostCli.FullName --check-competition $Path
    if ($LASTEXITCODE -ne 0 -or ($outcome -join '') -notmatch '^VALID competition revision=([0-9]+) ') {
        throw 'Invalid room profile document. No changes published.'
    }
    return [int]$Matches[1]
}
$version = Read-ArenaRevision $draft.FullName
if ($version -le $ExpectedRevision) { throw 'Publish a new, strictly higher revision.' }
if (!$PSCmdlet.ShouldProcess($target,"Publish room profiles revision $version")) { return }
if (Test-Path -LiteralPath $guard) {
    if ((Get-Item -LiteralPath $guard).Attributes -band [IO.FileAttributes]::ReparsePoint){ throw 'Unexpected writer lock.' }
}
$lease = [IO.File]::Open($guard,'OpenOrCreate','ReadWrite','None')
try {
    $actual = if(Test-Path -LiteralPath $target){ Read-ArenaRevision $target } else { 0 }
    if ($actual -ne $ExpectedRevision) { throw "Concurrent change. Current revision $actual." }
    [IO.File]::Copy($draft.FullName,$pending,$false)
    if ((Read-ArenaRevision $pending) -ne $version -or
        (Get-FileHash -LiteralPath $pending).Hash -ne (Get-FileHash -LiteralPath $draft.FullName).Hash) {
        throw 'The input changed during validation.'
    }
    if ($actual -eq 0) { [IO.File]::Move($pending,$target) }
    else {
        $backup = Join-Path $realm.FullName ('competition.r'+$actual+'.'+[guid]::NewGuid().ToString('N')+'.bak')
        [IO.File]::Replace($pending,$target,$backup)
    }
    if ((Read-ArenaRevision $target) -ne $version) {throw 'Unexpected published revision.'}
    Write-Output "Published room profiles $actual -> $version. Check the live realm capability response."
} finally {
    if ([IO.File]::Exists($pending)) {[IO.File]::Delete($pending)}
    $lease.Dispose()
}
