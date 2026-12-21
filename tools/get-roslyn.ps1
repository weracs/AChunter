# Roslyn derleyicisini indirir (repo'da ikili dosya tutmamak icin).
# Kullanim: powershell -ExecutionPolicy Bypass -File tools\get-roslyn.ps1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$target = Join-Path $root 'tools\roslyn'
if (Test-Path (Join-Path $target 'csc.exe')) {
    Write-Host 'Roslyn zaten kurulu.'
    exit 0
}

$version = '4.12.0'
$url = "https://www.nuget.org/api/v2/package/Microsoft.Net.Compilers.Toolset/$version"
$nupkg = Join-Path $env:TEMP "roslyn-$version.nupkg"
$zip = Join-Path $env:TEMP "roslyn-$version.zip"
$extract = Join-Path $env:TEMP "roslyn-extract-$version"

Write-Host "Indiriliyor: $url"
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest -Uri $url -OutFile $nupkg -UseBasicParsing
Copy-Item $nupkg $zip -Force
if (Test-Path $extract) { Remove-Item $extract -Recurse -Force }
Expand-Archive -Path $zip -DestinationPath $extract -Force

New-Item -ItemType Directory -Path $target -Force | Out-Null
Copy-Item (Join-Path $extract 'tasks\net472\*') $target -Recurse -Force

Remove-Item $nupkg, $zip -Force -ErrorAction SilentlyContinue
Write-Host 'Roslyn hazir: tools\roslyn\csc.exe'
