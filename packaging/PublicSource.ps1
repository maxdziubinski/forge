# Copy only the reviewed paths, without inheriting local archives or tooling.
param([ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Name='Forge')
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Storage.ps1"
$out="$forgeRoot\public\$Name"
Assert-ForgePath $out
if(Test-Path -LiteralPath $out){throw "Preserving existing export. Choose a fresh -Name or review $out"}
& "$PSScriptRoot/CheckDocs.ps1"
$list=Get-Content -LiteralPath "$PSScriptRoot/public-files.txt"
foreach($entry in $list){
    if($entry -notmatch '^[a-zA-Z0-9_./-]+$' -or $entry -match '(^|/)(\.\.|\.git|obj|bin|dist|artifacts|\.tools|Settings)(/|$)|\.(dll|exe|zip|pdb|key|pgp|pem|pfx|log|bak)$'){throw "Blocked path $entry"}
    $source="$forgeRoot\$entry"
    Assert-ForgePath $source
    $file=Get-Item -LiteralPath $source -Force
    if($file.PSIsContainer -or $file.Length -gt 2MB){throw "Review file $entry"}
    if($file.Extension -ne '.png'){
        $text=[IO.File]::ReadAllText($source)
        if($text -match '(?i)(?:[A-Z]:\\(?:Users|AI)\\|-----BEGIN (?:[A-Z0-9 ]+ )?PRIVATE KEY(?: BLOCK)?-----\r?\n[A-Za-z0-9+/]{24}|gh[pousr]_[a-z0-9]{30,}|github_pat_[a-z0-9_]{40,}|AKIA[A-Z0-9]{16}|sk-[a-z0-9_-]{32,})'){throw "Review sensitive content in $entry"}
    }
}
foreach($entry in $list){
    $dest="$out\$entry"
    Assert-ForgePath $dest
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
    [IO.File]::Copy("$forgeRoot\$entry",$dest,$false)
}
Write-Host "Selected $($list.Count) source and documentation files in $out"
