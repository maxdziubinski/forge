$ErrorActionPreference='Stop'
. "$PSScriptRoot/Windows.ps1"
if(!('ForgeTrayChecks' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ForgeTrayChecks {
    [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint thread,uint msg,IntPtr a,IntPtr b);
}
"@
}
$exe=(Resolve-Path 'dist/Release/win-x64/Full/Forge.exe').Path
$start=[Diagnostics.ProcessStartInfo]::new($exe,'--monitor --tray --portable')
$start.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
$p=[Diagnostics.Process]::Start($start)
try {
    $null=$p.WaitForInputIdle(4000)
    Start-Sleep -Milliseconds 1500
    $p.Refresh()
    if($p.HasExited -or [ForgeChecks]::Windows($p.Id).Count){throw 'Expected a running tray-only process with no Forge windows'}
    if('Forge.Monitor.dll' -notin $p.Modules.ModuleName -or 'Forge.Shell.dll' -in $p.Modules.ModuleName){throw 'Tray isolation failure'}
    $main=($p.Threads | Sort-Object StartTime | Select-Object -First 1).Id
    if(![ForgeTrayChecks]::PostThreadMessage($main,18,0,0)){throw 'Unable to stop test message loop'}
    if(!$p.WaitForExit(5000) -or $p.ExitCode){throw 'Tray shutdown failed'}
    Write-Host 'Tray-only startup and message loop exit passed.'
} finally {
    if(!$p.HasExited){$p.Kill()}
}
