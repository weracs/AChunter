# ACHunter derleme betigi (PowerShell 5.1)
param(
    [switch]$Debug
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $root 'tools\roslyn\csc.exe'
if (-not (Test-Path $csc)) {
    throw "Derleyici bulunamadi: $csc"
}

# Referans derlemeleri (varsa hedefleme paketi, yoksa calisma zamani derlemeleri)
$refDir = 'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
if (-not (Test-Path $refDir)) { $refDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319' }

$out = Join-Path $root 'build'
New-Item -ItemType Directory -Path $out -Force | Out-Null

$common = @(
    '/nologo',
    '/langversion:7.3',
    '/platform:anycpu',
    '/warn:4',
    '/utf8output',
    '/codepage:65001'
)
if (-not $Debug) {
    $common += '/optimize+'
} else {
    $common += @('/debug+', '/define:DEBUG')
}

function Ref([string]$name) { return '/r:' + (Join-Path $refDir $name) }

# --- Core kutuphanesi ---
$coreSources = Get-ChildItem (Join-Path $root 'src\Core') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
$coreArgs = $common + @('/target:library', ('/out:' + (Join-Path $out 'Achunter.Core.dll'))) +
    @((Ref 'System.dll'), (Ref 'System.Core.dll'), (Ref 'System.Web.Extensions.dll'), (Ref 'System.Security.dll')) + $coreSources
& $csc @coreArgs
if ($LASTEXITCODE -ne 0) { throw 'Core derlenemedi' }

$coreDll = Join-Path $out 'Achunter.Core.dll'

# --- CLI ---
$cliSources = Get-ChildItem (Join-Path $root 'src\Cli') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
$cliArgs = $common + @('/target:exe', ('/out:' + (Join-Path $out 'achunter-cli.exe'))) +
    @((Ref 'System.dll'), (Ref 'System.Core.dll'), ('/r:' + $coreDll)) + $cliSources
& $csc @cliArgs
if ($LASTEXITCODE -ne 0) { throw 'CLI derlenemedi' }

# --- GUI ---
$guiSources = Get-ChildItem (Join-Path $root 'src\Gui') -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
$guiArgs = $common + @('/target:winexe', ('/out:' + (Join-Path $out 'ACHunter.exe')), ('/win32icon:' + (Join-Path $root 'assets\icon.ico')), ('/win32manifest:' + (Join-Path $root 'src\Gui\app.manifest')), '/define:CUSTOM_CHROME') +
    @((Ref 'System.dll'), (Ref 'System.Core.dll'), (Ref 'System.Drawing.dll'), (Ref 'System.Windows.Forms.dll'), ('/r:' + $coreDll)) + $guiSources
& $csc @guiArgs
if ($LASTEXITCODE -ne 0) { throw 'GUI derlenemedi' }

Write-Host ''
Write-Host 'Derleme tamamlandi:' -ForegroundColor Green
Get-ChildItem $out | Select-Object Name, Length | Format-Table -AutoSize
