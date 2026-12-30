#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Stage,
    [Parameter(Mandatory)][string]$Baseline,
    [Parameter(Mandatory)][string]$Names,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Revision,
    [string]$ServerList,
    [string]$CargoCache,
    [string]$OfflineSource,
    [string]$ClassicCache,
    [switch]$Distribution
)
$ErrorActionPreference='Stop'
if ($Distribution -and $PSBoundParameters.ContainsKey('ServerList')) {
    throw 'Public releases require an empty server list. Supply custom sites only after installation.'
}
if (!$IsWindows) { throw 'The desktop build needs Windows x64.' }
if ($Version -cnotmatch '^(?:0|[1-9][0-9]{0,5})\.(?:0|[1-9][0-9]{0,5})\.(?:0|[1-9][0-9]{0,5})(?:-preview\.[1-9][0-9]{0,5})?$' -or
    $Revision -cnotmatch '^[0-9a-f]{40}$') { throw 'Specify the release version and exact source commit.' }
$root=(Resolve-Path -LiteralPath "$PSScriptRoot/..").Path
$stageRoot=[IO.Path]::GetFullPath($Stage)
if (Test-Path -LiteralPath $stageRoot) { throw 'Select a fresh staging directory outside the source tree.' }
if ($stageRoot.StartsWith("$root\",[StringComparison]::OrdinalIgnoreCase)) {throw 'Stage outside the checkout.'}
$baselinePath=(Resolve-Path -LiteralPath $Baseline).Path
$namesPath=(Resolve-Path -LiteralPath $Names).Path
$serverPath=if($ServerList){(Resolve-Path -LiteralPath $ServerList).Path}
$classicPath=if($ClassicCache){(Resolve-Path -LiteralPath $ClassicCache).Path}
$public=Join-Path $stageRoot 'windows-x64'
$package=Join-Path $stageRoot 'package'
foreach($dir in $stageRoot,$public,"$stageRoot/tmp") { [void][IO.Directory]::CreateDirectory($dir) }
function Test-FreeStep([string]$Step) {
    if ($LASTEXITCODE) {throw "$Step failed ($LASTEXITCODE)"}
}
$vars=@('TEMP','TMP','HOU_TESTER_BOARD_KEY','HOU_TESTER_HOST','ArenaCardPool','FreeProjection','FreeCardIndex',
        'SOLOSTONE_RELEASE_TAG','CARGO_TARGET_DIR','CARGO_ENCODED_RUSTFLAGS','RUSTFLAGS','NuGetAudit','TestHooks','SOLOSTONE_PRIVATE_TESTS','HOU_BOARD_SIGNER_PROFILE')
$keep=@{}
foreach($v in $vars){$keep[$v]=[Environment]::GetEnvironmentVariable($v)}
Push-Location -LiteralPath $root
try {
    if ((git rev-parse HEAD) -cne $Revision -or (git status --porcelain --untracked-files=normal)) {
        throw 'Input checkout must be clean and on the requested commit.'
    }
    foreach($v in $vars){[Environment]::SetEnvironmentVariable($v,$null)}
    $env:TEMP=$env:TMP="$stageRoot/tmp"
    $env:ArenaCardPool='black-empire'
    $env:SOLOSTONE_RELEASE_TAG="platform-v$Version"
    $env:NuGetAudit='false'
    $env:CARGO_TARGET_DIR=if($CargoCache){[IO.Path]::GetFullPath($CargoCache)}else{"$stageRoot/cargo"}
    $art=Get-Content ./installer/artwork.json -Raw | ConvertFrom-Json -AsHashtable
    foreach ($asset in 'arena/assets/tavern.png','arena/assets/walnut.png','installer/assets/freehearthstone.ico') {
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $asset).Hash -ne $art[$asset]) {
            throw "Review changed artwork before distribution: $asset"
        }
    }
    $build="$stageRoot/components"
    $common=@('-p:NuGetAudit=false','-p:DebugType=none','-p:DebugSymbols=false','-p:Deterministic=true',"-p:PathMap=$root=/_/",'--nologo','-v:q','-clp:ErrorsOnly')
    & dotnet build plugin/OfflineProbe.csproj -c Debug -p:EngineSource=true -p:Installer=true @common --artifacts-path $build
    Test-FreeStep 'plugin'
    & dotnet build installer/SoloStone.Launcher -c Release @common --artifacts-path $build
    Test-FreeStep 'monitor'
    & dotnet build installer/FreeHearthstone.Cli -c Release @common --artifacts-path $build
    Test-FreeStep 'CLI'
    $components="$build/bin/OfflineProbe/debug"
    & dotnet run --project installer/SoloStone.Launcher.Tests -c Release --artifacts-path "$stageRoot/proof" -- tool bindings --references references --manifest plugin/client-bindings.txt --extra plugin/client-bindings.extra.txt "$components/SoloStone.Plugin.dll" *> "$stageRoot/bindings.log"
    Test-FreeStep 'runtime bindings'
    Get-Content -LiteralPath "$stageRoot/bindings.log" -Tail 1
    & ./installer/Build-BoardMono.ps1 -Baseline $baselinePath -OutDir "$stageRoot/mono" -OfflineSource $OfflineSource
    $runtime="$stageRoot/runtime-$Version.zip"
    & python -X utf8 -B installer/compose_runtime.py --baseline $baselinePath --components $components --launcher "$build/bin/SoloStone.Launcher/release" --version $Version --revision $Revision --unicode-loader "$stageRoot/mono/compatible/MonoMod.Utils.dll" --output $runtime > "$stageRoot/pins.json"
    Test-FreeStep 'compose'
    & dotnet run --project installer/ArenaCardIndex -c Release --artifacts-path "$stageRoot/index" -- "$stageRoot/catalog.tsv" $namesPath
    Test-FreeStep 'official card index'
    & python -X utf8 -B tools/constructed_ids.py $namesPath --check
    Test-FreeStep 'constructed identities'
    $coverageArguments = @("$stageRoot/catalog.tsv", $namesPath, "$stageRoot/coverage")
    if ($Distribution) {
        $rulesProof = "$stageRoot/card-proof"
        $report = "$stageRoot/printing-report"
        & dotnet build server/tests/SoloStone.Server.Rules.Tests -c Release --artifacts-path $rulesProof -p:EngineSource=true -v:q -clp:ErrorsOnly
        Test-FreeStep 'build authoritative coverage proof'
        $runner = "$rulesProof/bin/SoloStone.Server.Rules.Tests/release/SoloStone.Server.Rules.Tests.dll"
        & dotnet $runner --card-coverage-index "$stageRoot/catalog.tsv"
        Test-FreeStep 'match authoritative rules against the actual embedded index'
        & dotnet $runner --card-coverage-report $report
        Test-FreeStep 'collect per-print rules'
        $coverageArguments += @('--profiles', "$report/printing-profiles.black-empire.tsv")
        $nativeTests = "$stageRoot/native-tests"
        & dotnet build tests/native-match -c Release -p:EngineSource=true -p:ClientTransport=true --artifacts-path $nativeTests -v:q -clp:ErrorsOnly
        Test-FreeStep 'build native printing fixtures outside the package'
        & python -X utf8 -B tools/verify_native_printings.py "$nativeTests/bin/NativeMatchTests/release/NativeMatchTests.dll" $namesPath "$stageRoot/native-plays"
        Test-FreeStep 'exercise each native printing once'
        $coverageArguments += @('--native-plays', "$stageRoot/native-plays/native-play-ids.txt")
        if ($classicPath) {
            $previousClassic = $env:SOLOSTONE_CLASSIC_MATCH_CACHE
            try {
                $env:SOLOSTONE_CLASSIC_MATCH_CACHE = $classicPath
                $classicReport = "$report/classic-plays.tsv"
                & dotnet run --project tests/classic-cards -c Release --artifacts-path "$stageRoot/classic-tests" -- --coverage $classicReport
                Test-FreeStep 'verify local Classic plays'
                $coverageArguments += @('--classic-coverage', $classicReport)
            } finally {
                [Environment]::SetEnvironmentVariable('SOLOSTONE_CLASSIC_MATCH_CACHE', $previousClassic)
            }
        }
    }
    & python -X utf8 -B tools/wild_coverage.py @coverageArguments
    Test-FreeStep 'wild coverage'
    $env:FreeCardIndex="$stageRoot/catalog.tsv"
    & ./installer/Build-PeerProjection.ps1 -Stage "$stageRoot/projection"
    $env:FreeProjection="$stageRoot/projection/peer"
    # Rust keeps file!() and panic-site paths even after symbols have been stripped.
    # Preserve useful relative diagnostics without shipping the builder's user profile.
    $maps=[Collections.Generic.List[string]]::new()
    foreach ($source in @($env:USERPROFILE,$env:CARGO_HOME,$env:RUSTUP_HOME,$stageRoot,$root,$env:CARGO_TARGET_DIR)) {
        if (!$source) { continue }
        $normalized=[IO.Path]::GetFullPath($source)
        foreach ($path in @($normalized,$normalized.Replace('\','/'),"\\?\$normalized") | Select-Object -Unique) {
            $maps.Add("--remap-path-prefix=$path=/build")
        }
    }
    # A clean Windows installation may have no Visual C++ redistributable. Limit static
    # CRT linkage to the player target so build scripts and procedural macros still work.
    $target='x86_64-pc-windows-msvc'
    $arenaExe=Join-Path $env:CARGO_TARGET_DIR "$target/release/solostone-arena.exe"
    $maps.Add('-Ctarget-feature=+crt-static')
    $env:CARGO_ENCODED_RUSTFLAGS=$maps -join [char]31
    Push-Location -LiteralPath arena
    try {
        & cargo build --locked --offline --release --target $target --jobs 6
        Test-FreeStep 'Rune release'
    } finally { Pop-Location }
    & python -X utf8 -B ./tools/check_build_paths.py $arenaExe
    Test-FreeStep 'desktop source paths'
    if ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($arenaExe)) -match '(?:vcruntime|msvcp)14\d(?:_\w+)?\.dll') {
        throw 'The Windows desktop still requires an external Visual C++ runtime.'
    }
    & ./server/Build-Lab.ps1 -OutDir "$stageRoot/publish"
    & ./server/Pack-Lab.ps1 -OutDir $package -WindowsBuild "$stageRoot/publish"
    [IO.File]::Copy($runtime,"$package/SoloStone-Sandbox-win-x64.zip",$false)
    $programDigest=(Get-FileHash -LiteralPath $runtime).Hash.ToLowerInvariant()
    [IO.File]::AppendAllText("$package/SHA256SUMS.txt","$programDigest  SoloStone-Sandbox-win-x64.zip"+[Environment]::NewLine,[Text.Encoding]::ASCII)
    & ./installer/Build-ClientSetup.ps1 -Directory $package -Role play -Endpoint '127.0.0.1:17890' -ArenaBundle $arenaExe -ArenaCardIndex $env:FreeCardIndex
    [IO.File]::Copy("$package/SoloStone-Play.exe","$public/FreeHearthstone.exe",$false)
    [IO.File]::Copy("$build/bin/FreeHearthstone.Cli/release/fh.exe","$public/fh.exe",$false)
    if($serverPath) {
        $sites=@(Get-Content -LiteralPath $serverPath -Raw | ConvertFrom-Json -AsHashtable)
        if ($sites.Count -gt 16) {throw 'Too many public presets'}
        $clean=@()
        foreach ($site in $sites){
            if($site.mode -cne 'gateway' -or $site.address -cnotmatch '^[a-z0-9.-]{4,253}(:[0-9]{1,5})?$' -or
                $site.boardPublicKey -cnotmatch '^[A-Za-z0-9+/]{122}==$' -or $site.Keys.Count -ne 3){throw 'Only a public site and its verification key can be packaged.'}
            $ec=[Security.Cryptography.ECDsa]::Create()
            try {
                $read=0
                $ec.ImportSubjectPublicKeyInfo([Convert]::FromBase64String($site.boardPublicKey),[ref]$read)
                if($read -ne 91 -or $ec.KeySize -ne 256){throw 'Invalid public key'}
            } finally {$ec.Dispose()}
            $clean+=[ordered]@{mode='gateway';address=$site.address;boardPublicKey=$site.boardPublicKey}
        }
        [IO.File]::WriteAllText("$public/FreeHearthstone.servers.json",(ConvertTo-Json -InputObject $clean -Depth 3))
    } else { [IO.File]::WriteAllText("$public/FreeHearthstone.servers.json",'[]') }
    & python -X utf8 -B ./tools/check_build_paths.py "$public/FreeHearthstone.exe" "$public/fh.exe" "$components/SoloStone.Plugin.dll" "$components/SabberStoneCore.dll" "$stageRoot/publish/player/SoloStone.MatchLab.dll" "$env:FreeProjection/FreeHearthstone.PeerBoard.dll"
    Test-FreeStep 'distribution binary paths'
    & "$public/fh.exe" info > "$stageRoot/tool-info.json"
    Test-FreeStep 'tool invocation'
    $info=Get-Content "$stageRoot/tool-info.json" -Raw | ConvertFrom-Json
    if (!$info.ok -or $info.result.cards -lt 17000 -or $info.result.puzzles -lt 8 -or
        $info.result.version -ne $env:SOLOSTONE_RELEASE_TAG){throw 'Invalid embedded tools'}
    if ($Distribution) {
        & python -X utf8 -B ./tools/verify_free_client.py $public
        Test-FreeStep 'Windows bundle and client contracts'
        & python -X utf8 -B ./installer/package_free_windows.py $stageRoot $Version $Revision
        Test-FreeStep 'Windows distribution ZIP'
        & ./installer/Build-FreeLaunchers.ps1 -Stage $stageRoot -Version $Version -Revision $Revision
        Test-FreeStep 'Windows portable and setup self-tests'
        Write-Output "Verified $Version at $Revision. Unsigned candidate files are in delivery. No deployment or publication."
    } else {
        Write-Output "Verified FreeHearthstone $Version at $Revision. Stage contains private intermediates. Use -Distribution for portable EXE, ZIP and installer."
    }
} finally {
    Pop-Location
    foreach($v in $vars){ [Environment]::SetEnvironmentVariable($v,$keep[$v]) }
}
