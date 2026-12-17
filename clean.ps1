[CmdletBinding()]
param([switch]$DryRun,[switch]$Build,[switch]$TestArtifacts,[switch]$AllGenerated)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\packaging\Storage.ps1"
if(!$Build -and !$TestArtifacts -and !$AllGenerated){$DryRun=$true;$AllGenerated=$true}
$forgeTracked=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
if(Test-Path -LiteralPath "$forgeRoot\.git"){
    $paths=git --no-optional-locks -C $forgeRoot -c core.quotePath=false ls-files
    if($LASTEXITCODE){throw 'Cannot check tracked files'}
    foreach($file in $paths){[void]$forgeTracked.Add([IO.Path]::GetFullPath($file,$forgeRoot))}
}
$projects=@()
if($Build -or $AllGenerated){
    foreach($name in 'Appearance','Core','CryptoToolkit','CryptoToolkit.Core','Developer','Files','Monitor','Network','Shell','System','Telemetry','UI'){
        $projects+="src\$name"
    }
    foreach($name in $forgeEditions){$projects+="artifacts\$name"}
}
if($TestArtifacts -or $AllGenerated){
    $projects+='tests\CryptoToolkit.Tests','tests\Forge.Tests','tests\Visual','.tools\qa','artifacts\probe','artifacts\dependencies'
}
$plan=[ordered]@{}
foreach($project in $projects){
    $files=@(Get-ForgeBuildFiles "$forgeRoot\$project" | Where-Object { !$forgeTracked.Contains($_.FullName) })
    if($files.Count){$plan[$project]=$files}
}
if($TestArtifacts -or $AllGenerated){
    $checks=@(Get-ForgeOutputFiles "$forgeRoot\artifacts\test-results" | Where-Object {
        $_.DirectoryName -eq "$forgeRoot\artifacts\test-results" -and
        $_.Name -match '^(Forge( Monitor| Custom)?-(Apply|Cancel)|snapshot-check|preferences|compact|overlay|capacity)\.png$' -and
        !$forgeTracked.Contains($_.FullName)
    })
    if($checks.Count){$plan['artifacts\test-results']=$checks}
}
$bytes=0L
$count=0
foreach($entry in $plan.GetEnumerator()){
    $size=($entry.Value|Measure-Object Length -Sum).Sum
    $bytes+=$size
    $count+=$entry.Value.Count
    Write-Host ('{0,-36} {1,6} files  {2,10:N2} MiB' -f $entry.Key,$entry.Value.Count,($size/1MB))
    foreach($file in $entry.Value){Write-Verbose $file.FullName}
    Remove-ForgeFiles -Files $entry.Value -Preview:$DryRun
}
$action=if($DryRun){'Dry run, would remove'}else{'Removed'}
Write-Host ("$action $count files ($bytes bytes). Releases, tools, settings and unknown files are retained.")
