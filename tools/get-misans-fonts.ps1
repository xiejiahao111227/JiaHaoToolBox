# 下载小米官方 MiSans 字体并解压到 JiaHaoToolBox/Fonts。
#
# 为什么要单独下载、不把字体文件提交进仓库：
# MiSans 许可协议（https://hyperos.mi.com/font/zh/download/）第 3 条禁止“单独将 MiSans 字体
# 或其组件对外租赁、再许可、给予、出借或进一步分发字体软件”。把 OTF 直接放进公开仓库属于
# 再分发字体软件；而把字体作为程序集资源内嵌进应用是官方 FAQ 明确允许的“嵌入式字体”用法。
# 因此仓库只保留许可文本（Fonts/MiSans-LICENSE.txt），字体文件由本脚本在构建前从官方地址获取。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/get-misans-fonts.ps1
# 需要联网；字体约 26 MB，下载包约 218 MB（含全部字重与语言变体，脚本只取所需的 4 个）。
param(
    [string]$Destination = (Join-Path $PSScriptRoot '..\JiaHaoToolBox\Fonts'),
    [string]$ArchiveUrl = 'https://hyperos.mi.com/font-download/MiSans.zip'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$wanted = @(
    'MiSans-Regular.otf',
    'MiSans-Medium.otf',
    'MiSans-Semibold.otf',
    'MiSans-Bold.otf'
)

$Destination = [System.IO.Path]::GetFullPath($Destination)
if (-not (Test-Path -LiteralPath $Destination)) { New-Item -ItemType Directory -Path $Destination -Force | Out-Null }

$missing = @($wanted | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Destination $_)) })
if ($missing.Count -eq 0) {
    Write-Output "MiSans 字体已存在，跳过下载：$Destination"
    exit 0
}

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('misans-' + [Guid]::NewGuid().ToString('N'))
$archive = Join-Path $tempRoot 'MiSans.zip'
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
try {
    Write-Output "下载官方 MiSans 字体包：$ArchiveUrl"
    Invoke-WebRequest -Uri $ArchiveUrl -OutFile $archive -TimeoutSec 1800 -UseBasicParsing

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($name in $missing) {
            $entry = $zip.Entries | Where-Object { $_.FullName -match ('^MiSans/otf/' + [regex]::Escape($name) + '$') } | Select-Object -First 1
            if (-not $entry) {
                $entry = $zip.Entries | Where-Object { $_.FullName -match ([regex]::Escape($name) + '$') -and $_.FullName -like 'MiSans/otf/*' } | Select-Object -First 1
            }
            if (-not $entry) { throw "官方压缩包里找不到 $name" }

            $target = Join-Path $Destination $name
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
            $hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLower()
            Write-Output ("  已解压 {0}  ({1:N0} 字节, SHA256 {2})" -f $name, (Get-Item -LiteralPath $target).Length, $hash)
        }
    }
    finally {
        $zip.Dispose()
    }

    Write-Output "完成：MiSans 字体已放入 $Destination"
    Write-Output "许可文本：JiaHaoToolBox/Fonts/MiSans-LICENSE.txt（嵌入应用时须在软件中注明使用 MiSans）"
}
finally {
    if (Test-Path -LiteralPath $tempRoot) { Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue }
}
