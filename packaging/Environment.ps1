$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
if(Test-Path "$PSScriptRoot\..\.tools\dotnet\dotnet.exe") {
    $env:DOTNET_ROOT=(Resolve-Path "$PSScriptRoot\..\.tools\dotnet").Path
    $env:PATH="$env:DOTNET_ROOT;$env:PATH"
    $env:DOTNET_CLI_HOME=(Resolve-Path "$PSScriptRoot\..\.tools").Path
    $env:NUGET_PACKAGES="$env:DOTNET_CLI_HOME\packages"
} else {
    $env:DOTNET_ROOT=Split-Path (Get-Command dotnet.exe).Source
    if(!$env:NUGET_PACKAGES){$env:NUGET_PACKAGES="$HOME\.nuget\packages"}
}
