# Shared path checks for publication, verification and cleanup. Never follow links.
$forgeRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$forgeEditions='Full','Crypto','Monitor','Network','Developer','Files','System','Custom'
function Assert-ForgePath([string]$Path) {
    $absolute=[IO.Path]::GetFullPath($Path)
    if(!$absolute.StartsWith("$forgeRoot\",[StringComparison]::OrdinalIgnoreCase)){
        throw "Refusing path outside the Forge workspace: $Path"
    }
    for($part=$absolute;$part -ne $forgeRoot;$part=[IO.Path]::GetDirectoryName($part)){
        if([IO.Path]::GetFileName($part) -in '.git','.codex','.agents'){throw "Protected path: $part"}
        try { $attributes=[IO.File]::GetAttributes($part) }
        catch [IO.FileNotFoundException],[IO.DirectoryNotFoundException] { continue }
        if($attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw "Refusing linked path: $part"}
    }
}
function Get-ForgeOutputFiles([string]$Directory) {
    Assert-ForgePath $Directory
    if(![IO.Directory]::Exists($Directory)){return}
    $pending=[Collections.Generic.Stack[string]]::new()
    $pending.Push($Directory)
    while($pending.Count){
        foreach($entry in ([IO.DirectoryInfo]::new($pending.Pop())).EnumerateFileSystemInfos()){
            if($entry.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)){throw "Refusing link: $($entry.FullName)"}
            if($entry -is [IO.DirectoryInfo]){
                if($entry.Name -notin 'Settings','MonitorLogs','.git','.codex','.agents'){$pending.Push($entry.FullName)}
            } else {$entry}
        }
    }
}
function Get-ForgeBuildFiles([string]$Project,[string]$RidOutput='') {
    # Read compiler lists as evidence only. Never delete a path taken from a list.
    $listed=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $obj=@(Get-ForgeOutputFiles "$Project\obj")
    foreach($f in $obj){
        if($f.Name -like '*.csproj.FileListAbsolute.txt'){
            foreach($line in [IO.File]::ReadLines($f.FullName)){[void]$listed.Add($line)}
        }
    }
    $bin=if($RidOutput){"$Project\bin\$RidOutput"}else{"$Project\bin"}
    foreach($f in Get-ForgeOutputFiles $bin){
        $rel=[IO.Path]::GetRelativePath("$Project\bin",$f.FullName)
        if($rel -notmatch '^(Debug|Release)\\net10\.0(-windows)?\\(win-x64\\)?([a-z]{2}(-[a-z]{2,4})?\\)?[^\\]+$'){continue}
        if(($listed.Contains($f.FullName) -and $f.Name -match '\.(dll|pdb|exe|deps\.json|runtimeconfig\.json)$') -or
            $f.Name -match '^\.msCoverageSourceRootsMapping_(Forge|CryptoToolkit)\.Tests$'){$f}
    }
    if($RidOutput){return}
    foreach($f in $obj){
        $rel=[IO.Path]::GetRelativePath("$Project\obj",$f.FullName)
        if($rel -match '^(project\.(assets\.json|nuget\.cache)|[\w.]+\.csproj\.nuget\.(dgspec\.json|g\.props|g\.targets))$'){$f;continue}
        if($rel -notmatch '^(Debug|Release)\\net10\.0(-windows)?\\(win-x64\\)?(ref(int)?\\|Themes?\\|Assets\\)?[^\\]+$'){continue}
        if($f.Name -match '\.(AssemblyInfo|AssemblyAttributes|GlobalUsings\.g)\.cs$|^(App|MainWindow)\.g\.cs$'){
            if(([IO.File]::ReadLines($f.FullName) | Select-Object -First 6) -match '<auto-?generated'){$f}
        } elseif($f.Name -match '^(apphost\.exe|singlefilehost\.exe|PublishOutputs\.[0-9a-f]+\.txt|[\w.]+\.csproj\.FileListAbsolute\.txt|[\w.]+\.(assets|csproj\.AssemblyReference|genbundle|genpublishdeps|genruntimeconfig|AssemblyInfoInputs)\.cache|[\w.]+\.GeneratedMSBuildEditorConfig\.editorconfig)$'){
            $f
        } elseif($f.Name -eq 'CryptoToolkit.deps.json' -and $rel -like '*\win-x64\*' -and $Project -eq "$forgeRoot\src\CryptoToolkit"){
            $f
        } elseif($f.Name -eq 'Dark.baml' -and $rel -like '*\Theme\*' -and $Project -eq "$forgeRoot\src\CryptoToolkit"){
            $f
        } elseif($listed.Contains($f.FullName) -and $f.Name -match '\.(dll|pdb|baml|cache|resources|up2date|deps\.json)$'){$f}
    }
}
function Remove-ForgeFiles([IO.FileInfo[]]$Files,[switch]$Preview) {
    $parents=[Collections.Generic.HashSet[string]]::new()
    foreach($file in $Files){
        Assert-ForgePath $file.FullName
        if($Preview){continue}
        if($forgeTracked -and $forgeTracked.Contains($file.FullName)){throw "Tracked file: $file"}
        if([IO.File]::GetAttributes($file.FullName).HasFlag([IO.FileAttributes]::ReparsePoint)){throw "Refusing link: $file"}
        [IO.File]::Delete($file.FullName)
        [void]$parents.Add($file.DirectoryName)
    }
    # Only empty build directories. No recursive removal or deletion of unrelated files.
    foreach($parent in $parents){
        for($p=$parent;$p.StartsWith("$forgeRoot\",[StringComparison]::OrdinalIgnoreCase);$p=[IO.Path]::GetDirectoryName($p)){
            if([IO.Path]::GetRelativePath($forgeRoot,$p) -notmatch '^(src|tests|artifacts|\.tools)\\[^\\]+\\(bin|obj)(\\|$)' -or ![IO.Directory]::Exists($p)){break}
            if([IO.Directory]::EnumerateFileSystemEntries($p).GetEnumerator().MoveNext()){break}
            [IO.Directory]::Delete($p,$false)
        }
    }
}
