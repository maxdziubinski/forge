[CmdletBinding()]
param(
    [ValidateSet('Full','Crypto','Monitor','Network','Developer','Files','System','Custom','All')]
    [string]$Edition='Full',
    [string[]]$Modules,
    [ValidateSet('Release','Debug')][string]$Configuration='Release',
    [switch]$Dev,[switch]$FrameworkDependent,[switch]$Offline,[switch]$NoZip,[switch]$Clean,[switch]$KeepBuildFiles
)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
. ./packaging/Storage.ps1
. ./packaging/Publish.ps1
if($Dev){
    if($Edition -eq 'All'){throw 'Choose one edition for development.'}
    if(!$PSBoundParameters.ContainsKey('Configuration')){$Configuration='Debug'}
}
. ./packaging/Icon.ps1
. ./packaging/Environment.ps1
$map=[ordered]@{Crypto='CryptoToolkit';Monitor='Monitor';Network='Network';Developer='Developer';Files='Files';System='System'}
$known=@($map.Keys)
$available=$known
if($Edition -eq 'Custom') {
    $requested=@($Modules -split ',' | ForEach-Object {$_.Trim()})
    if(!$Modules -or @($requested | Where-Object {$_ -notin $available}).Count) {throw 'Custom requires supported module names.'}
} elseif ($Modules) {throw 'Use -Modules only for Custom.'}
$editions=if($Edition -eq 'All'){@('Full')+$available}else{@('Full','Custom')+$known | Where-Object {$_ -eq $Edition}}
Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach($ed in $editions) {
    $selected=@($available | Where-Object {$ed -eq 'Full' -or $_ -eq $ed -or ($ed -eq 'Custom' -and $_ -in $requested)})
    if(!$selected.Count) {throw 'Edition unavailable.'}
    $releaseVersion=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].Version
    if(([xml](Get-Content packaging/app.manifest -Raw)).assembly.assemblyIdentity.version -ne "$releaseVersion.0"){
        throw 'Align packaging/app.manifest with Directory.Build.props before building.'
    }
    $name=if ($ed -eq 'Full'){'Forge'}else{"Forge $ed"}
    $flavour=if($FrameworkDependent){'framework'}else{'win-x64'}
    $base="$PSScriptRoot\dist\$Configuration\$flavour"
    $out="$base\$ed"
    $work="$PSScriptRoot\artifacts\$ed"
    $project="$work\Host.csproj"
    $icon="$work\Forge.ico"
    foreach($path in $project,$icon,"$work\bin","$work\obj"){Assert-ForgePath $path}
    [void][IO.Directory]::CreateDirectory($work)
    if(![IO.File]::Exists($icon) -or [IO.File]::GetLastWriteTimeUtc($icon) -lt [IO.File]::GetLastWriteTimeUtc("$PSScriptRoot\packaging\Icon.ps1")){
        Write-ForgeIcon $icon $ed
    }
    $refs=@()
    if($selected -contains 'Monitor'){$refs+='<RuntimeHostConfigurationOption Include="System.GC.ConserveMemory" Value="7" />'}
    $defines=@()
    $toolIds=@()
    if($selected -contains 'Monitor') {$defines+='MONITOR'}
    if($selected.Count -gt 1 -or $selected -notcontains 'Monitor') {
        $refs+='<ProjectReference Include="../../src/Shell/Shell.csproj" />'
        $defines+='SHELL'
    }
    foreach($m in $selected) {
        $dir=$map[$m]
        $refs+="<ProjectReference Include='../../src/$dir/$dir.csproj' />"
        $refs+="<EmbeddedResource Include='../../src/$dir/tools.json' LogicalName='$m.json' />"
        foreach($t in (Get-Content "src/$dir/tools.json" -Raw | ConvertFrom-Json)) {
            if(!$t.Name -or !$t.Description -or !$t.Icon -or $t.Id -notmatch '^[a-z0-9-]+$' -or $t.Id -in $toolIds){throw "Invalid registration $($t.Id)"}
            $toolIds+=$t.Id
        }
    }
    $content=@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <OutputType>WinExe</OutputType>
    <EnableDefaultItems>false</EnableDefaultItems>
    <AssemblyName>$name</AssemblyName>
    <Product>$name</Product>
    <ApplicationIcon>Forge.ico</ApplicationIcon>
    <ApplicationManifest>../../packaging/app.manifest</ApplicationManifest>
    <DefineConstants>$($defines -join ';')</DefineConstants>
    <RestorePackagesWithLockFile>false</RestorePackagesWithLockFile>
    <SatelliteResourceLanguages>en</SatelliteResourceLanguages>
    <DisableTransitiveFrameworkReferences>false</DisableTransitiveFrameworkReferences>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="../../src/Host/Program.cs" />
    $($refs -join [Environment]::NewLine)
  </ItemGroup>
