param([int]$Seconds=90,[switch]$Hidden)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Windows.ps1"
$exe=(Resolve-Path 'dist/Release/win-x64/Monitor/Forge Monitor.exe').Path
$watch=[Diagnostics.Stopwatch]::StartNew()
$startInfo=[Diagnostics.ProcessStartInfo]::new($exe,"--compact --portable")
if($Hidden){$startInfo.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden}
$p=[Diagnostics.Process]::Start($startInfo)
try {
    do {Start-Sleep -Milliseconds 10;$windows=[ForgeChecks]::Windows($p.Id)} until($p.HasExited -or $windows.ContainsValue('Forge Monitor · Compact') -or $watch.ElapsedMilliseconds -gt 5000)
    if(!$windows.ContainsValue('Forge Monitor · Compact')){throw 'Cannot benchmark a missing or already running window'}
    $start=$watch.ElapsedMilliseconds
    Start-Sleep -Seconds 5
    if(!$Hidden){Save-ForgeCapture @($windows.Keys)[0] "$pwd\artifacts\compact.png"}
    $p.Refresh()
    $cpu=$p.TotalProcessorTime.TotalSeconds
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $samples=foreach($i in 1..$Seconds){
        Start-Sleep -Milliseconds 1000
        $p.Refresh()
        if($p.HasExited){throw "Monitor closed before sample $i with exit $($p.ExitCode)"}
        [pscustomobject]@{Second=$i;WorkingMB=$p.WorkingSet64/1MB;PrivateMB=$p.PrivateMemorySize64/1MB;Handles=$p.HandleCount}
    }
    $ratio=100*($p.TotalProcessorTime.TotalSeconds-$cpu)/$clock.Elapsed.TotalSeconds/[Environment]::ProcessorCount
    $summary=[ordered]@{Hidden=$Hidden.IsPresent;WindowMs=$start;Seconds=$clock.Elapsed.TotalSeconds;CpuPercent=$ratio;LogicalCPUs=[Environment]::ProcessorCount;WorkingMiB=($samples|Measure-Object WorkingMB -Average).Average;PrivateMiB=($samples|Measure-Object PrivateMB -Average).Average;First=$samples[0];Last=$samples[-1]}
    $samples|Export-Csv artifacts/performance.csv
    $summary|ConvertTo-Json | Tee-Object -FilePath artifacts/performance.json
} finally {
    foreach($h in [ForgeChecks]::Windows($p.Id).Keys){$null=[ForgeChecks]::PostMessage($h,16,0,0)}
    if(!$p.WaitForExit(4000)){$p.Kill();throw 'Unexpected timeout'}
    if($p.ExitCode){throw "Exit code $($p.ExitCode)"}
}

