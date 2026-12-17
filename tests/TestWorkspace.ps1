. "$PSScriptRoot\..\packaging\Storage.ps1"
. "$PSScriptRoot\..\packaging\Publish.ps1"
function New-ForgeTestRun([ValidateSet('smoke','monitor-preview','installer')][string]$Name) {
    $path="$forgeRoot\artifacts\test-runs\$Name"
    Assert-ForgePath $path
    if(Test-Path -LiteralPath $path){throw "Previous run still present. Inspect $path before retrying."}
    (New-Item -ItemType Directory -Path $path -ErrorAction Stop).FullName
}
function Remove-ForgeTestRun([string]$Run) {
    # Only called in finally for a new, test-owned workspace. Never adopt an
    # existing directory or clean settings in a real distribution.
    Assert-ForgePath $Run
    foreach($dir in Get-ChildItem -LiteralPath $Run -Directory -Force){
        Assert-ForgePath $dir.FullName
        $edition=$dir.Name -replace '^Forge ',''
        if($edition -eq 'Forge'){$edition='Full'}
        if($edition -notin $forgeEditions){continue}
        $name=if($edition -eq 'Full'){'Forge'}else{"Forge $edition"}
        $files=@(Get-ForgeOldFiles $dir.FullName "$forgeRoot\dist\Release\win-x64\$name.zip" $edition)
        foreach($leaf in $files){[IO.File]::Delete("$($dir.FullName)\$leaf")}
        $settings="$($dir.FullName)\Settings"
        if([IO.Directory]::Exists($settings)){
            foreach($file in Get-ChildItem -LiteralPath $settings -File -Force){
                if($file.Name -match '^(appearance|shared|monitor|monitor-(Compact|Dashboard|Widget|Overlay)|window-(Full|Network|Monitor|Crypto|System|Developer|Files|Custom)(-tool)?)\.json(\.bak)?$'){
                    Assert-ForgePath $file.FullName
                    [IO.File]::Delete($file.FullName)
                }
            }
            [IO.Directory]::Delete($settings,$false)
        }
        [IO.Directory]::Delete($dir.FullName,$false)
    }
    [IO.Directory]::Delete($Run,$false)
}
