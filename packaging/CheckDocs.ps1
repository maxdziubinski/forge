$ErrorActionPreference='Stop'
. "$PSScriptRoot/Storage.ps1"
$repo=(Get-Content "$PSScriptRoot/repository.json" -Raw|ConvertFrom-Json).repository
$paths=Get-Content -LiteralPath "$PSScriptRoot/public-files.txt"
$checks=0
foreach($path in $paths | Where-Object {$_ -like '*.md'}){
    $doc=Join-Path $forgeRoot $path
    $content=[IO.File]::ReadAllText($doc)
    foreach($match in [regex]::Matches($content,'(?m)\]\(([^)\s]+)\)|(?:href|src)="([^"]+)"|^\[[^\]]+\]:\s+(\S+)')){
        $href=($match.Groups | Select-Object -Skip 1 | Where-Object Success)[0].Value
        if($href -like 'https://*' -or $href -ceq 'mailto:admin@mxdzdev.com'){continue}
        $relative,$anchor=$href -split '#',2
        $target=if($relative){[IO.Path]::GetFullPath($relative,[IO.Path]::GetDirectoryName($doc))}else{$doc}
        Assert-ForgePath $target
        $leaf=[IO.Path]::GetRelativePath($forgeRoot,$target).Replace('\','/')
        if($leaf -cnotin $paths -or ![IO.File]::Exists($target)){throw "Missing link in $path to $href"}
        if($anchor -and !([IO.File]::ReadAllText($target) -match "(?im)^#+\s+$([regex]::Escape($anchor))\s*$")){throw "Missing fragment $href"}
        $checks++
    }
}
$readme=Get-Content "$forgeRoot\README.md" -Raw
$cli=Get-Content "$forgeRoot\docs\Command-Line.md" -Raw
foreach($ed in $forgeEditions){
    $expected=if($repo){"https://github.com/$repo/releases/latest/download/Forge-$ed-x64.zip"}else{'docs/Installation.md#downloads'}
    if(!$readme.Contains("[$ed]: $expected")){throw "Invalid release link for $ed"}
}
if($repo){
    foreach($link in "https://github.com/$repo/issues/new/choose","https://github.com/$repo/releases/latest/download/SHA256SUMS.txt"){
        if(!$readme.Contains($link)){throw 'Check issue and checksum destinations'}
    }
}
foreach($catalog in Get-ChildItem "$forgeRoot\src\*\tools.json"){
    $guide=if($catalog.Directory.Name -eq 'CryptoToolkit'){'Crypto'}else{$catalog.Directory.Name}
    $text=Get-Content -LiteralPath "$forgeRoot\docs\$guide.md" -Raw
    foreach($tool in Get-Content $catalog.FullName -Raw | ConvertFrom-Json){
        if(!$cli.Contains($tool.Id) -or !$text.Contains($tool.Name)){throw "Missing tool documentation for $($tool.Id)"}
    }
}
Write-Host "$checks local references checked. Catalogue and release links checked."
