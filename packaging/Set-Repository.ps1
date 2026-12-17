# Regenerate the reference links at the foot of README.md. Local changes only.
param([string]$Repository)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Storage.ps1"
$config="$PSScriptRoot\repository.json"
if(!$PSBoundParameters.ContainsKey('Repository')){$Repository=(Get-Content -LiteralPath $config -Raw | ConvertFrom-Json).repository}
if($Repository -and $Repository -notmatch '^[a-zA-Z0-9][a-zA-Z0-9-]*/[a-zA-Z0-9][a-zA-Z0-9_.-]*$'){throw 'Expected owner/repository'}
$readme="$forgeRoot\README.md"
$text=[IO.File]::ReadAllText($readme)
$marker='<!-- release-links -->'
if(!$text.Contains($marker)){throw 'Missing release link section'}
$head=$text.Substring(0,$text.IndexOf($marker))
$base="https://github.com/$Repository"
$links=foreach($edition in 'Full','Monitor','Crypto','Developer','Network','Files','System','Custom','Sums','Issues'){
    $target=if(!$Repository){
        if($edition -eq 'Issues'){'CONTRIBUTING.md'}else{'docs/Installation.md#downloads'}
    }elseif($edition -eq 'Issues'){"$base/issues/new/choose"}
    elseif($edition -eq 'Sums'){"$base/releases/latest/download/SHA256SUMS.txt"}
    else{"$base/releases/latest/download/Forge-$edition-x64.zip"}
    "[$edition]: $target"
}
[IO.File]::WriteAllText($readme,($head+$marker+[Environment]::NewLine+[Environment]::NewLine+($links -join [Environment]::NewLine)+[Environment]::NewLine))
[IO.File]::WriteAllText($config,(@{repository=[string]$Repository}|ConvertTo-Json)+[Environment]::NewLine)
