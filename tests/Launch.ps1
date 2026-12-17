param([string]$Edition='Crypto',[string]$Options='--tool hash-generator',[string]$Expected='Forge Crypto',[int]$Delay=1100)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Windows.ps1"
$name=if($Edition -eq 'Full'){'Forge'}else{"Forge $Edition"}
$exe=(Resolve-Path "dist/Release/win-x64/$Edition/$name.exe").Path
$watch=[Diagnostics.Stopwatch]::StartNew()
$p=[Diagnostics.Process]::Start([Diagnostics.ProcessStartInfo]::new($exe,"$Options --portable"))
try{
    do {Start-Sleep -Milliseconds 25;$windows=[ForgeChecks]::Windows($p.Id)} until($p.HasExited -or $windows.ContainsValue($Expected) -or $watch.ElapsedMilliseconds -gt 6000)
    $ms=$watch.ElapsedMilliseconds
    Start-Sleep -Milliseconds $Delay
    $windows=[ForgeChecks]::Windows($p.Id)
    Write-Output "$Edition $Options   $ms ms | $($windows.Values) | Exit $($p.ExitCode)"
    $p.Modules | Where-Object ModuleName -Match 'Forge|CryptoToolkit|BouncyCastle' | ForEach-Object ModuleName
    if($p.HasExited -or !$windows.ContainsValue($Expected)){throw 'Window check failed'}
    $window=($windows.GetEnumerator() | Where-Object Value -eq $Expected | Select-Object -First 1).Key
    Save-ForgeCapture $window "$pwd\artifacts\$Edition-$($Options.Replace(' ','')).png"
} finally {
    foreach($h in [ForgeChecks]::Windows($p.Id).Keys){$null=[ForgeChecks]::PostMessage($h,16,0,0)}
    if(!$p.WaitForExit(5500)){$p.Kill();throw 'Unexpected shutdown timeout'}
}

Write-Host "Exit $($p.ExitCode) Total $($watch.ElapsedMilliseconds)ms"; if($p.ExitCode){throw "Application exited with an error"}
