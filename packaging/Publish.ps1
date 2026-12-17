# Keep a single rollback directory for the duration of a swap. Only replace
# previously published files whose contents still match the build evidence.
function Get-ForgeDigest([string]$Path) {
    $stream=[IO.File]::OpenRead($Path)
    try {[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))}
    finally {$stream.Dispose()}
}
function Get-ForgeManifest([string]$Directory) {
    $manifest=[ordered]@{}
    foreach($file in Get-ChildItem -LiteralPath $Directory -Force | Sort-Object Name){
        if($file.PSIsContainer -or $file.Name -notmatch '(\.(dll|exe|deps\.json|runtimeconfig\.json|txt|md)|-LICENSE)$'){
            throw "Unexpected publish file: $file"
        }
        Assert-ForgePath $file.FullName
        $manifest[$file.Name]=Get-ForgeDigest $file.FullName
    }
    $manifest
}
function Test-ForgeArchive([string]$Zip,[string]$Edition) {
    if(![IO.File]::Exists($Zip)){return}
    $index=Join-Path ([IO.Path]::GetDirectoryName($Zip)) 'editions.json'
    Assert-ForgePath $index
    $item=Get-Content -LiteralPath $index -Raw | ConvertFrom-Json | Where-Object Edition -EQ $Edition
    if(!$item -or $item.ZipSha256 -ne (Get-ForgeDigest $Zip)){throw "Unindexed or modified archive. Preserved $Zip"}
}
function Get-ForgeOldFiles([string]$Directory,[string]$Zip,[string]$Edition) {
    if(![IO.Directory]::Exists($Directory)){return}
    $report="$Directory\build-report.json"
    Assert-ForgePath $report
    $old=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json -AsHashtable
    if($old.Edition -ne $Edition){throw "Unmanaged folder: $Directory"}
    $expected=$old.Files
    if(!$expected){
        # Migrate older releases only with a matching, indexed sibling ZIP.
        Test-ForgeArchive $Zip $Edition
        if(![IO.File]::Exists($Zip)){throw "No manifest or ZIP to verify $Directory. Move it aside before publishing."}
        $expected=@{}
        $archive=[IO.Compression.ZipFile]::OpenRead($Zip)
        try {
            foreach($entry in $archive.Entries){
                $s=$entry.Open()
                try {$expected.Add($entry.FullName,[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($s)))}
                finally {$s.Dispose()}
            }
        } finally {$archive.Dispose()}
        if($expected['build-report.json'] -ne (Get-ForgeDigest $report)){throw "Archive differs from $Directory"}
        $expected.Remove('build-report.json')
    }
    $found=0
    foreach($file in Get-ChildItem -LiteralPath $Directory -Force){
        Assert-ForgePath $file.FullName
        if(($file.Name -eq 'Settings' -and $file.PSIsContainer) -or ($file.Name -eq 'portable.flag' -and !$file.PSIsContainer)){continue}
        if($file.Name -ne 'build-report.json' -and ($file.PSIsContainer -or
            $file.Name -notmatch '(\.(dll|exe|pdb|deps\.json|runtimeconfig\.json|txt|md)|-LICENSE)$' -or
            !$expected.Contains($file.Name) -or $expected[$file.Name] -ne (Get-ForgeDigest $file.FullName))){
            throw "Unknown or changed file preserved: $file"
        }
        $found++
        $file.Name
    }
    if($found -ne 1+$expected.Count){throw "Incomplete distribution: $Directory"}
}
function Set-ForgeRelease($Stage,$Destination,$Rollback,$OldFiles,$PendingZip,$Zip) {
    $saved=$false
    $installed=$false
    try {
        if([IO.Directory]::Exists($Destination)){
            [IO.Directory]::Move($Destination,$Rollback)
            $saved=$true
            if([IO.Directory]::Exists("$Rollback\Settings")){[IO.Directory]::Move("$Rollback\Settings","$Stage\Settings")}
            if([IO.File]::Exists("$Rollback\portable.flag")){[IO.File]::Move("$Rollback\portable.flag","$Stage\portable.flag")}
        }
        [IO.Directory]::Move($Stage,$Destination)
        $installed=$true
        if($PendingZip){[IO.File]::Move($PendingZip,$Zip,$true)}
    } catch {
        if($installed){[IO.Directory]::Move($Destination,$Stage)}
        if($saved){
            if([IO.Directory]::Exists("$Stage\Settings")){[IO.Directory]::Move("$Stage\Settings","$Rollback\Settings")}
            if([IO.File]::Exists("$Stage\portable.flag")){[IO.File]::Move("$Stage\portable.flag","$Rollback\portable.flag")}
            [IO.Directory]::Move($Rollback,$Destination)
        }
        throw
    }
    if($saved){
        foreach($leaf in $OldFiles){
            Assert-ForgePath "$Rollback\$leaf"
            [IO.File]::Delete("$Rollback\$leaf")
        }
        [IO.Directory]::Delete($Rollback,$false)
    }
}
