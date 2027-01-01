# 组装 Prism 安装包：编译原生外壳（installer/main.c）+ 追加 Inno 静默核心
# 输出 out\JiaHaoToolBox-Setup-<Version>.exe（外壳 + 核心 + [8 字节长度 LE][8 字节 "JTBINNER"]）
param(
    [string]$Version = '1.9.2',
    [string]$Iscc = ''
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$instDir = Join-Path $root 'installer'
$outDir = Join-Path $root 'out'
$core = Join-Path $outDir 'JiaHaoToolBox-Core.exe'
$final = Join-Path $outDir "JiaHaoToolBox-Setup-$Version.exe"
$shell = Join-Path $instDir 'shell.exe'

if (-not (Test-Path -LiteralPath $core)) {
    if (-not $Iscc) {
        $Iscc = Join-Path $env:LOCALAPPDATA 'Temp\dsh-tools\InnoSetup6-fresh\ISCC.exe'
        if (-not (Test-Path -LiteralPath $Iscc)) { $Iscc = Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe' }
    }
    if (-not (Test-Path -LiteralPath $Iscc)) { throw '找不到 ISCC.exe，请先用 Inno Setup 编译核心' }
    & $Iscc "/DMyOutName=JiaHaoToolBox-Core" (Join-Path $root 'setup\JiaHaoToolBox.iss')
    if ($LASTEXITCODE -ne 0) { throw "ISCC failed: $LASTEXITCODE" }
}

# 找 gcc / windres：优先仓库内 w64devkit，其次 PATH
$gccDir = Join-Path $root '.tooling\w64devkit\w64devkit\bin'
$gcc = Join-Path $gccDir 'gcc.exe'
$windres = Join-Path $gccDir 'windres.exe'
if (-not (Test-Path -LiteralPath $gcc)) { $gcc = 'gcc'; $windres = 'windres' }

Copy-Item -LiteralPath (Join-Path $root 'JiaHaoToolBox\JiaHaoToolBox.ico') -Destination (Join-Path $instDir 'app.ico') -Force
Push-Location $instDir
try {
    & $windres app.rc -O coff -o app.res
    if ($LASTEXITCODE -ne 0) { throw 'windres failed' }
    & $gcc -municode -mwindows -O2 -s -o shell.exe main.c app.res -lcomctl32 -lshell32 -lole32 -luuid -lgdi32 -luser32 -ladvapi32
    if ($LASTEXITCODE -ne 0) { throw 'gcc failed' }
} finally {
    Pop-Location
}

$shellBytes = [System.IO.File]::ReadAllBytes($shell)
$coreBytes = [System.IO.File]::ReadAllBytes($core)
$ms = New-Object System.IO.MemoryStream
$ms.Write($shellBytes, 0, $shellBytes.Length)
$ms.Write($coreBytes, 0, $coreBytes.Length)
$lenBytes = [BitConverter]::GetBytes([UInt64]$coreBytes.Length)
$ms.Write($lenBytes, 0, 8)
$magic = [System.Text.Encoding]::ASCII.GetBytes('JTBINNER')
$ms.Write($magic, 0, 8)
[System.IO.File]::WriteAllBytes($final, $ms.ToArray())
$ms.Dispose()
Write-Output ("Prism installer: {0} ({1:N2} MB)" -f $final, ((Get-Item -LiteralPath $final).Length / 1MB))
