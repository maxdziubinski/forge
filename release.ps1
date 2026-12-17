#requires -Version 7.2
[CmdletBinding(DefaultParameterSetName='Verify')]
param(
    [Parameter(Mandatory,ParameterSetName='Prepare')][switch]$Prepare,
    [Parameter(ParameterSetName='Verify')][switch]$Verify,
    [Parameter(Mandatory,ParameterSetName='Draft')][switch]$CreateDraft,
    [Parameter(Mandatory,ParameterSetName='Draft')][switch]$ConfirmUpload,
    [Parameter(ParameterSetName='Prepare')][ValidateSet('Full','Monitor','Crypto','Developer','Network','Files','System','Custom')][string[]]$Editions,
    [Parameter(ParameterSetName='Prepare')][Parameter(ParameterSetName='Verify')][switch]$Offline,
    [Parameter(ParameterSetName='Prepare')][switch]$KeepBuildFiles,
    [Parameter(ParameterSetName='Verify')][switch]$NoDesktop
)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
. ./packaging/Environment.ps1
. ./packaging/Storage.ps1
. ./packaging/Publish.ps1
$version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid release version'}
$dest="$forgeRoot\dist\public"
$base="$forgeRoot\dist\Release\win-x64"
$manifest="$dest\release-manifest.json"
$sums="$dest\SHA256SUMS.txt"
$notes="$forgeRoot\docs\releases\v$version.md"
Assert-ForgePath $dest
if(!(Test-Path -LiteralPath $notes)){throw "Prepare release notes in $notes first"}
$repo=(Get-Content packaging/repository.json -Raw | ConvertFrom-Json).repository
$releaseNotes="$forgeRoot\dist\release-notes.md"
if($Prepare){
    if(!$Editions){$Editions=$forgeEditions}
    $Editions=@($forgeEditions | Where-Object {$_ -in $Editions})
    if(!$Editions.Count){throw 'Select an edition.'}
    if(Test-Path -LiteralPath $dest){
        foreach($previous in Get-ChildItem -LiteralPath $dest -Filter 'Forge-*-x64.zip' -File){
            if($previous.Name -notin @($Editions | ForEach-Object {"Forge-$_-x64.zip"})){
                throw 'Other editions are already staged. Use a separate checkout for a subset or prepare the full set.'
            }
        }
    }
    foreach($ed in $Editions){
        $params=@{Edition=$ed;Offline=$Offline;Clean=$true;KeepBuildFiles=$KeepBuildFiles}
        if($ed -eq 'Custom'){$params.Modules='Crypto','Monitor','Network'}
        & ./build.ps1 @params
    }
    [void][IO.Directory]::CreateDirectory($dest)
    Assert-ForgePath $releaseNotes
    $body=[IO.File]::ReadAllText($notes)
    if($repo){
        $prefix="https://github.com/$repo/blob/v$version/"
        $body=$body.Replace('(../../',"($prefix").Replace('(../',"($($prefix)docs/")
        $body+="`n`n[Report a bug](https://github.com/$repo/issues/new/choose)"
    }
    else{
        $body=$body.Replace('(../../SECURITY.md)','(../SECURITY.md)').Replace('(../Installation.md)','(../docs/Installation.md)').Replace('(../Modules.md)','(../docs/Modules.md)').Replace('(../Troubleshooting.md)','(../docs/Troubleshooting.md)')
    }
    [IO.File]::WriteAllText($releaseNotes,$body)
} else {
    Assert-ForgePath $manifest
    $published=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    $Editions=@($published.assets.edition)
    if(!$Editions.Count -or @($Editions | Where-Object {$_ -notin $forgeEditions}).Count){throw 'Invalid release editions'}
}
if(Test-Path -LiteralPath $dest){
    $allowed=@($Editions | ForEach-Object {"Forge-$_-x64.zip"})+@('SHA256SUMS.txt','release-manifest.json')
    foreach($candidate in Get-ChildItem -LiteralPath $dest -Force){
        if($candidate.PSIsContainer -or $candidate.Name -cnotin $allowed){throw 'Review unexpected content in dist/public before continuing.'}
    }
}
$reports=@(& ./packaging/Measure-Releases.ps1 -Editions $Editions)
if($reports.Count -ne $Editions.Count){throw 'Incomplete release'}
$assets=foreach($r in $reports){
    $ed=$r.Edition
    if($ed -eq 'Custom' -and (Compare-Object @('Crypto','Monitor','Network') @($r.Modules))){throw 'Unexpected release Custom profile'}
    $name=if($ed -eq 'Full'){'Forge'}else{"Forge $ed"}
    $folder="$base\$ed"
    $file="Forge-$ed-x64.zip"
    $from="$base\$name.zip"
    $target="$dest\$file"
    Assert-ForgePath $target
    if($r.Version -ne $version -or [Diagnostics.FileVersionInfo]::GetVersionInfo("$folder\$name.exe").FileVersion -ne "$version.0"){throw "Wrong version: $ed"}
    $required=@('GETTING-STARTED.md','THIRD-PARTY-NOTICES.md','Microsoft.NETCore.App.Runtime.win-x64-LICENSE.TXT','Microsoft.WindowsDesktop.App.Runtime.win-x64-LICENSE')
    if('Crypto' -in $r.Modules){$required+='BouncyCastle-LICENSE.md','Microsoft-MIT.txt','Hashing-notices.txt','CRYPTO.md'}
    if('Developer' -in $r.Modules){$required+='Markdig.txt','YamlDotNet.txt','Cronos-LICENSE.txt','Apache-2.0.txt','Microsoft-MIT.txt'}
    if('Files' -in $r.Modules){$required+='Apache-2.0.txt'}
    $required+='Forge-LICENSE.txt'
    foreach($leaf in $required){if(![IO.File]::Exists("$folder\$leaf")){throw "Missing $leaf in $ed"}}
    $minimum=[version]([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].ForgeRuntimeFloor
    $runtime=(Get-Content "$folder\$name.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks
    if($runtime.Count -lt 2 -or @($runtime | Where-Object {[version]$_.version -lt $minimum}).Count){throw "Outdated runtime in $ed"}
    $hash=Get-ForgeDigest $from
    if($Prepare){
        if(Test-Path -LiteralPath $target){
            $prior=(Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json).assets | Where-Object filename -eq $file
            if(!$prior -or $prior.sha256 -ne (Get-ForgeDigest $target)){throw "Refusing to replace unrecognised $file"}
        }
        [IO.File]::Copy($from,$target,$true)
    }
    if($hash -ne (Get-ForgeDigest $target)){throw "Checksum mismatch for $file"}
    [ordered]@{edition=$ed;filename=$file;version=$version;architecture='win-x64';runtime=$runtime;bytes=$r.ZipBytes;expandedBytes=$r.FolderBytes;sha256=$hash;modules=$r.Modules}
}
$assets=@($assets)
$data=[ordered]@{version=$version;tag="v$version";assets=$assets}|ConvertTo-Json -Depth 6
Assert-ForgePath $manifest
Assert-ForgePath $sums
if($Prepare){[IO.File]::WriteAllText($manifest,$data)}
if([IO.File]::ReadAllText($manifest).ReplaceLineEndings() -cne $data.ReplaceLineEndings()){throw 'Manifest differs from verified builds'}
$lines=@($assets | ForEach-Object {"$($_.sha256)  $($_.filename)"})
$lines+="$(Get-ForgeDigest $manifest)  release-manifest.json"
if($Prepare){[IO.File]::WriteAllLines($sums,[string[]]$lines)}
if((Get-Content -LiteralPath $sums -Raw).Trim() -cne ($lines -join [Environment]::NewLine)){throw 'Checksum list mismatch'}
if($CreateDraft){
    $repo=(Get-Content packaging/repository.json -Raw | ConvertFrom-Json).repository
    if(!$ConfirmUpload -or !$repo -or $repo -notmatch '^[a-zA-Z0-9-]+/[a-zA-Z0-9_.-]+$' -or !(Test-Path -LiteralPath LICENSE -PathType Leaf)){throw 'Confirm upload, configure the repository and approve a licence first.'}
    if($assets.Count -ne $forgeEditions.Count){throw 'Use the complete edition set for a public draft.'}
    & ./packaging/CheckDocs.ps1
    if((Get-Content README.md -Raw) -match 'licence pending' -or !(Get-Content $releaseNotes -Raw).Contains("https://github.com/$repo/blob/v$version/")){throw 'Finalise README and regenerate notes before creating a draft'}
    $upload=@($assets | ForEach-Object {Join-Path $dest $_.filename})+@($manifest,$sums)
    gh release create "v$version" --repo $repo --draft --verify-tag --title "Forge $version" --notes-file $releaseNotes @upload
    if($LASTEXITCODE){throw 'Draft creation failed'}
} elseif(!$Prepare){
    $extra=@()
    if($Offline){$extra=@("-p:RestoreSources=$env:NUGET_PACKAGES",'-p:NuGetAudit=false')}
    dotnet restore Forge.slnx --locked-mode @extra
    if($LASTEXITCODE){throw 'Locked restore failed'}
    dotnet test Forge.slnx -c Release --no-restore
    if($LASTEXITCODE){throw 'Tests failed'}
    & ./packaging/CheckDocs.ps1
    if(!$NoDesktop){& ./tests/Packaged.ps1 -Editions $Editions -PublicFolder $dest}
}
Write-Host "Forge $version | $($Editions -join ', ') | $dest"
