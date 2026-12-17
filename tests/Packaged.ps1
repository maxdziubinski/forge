param([string[]]$Editions,[string]$PublicFolder,[switch]$CaptureCompact)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Windows.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$base="$pwd\dist\Release\win-x64"
. "$PSScriptRoot/TestWorkspace.ps1"
$all=@('Crypto','Monitor','Network','Developer','Files','System')
$apps=@{}
function Start-CheckedForge([string]$Edition,[string]$Options,[string]$Title) {
    $p=[Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]::new($apps[$Edition],"$Options --portable"))
    $watch=[Diagnostics.Stopwatch]::StartNew()
    do {Start-Sleep -Milliseconds 45;$windows=[ForgeChecks]::Windows($p.Id)}until($p.HasExited -or $windows.ContainsValue($Title) -or $watch.ElapsedMilliseconds -gt 6000)
    Start-Sleep -Milliseconds 500
    if($p.HasExited -or !$windows.ContainsValue($Title)){
        if(!$p.HasExited){$p.Kill()}
        throw "Failed to open $Edition $Options"
    }
    Write-Host "Opened $Title from $Edition $Options"
    return $p
}
function Close-CheckedForge($p){
    if(!$p -or $p.HasExited){return}
    foreach($handle in [ForgeChecks]::Windows($p.Id).Keys){$null=[ForgeChecks]::PostMessage($handle,16,0,0)}
    if(!$p.WaitForExit(4000)){$p.Kill();throw 'Shutdown timed out'}
    if($p.ExitCode){throw "Exit code $($p.ExitCode)"}
}
$test=New-ForgeTestRun 'smoke'
try {
    if(!$Editions){$Editions=@('Full','Custom')+$all}
    foreach($ed in $Editions) {
        $name=if($ed -eq 'Full'){'Forge'}else{"Forge $ed"}
        $zip="$base\$name.zip"
        $dir="$test\$ed"
        Test-ForgeArchive $zip $ed
        if($PublicFolder){
            $asset="$PublicFolder\Forge-$ed-x64.zip"
            if((Get-ForgeDigest $asset) -ne (Get-ForgeDigest $zip)){throw 'Unverified release package'}
            $zip=$asset
        }
        [IO.Compression.ZipFile]::ExtractToDirectory($zip,$dir)
        $apps[$ed]="$dir\$name.exe"
        if((Test-Path "$dir\Settings") -or (Test-Path "$dir\portable.flag")){throw 'Unexpected user data'}
        $report=Get-Content "$dir\build-report.json" -Raw|ConvertFrom-Json
        $expected=if($ed -eq 'Full'){$all}elseif($ed -eq 'Custom'){@('Crypto','Monitor','Network')}else{$ed}
        if(Compare-Object @($expected) @($report.Modules)){throw "Incorrect $ed profile"}
        foreach($m in $all){
            if((Test-Path "$dir\Forge.$m.dll") -ne ($m -in $expected)){throw 'Module leak'}
        }
        if('Crypto' -notin $expected -and (Test-Path "$dir\BouncyCastle.Cryptography.dll")){throw 'Crypto leak'}
        $title=if($ed -eq 'Custom'){'Forge'}else{$name}
        $p=Start-CheckedForge $ed '' $title
        try{
            if($ed -eq 'Full' -and ($p.Modules.ModuleName -match 'Forge\.(Monitor|Crypto|Developer|Files|System|Network)\.dll')){throw 'Home eagerly loaded modules'}
        }finally {Close-CheckedForge $p}
    }
    if($apps.Network){
        # A partial extraction should leave a usable shell with clear guidance.
        Add-Type -AssemblyName UIAutomationClient
        Add-Type -AssemblyName UIAutomationTypes
        $module="$test\Network\Forge.Network.dll"
        $absent="$module.absent"
        Assert-ForgePath $module
        Assert-ForgePath $absent
        [IO.File]::Move($module,$absent)
        try{
            $p=Start-CheckedForge Network '--tool subnet-calculator' 'Forge Network'
            try{
                $handle=([ForgeChecks]::Windows($p.Id).GetEnumerator() | Where-Object Value -eq 'Forge Network').Key
                $root=[System.Windows.Automation.AutomationElement]::FromHandle($handle)
                $query=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,'Tool could not load. Check the edition files.')
                if(!$root.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$query)){throw 'Missing module message unavailable'}
                Write-Host 'Missing module handled in disposable copy'
            }finally{Close-CheckedForge $p}
        }finally{[IO.File]::Move($absent,$module)}
    }
    if($CaptureCompact -and $apps.Monitor){
        $compact=Start-CheckedForge Monitor '--compact' 'Forge Monitor · Compact'
        try{
            Start-Sleep -Milliseconds 1800
            $handle=([ForgeChecks]::Windows($compact.Id).GetEnumerator() | Where-Object Value -eq 'Forge Monitor · Compact').Key
            $gallery="$forgeRoot\artifacts\gallery"
            Assert-ForgePath "$gallery\compact-window.png"
            [void][IO.Directory]::CreateDirectory($gallery)
            Save-ForgeCapture $handle "$gallery\compact-window.png"
        } finally {Close-CheckedForge $compact}
    }
    if($apps.Full){
    foreach($m in $all | Where-Object {$_ -ne 'Monitor'}){
        $p=Start-CheckedForge Full "--$($m.ToLowerInvariant())" "Forge $m"
        try{if("Forge.$m.dll" -notin $p.Modules.ModuleName){throw "Missing $m"}}finally{Close-CheckedForge $p}
    }
    foreach($t in @('hash-generator','subnet-calculator')) {
        $category=if($t -eq 'hash-generator'){'Crypto'}else{'Network'}
        $p=Start-CheckedForge Full "--tool $t" "Forge $category"
        Close-CheckedForge $p
    }
    }
    foreach($edition in 'Full','Monitor','Custom'){
        if(!$apps[$edition]){continue}
        $argsOverlay=if($edition -eq 'Monitor'){'--overlay'}else{'--monitor --overlay'}
        $p=Start-CheckedForge $edition $argsOverlay 'Forge Monitor · Overlay'
        try {
            if($p.Modules.ModuleName -match 'Forge\.(Shell|UI|Crypto|Network)\.dll'){throw 'Overlay loaded unrelated assemblies'}
            if(!$apps.Monitor){continue}
            $second=[Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]::new($apps.Monitor,'--overlay --portable'))
            if(!$second.WaitForExit(4000) -or $second.ExitCode){throw 'Overlay launch did not forward'}
            Start-Sleep -Milliseconds 300
            if([ForgeChecks]::Windows($p.Id).Count -ne 1){throw 'Multiple overlays'}
        } finally {Close-CheckedForge $p}
    }
    if($apps.Full -and $apps.Monitor){
    $suiteApp=Start-CheckedForge Full '' 'Forge'
    try {
        $monitor=Start-CheckedForge Full '--monitor --compact' 'Forge Monitor · Compact'
        try {
            if($monitor.Modules.ModuleName -match 'Forge\.(Shell|UI|Crypto|Network)\.dll'){throw 'Monitor loaded unrelated assemblies'}
            $second=[Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]::new($apps.Monitor,'--widget --portable'))
            if(!$second.WaitForExit(4000) -or $second.ExitCode -ne 0){throw 'Second monitor did not forward'}
            Close-CheckedForge $suiteApp
            Start-Sleep -Milliseconds 500
            if([ForgeChecks]::Windows($monitor.Id).Count -ne 2){throw 'Expected two independent monitor windows'}
            Write-Host 'Shared engine survived closing Forge'
        } finally {Close-CheckedForge $monitor}
    } finally {Close-CheckedForge $suiteApp}
    }
    Write-Host 'Package checks passed.'
} finally {Remove-ForgeTestRun $test}
