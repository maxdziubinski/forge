param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$reports=foreach($item in Get-ChildItem -LiteralPath $Directory -File -Filter 'Forge*.zip' | Sort-Object Name) {
    if($item.BaseName -notmatch '^Forge( (Monitor|Crypto|Developer|Files|System|Network|Custom))?$'){continue}
    $zip=[IO.Compression.ZipFile]::OpenRead($item.FullName)
    try {
        $entry=$zip.GetEntry('build-report.json')
        if(!$entry -or $entry.Length -gt 1MB){throw "Invalid report in $item"}
        $reader=[IO.StreamReader]::new($entry.Open())
        try {$report=$reader.ReadToEnd() | ConvertFrom-Json} finally {$reader.Dispose()}
        $report.PSObject.Properties.Remove('Files')
        $report | Add-Member NoteProperty ZipBytes $item.Length
        $report | Add-Member NoteProperty ZipSha256 (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
        $report
    } finally {$zip.Dispose()}
}
if($reports){
    ConvertTo-Json -InputObject @($reports | Sort-Object Edition) -Depth 6 |
        Set-Content -LiteralPath (Join-Path $Directory 'editions.json') -Encoding utf8
}
