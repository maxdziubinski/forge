[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('Full','Crypto','Monitor','Network','Developer','Files','System','Custom')]
    [string]$Edition='Full',
    [string[]]$Modules,
    [switch]$DesktopShortcut,
    [switch]$MonitorStartup,
    [switch]$Uninstall,
    [switch]$Offline,
    [string]$TestRoot
)
$ErrorActionPreference='Stop'
$available=@('Crypto','Monitor','Network','Developer','Files','System')
$Edition=@(@('Full','Custom')+$available | Where-Object {$_ -eq $Edition})[0]
$selection=if($Edition -eq 'Full'){$available}elseif($Edition -eq 'Custom'){@($Modules -split ',')}else{$Edition}
if(!$Uninstall -and $Edition -eq 'Custom' -and !$Modules){throw 'Custom requires -Modules.'}
if(!$Uninstall -and $MonitorStartup -and 'Monitor' -notin $selection){throw "Select Monitor before enabling startup."}
if(!$Uninstall -and $Edition -ne 'Custom' -and $Modules){throw 'Use -Modules with Custom.'}
if($TestRoot){
    $root=[IO.Path]::GetFullPath($TestRoot)
    $appDir=Join-Path $root 'Programs\Forge'
    $start=Join-Path $root 'Start\Forge'
    $desktop=Join-Path $root 'Desktop'
    $startup=Join-Path $root 'Startup'
} else {
    $appDir=Join-Path $env:LOCALAPPDATA 'Programs\Forge'
    $start=Join-Path ([Environment]::GetFolderPath('Programs')) 'Forge'
    $desktop=[Environment]::GetFolderPath('DesktopDirectory')
    $startup=[Environment]::GetFolderPath('Startup')
}
function Assert-ForgeInstallPath([string]$Path) {
    for($part=[IO.Path]::GetFullPath($Path);$part;$part=[IO.Path]::GetDirectoryName($part)){
        try {$attributes=[IO.File]::GetAttributes($part)}
        catch [IO.FileNotFoundException],[IO.DirectoryNotFoundException] {continue}
        if($attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Choose a location without links or junctions.'}
    }
}
$manifest=Join-Path $appDir '.forge-install.json'
Assert-ForgeInstallPath $manifest
$existing=Test-Path -LiteralPath $appDir
$targets=@{}
function Add-ForgeShortcut([string]$Folder,[string]$Name,[string]$Options){
    $targets[(Join-Path $Folder "$Name.lnk")]=$Options
}
if(!$Uninstall){
    Add-ForgeShortcut $start 'Forge' ''
    foreach($m in $selection){
        if($m -notin $available){throw 'Unrecognised module.'}
        Add-ForgeShortcut $start "Forge $m" "--$($m.ToLowerInvariant())"
    }
    if($DesktopShortcut){Add-ForgeShortcut $desktop 'Forge' ''}
    if($MonitorStartup){Add-ForgeShortcut $startup 'Forge Monitor' '--monitor --tray'}
}
$action=if($Uninstall){'Remove the installed Forge binaries and managed shortcuts, preserving settings'}else{"Install Forge ($($selection -join ', ')) and update shortcuts"}
if(!$PSCmdlet.ShouldProcess($appDir,$action)){return}
if($Uninstall -and !$existing){return}
$shell=New-Object -ComObject WScript.Shell
$owned=@()
if($existing){
    if(!(Test-Path -LiteralPath $manifest) -or (Get-Item -LiteralPath $appDir).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw 'Refusing to replace an unmanaged directory or link.'}
    $state=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    if($state.Version -ne 1 -or $state.Exe -notmatch '^Forge( (Crypto|Monitor|Developer|Network|System|Files|Custom))?\.exe$'){throw 'Invalid install record.'}
    # Never remove unexpected files, directories or modified files.
    foreach($file in Get-ChildItem -LiteralPath $appDir -Force){
        if($file.FullName -eq $manifest){continue}
        if($file.PSIsContainer -or $file.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
            $state.Hashes.($file.Name) -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Unrecognised or changed content in $appDir. Close Forge and move additions aside before continuing."}
    }
    $allowed=@((Join-Path $start 'Forge.lnk'),(Join-Path $desktop 'Forge.lnk'),(Join-Path $startup 'Forge Monitor.lnk'))
    $allowed+=@($available | ForEach-Object {Join-Path $start "Forge $_.lnk"})
    foreach($lnk in $state.Links){
        if($lnk -isnot [string] -or $lnk -notin $allowed){throw 'Unrecognised shortcut in installation record.'}
        Assert-ForgeInstallPath $lnk
        if((Test-Path -LiteralPath $lnk) -and $shell.CreateShortcut($lnk).TargetPath -eq (Join-Path $appDir $state.Exe)){$owned+=$lnk}
    }
}
foreach($link in $targets.Keys){
    Assert-ForgeInstallPath $link
    if((Test-Path -LiteralPath $link) -and $link -notin $owned){throw "Shortcut already exists at $link"}
}
if(!$Uninstall){
    $name=if($Edition -eq 'Full'){'Forge'}else{"Forge $Edition"}
    if($Modules){& "$PSScriptRoot\build.ps1" -Edition Custom -Modules $Modules -Offline:$Offline}
    $zip=Join-Path $PSScriptRoot "dist\Release\win-x64\$name.zip"
    if(!(Test-Path -LiteralPath $zip)){throw "Build $Edition first."}
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $stage="$appDir-stage-$([guid]::NewGuid().ToString('N'))"
    # Only install an indexed local build. Hold it open through extraction.
    . "$PSScriptRoot/packaging/Storage.ps1"
    . "$PSScriptRoot/packaging/Publish.ps1"
    Assert-ForgePath $zip
    $inputZip=[IO.File]::OpenRead($zip)
    try {
        Test-ForgeArchive $zip $Edition
        $archive=[IO.Compression.ZipArchive]::new($inputZip,[IO.Compression.ZipArchiveMode]::Read,$true)
        try {
            $names=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
            [long]$total=0
            foreach($entry in $archive.Entries){
                $total+=$entry.Length
                if($entry.FullName -notmatch '^[a-zA-Z0-9_][a-zA-Z0-9_. -]*(\.(dll|exe|deps\.json|runtimeconfig\.json|txt|md)|-LICENSE)$' -and $entry.FullName -cne 'build-report.json'){
                    throw 'Unexpected archive entry.'
                }
                if(!$names.Add($entry.FullName) -or $names.Count -gt 1024 -or $total -gt 1GB){throw 'Invalid archive inventory.'}
            }
        } finally {$archive.Dispose()}
        $inputZip.Position=0
        [IO.Compression.ZipFile]::ExtractToDirectory($inputZip,$stage)
    } finally {$inputZip.Dispose()}
    $report=Get-Content -LiteralPath "$stage\build-report.json" -Raw|ConvertFrom-Json -AsHashtable
    $version=([xml](Get-Content -LiteralPath "$PSScriptRoot/Directory.Build.props" -Raw)).Project.PropertyGroup[0].Version
    if($report.Version -ne $version -or $report.Files.Count+1 -ne $names.Count){throw 'Rebuild this edition before installation.'}
    if($report.Edition -ne $Edition -or !$report.SelfContained -or !(Test-Path -LiteralPath "$stage\$name.exe")){throw 'Wrong package.'}
    if($Edition -eq 'Custom' -and !$Modules){throw 'Pass -Modules with Custom to select a fresh composition.'}
    if(Compare-Object @($selection) @($report.Modules)){throw 'Module selection mismatch.'}
    $hashes=@{}
    foreach($file in Get-ChildItem -LiteralPath $stage -Force){
        if($file.PSIsContainer){throw 'Unexpected directory in package.'}
        $hashes[$file.Name]=(Get-FileHash -LiteralPath $file.FullName).Hash
        if($file.Name -ne 'build-report.json' -and $hashes[$file.Name] -ne $report.Files[$file.Name]){
            throw 'The extracted file does not match the build report.'
        }
    }
    @{Version=1;Exe="$name.exe";Hashes=$hashes;Links=@($targets.Keys)}|ConvertTo-Json -Depth 4|Set-Content "$stage\.forge-install.json" -Encoding utf8
}
if($existing){
    $prior="$appDir-prior-$([guid]::NewGuid().ToString('N'))"
    Move-Item -LiteralPath $appDir -Destination $prior
}
try{
    if(!$Uninstall){Move-Item -LiteralPath $stage -Destination $appDir}
}catch{
    if($existing){Move-Item -LiteralPath $prior -Destination $appDir}
    throw
}
foreach($link in $owned){if(!$targets.ContainsKey($link)){Remove-Item -LiteralPath $link}}
foreach($link in $targets.Keys){
    $null=[IO.Directory]::CreateDirectory((Split-Path $link))
    $lnk=$shell.CreateShortcut($link)
    $lnk.TargetPath=Join-Path $appDir "$name.exe"
    $lnk.Arguments=$targets[$link]
    $lnk.WorkingDirectory=$appDir
    $lnk.Save()
}
if($existing){
    foreach($file in Get-ChildItem -LiteralPath $prior -Force -File){
        if($file.Name -eq '.forge-install.json' -or $state.Hashes.($file.Name) -eq (Get-FileHash -LiteralPath $file.FullName).Hash){
            Remove-Item -LiteralPath $file.FullName -Force
        }
    }
    [IO.Directory]::Delete($prior,$false)
}
if($Uninstall -and (Test-Path -LiteralPath $start) -and !(Get-ChildItem -LiteralPath $start -Force)){[IO.Directory]::Delete($start,$false)}
Write-Host "$action completed."
