# 发布 WPF 安装器（installer_wpf）为单文件 exe，并把 Inno 静默核心追加到末尾
# 用法： powershell -File tools/build-prism-setup.ps1 [-Version 2.1.0] [-Dotnet dotnet] [-Iscc ISCC.exe]
# 产物： out\JiaHaoToolBox-Setup-<Version>.exe（WPF 单文件 + Inno 核心 payload）
param(
    [string]$Version = '2.1.0',
    [string]$Dotnet = 'dotnet',
    [string]$Iscc = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root 'out'
$core = Join-Path $outDir 'JiaHaoToolBox-Core.exe'
$projDir = Join-Path $root 'installer_wpf'
$publishDir = Join-Path $projDir 'publish'
$publishedExe = Join-Path $publishDir 'JiaHaoToolBox.Setup.exe'
$final = Join-Path $outDir "JiaHaoToolBox-Setup-$Version.exe"

if (-not (Test-Path -LiteralPath $core)) {
    if (-not $Iscc) {
        $Iscc = Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
        if (-not (Test-Path -LiteralPath $Iscc)) { $Iscc = Join-Path $env:LOCALAPPDATA 'Temp\dsh-tools\InnoSetup6-fresh\ISCC.exe' }
    }
    if (-not (Test-Path -LiteralPath $Iscc)) { throw '找不到 ISCC.exe，请安装 Inno Setup 6 或用 -Iscc 指定' }
    & $Iscc '/DMyOutName=JiaHaoToolBox-Core' (Join-Path $root 'setup\JiaHaoToolBox.iss')
    if ($LASTEXITCODE -ne 0) { throw "ISCC 失败：$LASTEXITCODE" }
}

Write-Output '发布 WPF 安装器（单文件自包含）…'
& $Dotnet publish (Join-Path $projDir 'JiaHaoToolBox.Setup.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败：$LASTEXITCODE" }
if (-not (Test-Path -LiteralPath $publishedExe)) { throw '未找到发布的 JiaHaoToolBox.Setup.exe' }

# 组装：WPF 安装器 + Inno 核心 + [u64 长度 LE]["JTBINNER"]
$appBytes = [System.IO.File]::ReadAllBytes($publishedExe)
$coreBytes = [System.IO.File]::ReadAllBytes($core)
$ms = New-Object System.IO.MemoryStream
$ms.Write($appBytes, 0, $appBytes.Length)
$ms.Write($coreBytes, 0, $coreBytes.Length)
$lenBytes = [BitConverter]::GetBytes([UInt64]$coreBytes.Length)
$ms.Write($lenBytes, 0, 8)
$magic = [System.Text.Encoding]::ASCII.GetBytes('JTBINNER')
$ms.Write($magic, 0, 8)
[System.IO.File]::WriteAllBytes($final, $ms.ToArray())
$ms.Dispose()
Write-Output ("Prism 安装器：{0}（{1:N2} MB）" -f $final, ((Get-Item -LiteralPath $final).Length / 1MB))
