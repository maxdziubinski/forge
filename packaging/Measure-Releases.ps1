# Read-only audit of a complete set of published Windows x64 editions.
param([ValidateSet('win-x64','framework')][string]$Flavour='win-x64',[string[]]$Editions)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Storage.ps1"
. "$PSScriptRoot\Publish.ps1"
$base="$forgeRoot\dist\Release\$Flavour"
$exclusive=@{
    Crypto='BouncyCastle|CryptoToolkit|System\.IO\.Hashing'
    Developer='Cronos|Markdig|TransactSql|zxing|YamlDotNet'
    Files='PdfPig'
}
foreach($ed in $forgeEditions){
    if($Editions -and $ed -notin $Editions){continue}
    $dir="$base\$ed"
    if(!(Test-Path -LiteralPath $dir)){continue}
    $name=if($ed -eq 'Full'){'Forge'}else{"Forge $ed"}
    $zip="$base\$name.zip"
    Assert-ForgePath $dir
    Assert-ForgePath $zip
    Test-ForgeArchive $zip $ed
    $report=Get-Content -LiteralPath "$dir\build-report.json" -Raw | ConvertFrom-Json -AsHashtable
    if($report.SelfContained -ne ($Flavour -eq 'win-x64')){throw "Unexpected runtime for $ed"}
    $modules=$report.Modules
    $expected=if($ed -eq 'Custom'){$modules}elseif($ed -eq 'Full'){$forgeEditions | Where-Object {$_ -notin 'Full','Custom'}}else{$ed}
    if(Compare-Object @($expected) @($modules)){throw "Profile mismatch for $ed"}
    $listed=@(Get-ForgeOldFiles $dir $zip $ed)
    $files=@($listed | ForEach-Object {Get-Item -LiteralPath "$dir\$_"})
    if($listed -match '\.pdb$'){throw "Debug symbols found in $ed"}
    foreach($m in $forgeEditions | Where-Object {$_ -notin 'Full','Custom'}){
        if(("Forge.$m.dll" -in $listed) -ne ($m -in $modules)){throw "$ed assembly mismatch for $m"}
        if($m -notin $modules -and $exclusive[$m] -and (($listed + $report.Dependencies) -match $exclusive[$m])){
            throw "Foreign $m dependencies in $ed"
        }
    }
    if(('Forge.Telemetry.dll' -in $listed) -ne ('System' -in $modules -or 'Monitor' -in $modules)){throw "Sensor dependency mismatch in $ed"}
    if($ed -eq 'Monitor' -and $listed -match '^(Forge\.(UI|Shell)|PresentationFramework)\.dll$'){throw 'Shell in Monitor'}
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try {
        if(Compare-Object $listed @($archive.Entries.FullName)){throw "ZIP file list differs for $ed"}
        foreach($entry in $archive.Entries){
            $s=$entry.Open()
            try {$digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($s))}
            finally {$s.Dispose()}
            if($digest -ne (Get-ForgeDigest "$dir\$($entry.FullName)")){throw "ZIP contents differ for $ed"}
        }
    } finally {$archive.Dispose()}
    [pscustomobject]@{
        Edition=$ed
        Version=$report.Version
        Modules=$modules
        ExeBytes=([IO.FileInfo]::new("$dir\$name.exe")).Length
        FolderBytes=[long]($files | Measure-Object Length -Sum).Sum
        ZipBytes=([IO.FileInfo]::new($zip)).Length
        Libraries=@($files | Where-Object Extension -EQ '.dll' | Sort-Object Length -Descending | Select-Object -First 5 Name,Length)
        Dependencies=@($report.Dependencies | Where-Object {$_ -notlike 'Forge*'})
    }
}
