$ErrorActionPreference='Stop'
. "$PSScriptRoot/TestWorkspace.ps1"
$sandbox=New-ForgeTestRun 'installer' 
.\install.ps1 -TestRoot $sandbox -Edition Monitor -DesktopShortcut -MonitorStartup
if(!(Test-Path "$sandbox\Startup\Forge Monitor.lnk")){throw 'Missing startup shortcut'}
$sentinel=Join-Path $sandbox 'Programs\Forge\unmanaged.txt'
[IO.File]::WriteAllText($sentinel,'synthetic')
$refused=$false
try { .\install.ps1 -TestRoot $sandbox -Uninstall }
catch { if($_.Exception.Message -notlike 'Unrecognised or changed content*'){throw};$refused=$true }
if(!$refused -or [IO.File]::ReadAllText($sentinel) -ne 'synthetic'){throw 'Unexpected files must be preserved'}
[IO.File]::Delete($sentinel)
.\install.ps1 -TestRoot $sandbox -Edition Network
if((Test-Path "$sandbox\Startup\Forge Monitor.lnk") -or (Test-Path "$sandbox\Programs\Forge\Forge.Monitor.dll")){throw 'Monitor remained installed'}
if(!(Test-Path "$sandbox\Start\Forge\Forge Network.lnk")){throw 'Missing network shortcut'}
.\install.ps1 -TestRoot $sandbox -Uninstall
if(Test-Path "$sandbox\Programs\Forge"){throw 'Uninstall failed'}
foreach($part in 'Programs','Desktop','Start\Forge','Start','Startup','.'){
    $dir=[IO.Path]::GetFullPath("$sandbox\$part")
    Assert-ForgePath $dir
    if([IO.Directory]::Exists($dir)){[IO.Directory]::Delete($dir,$false)}
}
