# In-memory regression run for the pure helpers extracted during the optimization pass.
# Windows PowerShell 5.1 is enough. Unlike `dotnet run tools/OptimizationTests`, this does
# not load an unsigned DLL/EXE from disk, so it also works when Smart App Control blocks
# locally built binaries. Exit code 0 = all checks passed.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sources = @(
    (Join-Path $root 'JiaHaoToolBox\Platform\ExecutableLocator.cs'),
    (Join-Path $root 'JiaHaoToolBox\Platform\WindowsVersionInfo.cs'),
    (Join-Path $root 'JiaHaoToolBox\Platform\AdbProbeParser.cs'),
    (Join-Path $PSScriptRoot 'OptimizationTests\Program.cs')
)
Add-Type -Path $sources
$method = [OptimizationTests.Program].GetMethod('Main', [System.Reflection.BindingFlags]'NonPublic,Static')
$code = $method.Invoke($null, @())
if ($code -ne 0) { exit $code }
exit 0
