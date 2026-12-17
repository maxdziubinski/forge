using namespace System.Windows.Automation
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Windows.ps1"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
. "$PSScriptRoot/TestWorkspace.ps1"
function Wait-ForgeWindow([string]$Title) {
    for($i=0;$i -lt 80;$i++){
        foreach($p in Get-Process -Name $name -ErrorAction SilentlyContinue){
            if($p.Path -ne $exe){continue}
            foreach($entry in [ForgeChecks]::Windows($p.Id,$true).GetEnumerator()){
                if($entry.Value -eq $Title){return [AutomationElement]::FromHandle($entry.Key)}
            }
        }
        Start-Sleep -Milliseconds 100
    }
    throw "Did not find $Title in $exe"
}
function Invoke-ForgeButton($Window,[string]$Text) {
    $condition=[AndCondition]::new(
        [PropertyCondition]::new([AutomationElement]::ControlTypeProperty,[ControlType]::Button),
        [PropertyCondition]::new([AutomationElement]::NameProperty,$Text))
    $button=$Window.FindFirst([TreeScope]::Descendants,$condition)
    if(!$button -or !$button.Current.IsEnabled){throw "Unavailable button $Text"}
    # WinForms invokes the modal editor synchronously. Post BM_CLICK so the
    # test can drive the dialogue while the dashboard is waiting for it.
    if($button.Current.NativeWindowHandle){
        if(![ForgeChecks]::PostMessage($button.Current.NativeWindowHandle,0xF5,0,0)){throw "Click failed for $Text"}
    } else {
        $button.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
    }
    Start-Sleep -Milliseconds 350
}
$captures="$forgeRoot\artifacts\test-results"
Assert-ForgePath $captures
[void][IO.Directory]::CreateDirectory($captures)
$root=New-ForgeTestRun 'monitor-preview'
try {
    foreach($name in 'Forge','Forge Monitor','Forge Custom'){
        $directory="$root\$name"
        $exe="$directory\$name.exe"
        $edition=if($name -eq 'Forge'){'Full'}else{$name.Substring(6)}
        Test-ForgeArchive "$pwd\dist\Release\win-x64\$name.zip" $edition
        [IO.Compression.ZipFile]::ExtractToDirectory("$pwd\dist\Release\win-x64\$name.zip",$directory)
        try {
            $app=[Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]::new($exe,'--portable'))
            if($name -ne 'Forge Monitor'){
                $suite=Wait-ForgeWindow 'Forge'
                Invoke-ForgeButton $suite 'Hardware monitor'
            }
            $dashboard=Wait-ForgeWindow 'Forge Monitor'
            Start-Sleep -Milliseconds 1100
            Invoke-ForgeButton $dashboard 'Overlay'
            $overlay=Wait-ForgeWindow 'Forge Monitor · Overlay'
            foreach($action in 'Apply','Cancel'){
                Invoke-ForgeButton $dashboard 'Appearance'
                $editor=Wait-ForgeWindow 'Settings  /  Appearance'
                foreach($style in 'Fluent','Classic','Retro','Minimal','Modern','Technical'){
                    Invoke-ForgeButton $editor $style
                }
                if($action -eq 'Cancel'){Invoke-ForgeButton $editor 'Modern'}
                Invoke-ForgeButton $editor $action
                if(!$dashboard.Current.IsEnabled){throw "Monitor remained blocked after $action"}
                $saved=Get-Content "$directory\Settings\appearance.json" -Raw | ConvertFrom-Json
                if($saved.Value.Global.Typeface -ne 'Consolas'){throw "Expected Technical after $action"}
                Save-ForgeCapture $dashboard.Current.NativeWindowHandle "$captures\$name-$action.png"
                if($overlay.Current.IsOffscreen){throw "Overlay hidden after $action"}
            }
            Invoke-ForgeButton $dashboard '✓ Overlay'
            Write-Host "$name appearance passed"
        } finally {
            foreach($p in Get-Process -Name $name -ErrorAction SilentlyContinue){
                if($p.Path -ne $exe){continue}
                $null=$p.CloseMainWindow()
                if(!$p.WaitForExit(4000)){$p.Kill();throw "Shutdown timed out for $name"}
                if($p.ExitCode){throw "Exit code $($p.ExitCode)"}
            }
        }
    }
    Write-Host "Captures in $captures"
} finally {Remove-ForgeTestRun $root}