</Project>
"@
    if(![IO.File]::Exists($project) -or [IO.File]::ReadAllText($project) -cne $content){
        [IO.File]::WriteAllText($project,$content)
    }
    $extra=@()
    if($Clean -and $Dev){$extra+='--no-incremental'}
    if($Offline){$extra+="-p:RestoreSources=$env:NUGET_PACKAGES";$extra+='-p:NuGetAudit=false'}
    if($Dev){
        dotnet build $project -c $Configuration --no-self-contained @extra
        if($LASTEXITCODE){throw "Development build failed for $ed"}
        Write-Host "$work\bin\$Configuration\net10.0-windows\$name.exe"
        continue
    }
    $stage="$work\stage"
    $rollback="$work\rollback"
    $zip="$base\$name.zip"
    $tmp=if(!$NoZip){"$work\pending.zip"}
    foreach($path in $out,$zip,"$base\editions.json",$stage,$rollback,"$work\pending.zip"){
        Assert-ForgePath $path
    }
    foreach($path in $stage,$rollback,"$work\pending.zip"){
        if(Test-Path -LiteralPath $path){throw "Interrupted publication. Check $path before retrying."}
    }
    [void][IO.Directory]::CreateDirectory($base)
    if(!$NoZip){Test-ForgeArchive $zip $ed}
    $oldFiles=@(Get-ForgeOldFiles $out $zip $ed)
    if($Clean){
        dotnet clean $project -c $Configuration -r win-x64 -v:q
        if($LASTEXITCODE){throw "Clean failed for $ed"}
    }
    $self=(!$FrameworkDependent).ToString().ToLowerInvariant()
    if(!$FrameworkDependent){
        $minimum=[version]([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].ForgeRuntimeFloor
        $bundled=dotnet msbuild $project -nologo -getProperty:BundledNETCoreAppPackageVersion
        if($LASTEXITCODE){throw 'Cannot determine SDK runtime patch'}
        if([version]$bundled -lt $minimum){$extra+="-p:RuntimeFrameworkVersion=$minimum"}
    }
    dotnet publish $project -c $Configuration -r win-x64 --self-contained $self -o $stage -p:CopyOutputSymbolsToPublishDirectory=false @extra
    if($LASTEXITCODE) { throw "Publish failed for $ed" }
    $deps=(Get-Content "$stage\$name.deps.json" -Raw | ConvertFrom-Json).libraries.PSObject.Properties.Name
    if(!$FrameworkDependent){
        $runtime=(Get-Content "$stage\$name.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks
        foreach($packName in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App'){
            $pack=$runtime | Where-Object name -eq $packName
            if(!$pack -or [version]$pack.version -lt $minimum){throw "Runtime below $minimum in $ed"}
        }
    }
    foreach($m in $known) {
        if ((Test-Path "$stage\Forge.$m.dll") -ne ($selected -contains $m)) {throw "Isolation failure for $m"}
    }
    if($selected -notcontains 'Crypto' -and (Get-ChildItem $stage -Recurse -File | Where-Object Name -Match 'BouncyCastle|CryptoToolkit|System.IO.Hashing')) {throw 'Crypto dependencies leaked'}
    if($defines -notcontains 'SHELL' -and (Test-Path "$stage\Forge.Shell.dll")){throw 'Unexpected shell'}
    if(($selected -notcontains 'System') -and ($selected -notcontains 'Monitor') -and (Test-Path "$stage\Forge.Telemetry.dll")){throw 'Sensor library leaked'}
    if($defines -notcontains 'SHELL' -and (Test-Path "$stage\PresentationFramework.dll")){throw 'Unexpected WPF runtime'}
    if($selected -notcontains 'Developer' -and (Get-ChildItem $stage -File | Where-Object Name -Match 'Cronos|Markdig|zxing|YamlDotNet|ScriptDom')){throw 'Developer dependencies leaked'}
    if($selected -notcontains 'Files' -and (Get-ChildItem $stage -Filter '*PdfPig*')){throw 'PDF dependency leaked'}
    if($selected -contains 'Developer'){
        Copy-Item packaging/notices/Markdig.txt,packaging/notices/YamlDotNet.txt $stage
        Copy-Item "$env:NUGET_PACKAGES\cronos\0.13.0\LICENSE" "$stage\Cronos-LICENSE.txt"
    }
    if('Developer' -in $selected -or 'Files' -in $selected){Copy-Item packaging/notices/Apache-2.0.txt $stage}
    foreach($lib in $deps | Where-Object {$_ -like 'runtimepack.Microsoft.*.Runtime.win-x64/*'}){
        $pack,$version=$lib.Replace('runtimepack.','').Split('/')
        foreach($notice in @('LICENSE','LICENSE.TXT','THIRD-PARTY-NOTICES.TXT')){
            $file="$env:NUGET_PACKAGES\$pack\$version\$notice"
            if(Test-Path $file){Copy-Item $file "$stage\$pack-$notice"}
        }
    }
    if('Crypto' -in $selected -or 'Developer' -in $selected){
        Copy-Item packaging/notices/Microsoft-MIT.txt $stage
    }
    if('Crypto' -in $selected){
        Copy-Item "$env:NUGET_PACKAGES\bouncycastle.cryptography\2.7.0\LICENSE.md" "$stage\BouncyCastle-LICENSE.md"
        Copy-Item CRYPTO.md $stage
        Copy-Item "$env:NUGET_PACKAGES\system.io.hashing\10.0.0\THIRD-PARTY-NOTICES.TXT" "$stage\Hashing-notices.txt"
    }
    Copy-Item -LiteralPath 'THIRD-PARTY-NOTICES.md','GETTING-STARTED.md' -Destination $stage
    Copy-Item -LiteralPath 'LICENSE' -Destination "$stage\Forge-LICENSE.txt"
    # Some project references still copy symbols despite the SDK publish flag.
    foreach($symbol in Get-ChildItem -LiteralPath $stage -File -Filter '*.pdb'){
        Assert-ForgePath $symbol.FullName
        [IO.File]::Delete($symbol.FullName)
    }
    if($Configuration -eq 'Release'){
        foreach($file in Get-ChildItem -LiteralPath $stage -File | Where-Object Name -Match '^(Forge|CryptoToolkit).*\.(dll|exe)$'){
            $bytes=[IO.File]::ReadAllBytes($file.FullName)
            foreach($encoding in [Text.Encoding]::ASCII,[Text.Encoding]::Unicode){
                if($encoding.GetString($bytes) -match '(?i)[a-z]:\\(Users|AI)\\|[a-z]:\\(?![^\x00\r\n]*\\apphost\.pdb)[^\x00\r\n]{1,260}\.pdb'){
                    throw "Local path in $($file.Name)"
                }
            }
        }
    }
    $manifest=Get-ForgeManifest $stage
    $size=(Get-ChildItem $stage -File -Recurse | Measure-Object Length -Sum).Sum
    $report=[ordered]@{Edition=$ed;Version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup[0].Version;Modules=$selected;Tools=$toolIds;Dependencies=$deps;PayloadBytes=$size;SelfContained=(!$FrameworkDependent);Files=$manifest}
    $report|ConvertTo-Json -Depth 5|Set-Content "$stage\build-report.json" -Encoding utf8
    if(!$NoZip){
        [IO.Compression.ZipFile]::CreateFromDirectory($stage,$tmp,[IO.Compression.CompressionLevel]::Optimal,$false)
    }
    Set-ForgeRelease $stage $out $rollback $oldFiles $tmp $zip
    & "$PSScriptRoot\packaging\Report.ps1" -Directory $base
    # The RID-specific host bin contains another complete runtime after publish.
    if(!$KeepBuildFiles){
        $intermediates=@(Get-ForgeBuildFiles $work "$Configuration\net10.0-windows\win-x64")
        try { Remove-ForgeFiles -Files $intermediates }
        catch [UnauthorizedAccessException],[IO.IOException] {
            Write-Warning "Some intermediate binaries for $ed remain in artifacts. Close running builds and review clean.ps1 -DryRun."
        }
    }
    Write-Host "$out\$name.exe  |  $($selected -join ', ')  |  $([math]::Round($size/1MB,2)) MiB"
}
