# Builds the self-contained offline MiSans UI preview page (preview/misans-preview.html).
# It embeds the same official OTF files the app embeds, the real glass theme backgrounds and
# the real SVG icons, so the preview works by simply opening the HTML in a browser (file://)
# without a local web server or network access.
$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)
$root = Split-Path -Parent $PSScriptRoot
$appDir = Join-Path $root 'JiaHaoToolBox'
$templatePath = Join-Path $root 'preview\misans-preview.template.html'
$outPath = Join-Path $root 'preview\misans-preview.html'

$html = [System.IO.File]::ReadAllText($templatePath, $utf8)

function To-DataUri([string]$path, [string]$mime) {
    if (-not (Test-Path -LiteralPath $path)) { throw "missing asset: $path" }
    return "data:$mime;base64," + [Convert]::ToBase64String([System.IO.File]::ReadAllBytes($path))
}

$fonts = @{
    '%%FONT330%%' = Join-Path $appDir 'Fonts\MiSans-Regular.otf'
    '%%FONT380%%' = Join-Path $appDir 'Fonts\MiSans-Medium.otf'
    '%%FONT520%%' = Join-Path $appDir 'Fonts\MiSans-Semibold.otf'
    '%%FONT630%%' = Join-Path $appDir 'Fonts\MiSans-Bold.otf'
}
foreach ($key in $fonts.Keys) {
    $html = $html.Replace($key, (To-DataUri $fonts[$key] 'font/otf'))
}
$html = $html.Replace('%%BG_LIGHT%%', (To-DataUri (Join-Path $appDir 'images\glass-light.png') 'image/png'))
$html = $html.Replace('%%BG_DARK%%', (To-DataUri (Join-Path $appDir 'images\glass-dark.png') 'image/png'))
$html = $html.Replace('%%APP_ICON%%', (To-DataUri (Join-Path $root 'preview\app-icon.png') 'image/png'))

# Replace only the icon placeholders actually used by the template (keeps the output as small as possible).
$usedIcons = [regex]::Matches($html, '%%ICON_([A-Za-z0-9\-]+)%%') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($name in $usedIcons) {
    $svgPath = Join-Path $appDir "images\$name.svg"
    $html = $html.Replace("%%ICON_$name%%", (To-DataUri $svgPath 'image/svg+xml'))
}

if ($html.Contains('%%')) {
    $left = [regex]::Matches($html, '%%[A-Za-z0-9_\-]+%%') | ForEach-Object { $_.Value } | Sort-Object -Unique
    throw ("unresolved placeholders: " + ($left -join ', '))
}

[System.IO.File]::WriteAllText($outPath, $html, $utf8)
Write-Output ("Built {0} ({1:N1} MB, {2} icons embedded)" -f $outPath, ((Get-Item -LiteralPath $outPath).Length / 1MB), $usedIcons.Count)
