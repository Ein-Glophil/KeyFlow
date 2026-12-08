$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$out = Join-Path $root "KeyFlow.exe"
$manifest = Join-Path $root "app.manifest"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fx "WPF"

$refs = @(
    (Join-Path $fx "System.dll"),
    (Join-Path $fx "System.Core.dll"),
    (Join-Path $fx "System.Xaml.dll"),
    (Join-Path $fx "System.Drawing.dll"),
    (Join-Path $fx "System.Windows.Forms.dll"),
    (Join-Path $wpf "WindowsBase.dll"),
    (Join-Path $wpf "PresentationCore.dll"),
    (Join-Path $wpf "PresentationFramework.dll")
)

foreach ($r in $refs) {
    if (-not (Test-Path $r)) { throw "missing assembly: $r" }
}

$files = Get-ChildItem (Join-Path $src "*.cs") | ForEach-Object { $_.FullName }

$args = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/codepage:65001",
    "/out:$out",
    "/win32manifest:$manifest"
)
foreach ($r in $refs) { $args += "/r:$r" }
$args += $files

& $csc $args
if ($LASTEXITCODE -ne 0) { throw "compile failed with exit code $LASTEXITCODE" }

$fi = Get-Item $out
Write-Host ("OK  " + $fi.FullName + "  " + $fi.Length + " bytes")
