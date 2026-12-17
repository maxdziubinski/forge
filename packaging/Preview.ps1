# Render locally with PowerShell's Markdig parser. No GitHub connection.
param([ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Name='Forge')
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Storage.ps1"
$path="$forgeRoot\public\$Name"
Assert-ForgePath $path
$body=(ConvertFrom-Markdown -LiteralPath "$path\README.md").Html
$preview="$forgeRoot\public\$Name-preview.html"
Assert-ForgePath $preview
@"
<!doctype html>
<html lang="en-AU"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src 'self' file:; style-src 'unsafe-inline'">
<base href="./$Name/"><title>Forge · README preview</title>
<style>
:root{color-scheme:light dark;--bg:#fff;--ink:#1f2328;--muted:#f6f8fa;--rule:#d1d9e0;--link:#0969da}
@media(prefers-color-scheme:dark){:root{--bg:#0d1117;--ink:#e6edf3;--muted:#151b23;--rule:#333c45;--link:#79c0ff}}
body{background:var(--bg);color:var(--ink);font:16px/1.54 "Segoe UI",sans-serif;margin:0}
article{margin:28px auto;max-width:950px;padding:3vw;border:1px solid var(--rule);border-radius:7px}
img{max-width:100%;vertical-align:middle}h1,h2{line-height:1.3;padding-bottom:.35em;border-bottom:1px solid var(--rule)}
a{color:var(--link);text-decoration:none}a:hover{text-decoration:underline}table{border-collapse:collapse}
td,th{border:1px solid var(--rule);padding:8px 13px}th,tr:nth-child(even),pre{background:var(--muted)}
pre{padding:16px;overflow:auto;border-radius:6px}summary{cursor:pointer}code{font:14px Consolas,monospace}
</style></head><body><article>$body</article></body></html>
"@ | Set-Content -LiteralPath $preview -Encoding utf8
Write-Host $preview
