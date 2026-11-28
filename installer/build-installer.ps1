<#
.SYNOPSIS
    Publica GestionWifiC (win-x64 autocontenido) y compila el instalador .exe con Inno Setup 6.
.PARAMETER Version
    Versión opcional para sobrescribir la definida en GestionWifiC.csproj.
.PARAMETER SkipPublish
    Omite dotnet publish si los archivos ya fueron publicados en installer\publish\win-x64.
#>
[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$csprojPath = Join-Path $repoRoot 'GestionWifiC\GestionWifiC.csproj'
$publishDir = Join-Path $PSScriptRoot 'publish\win-x64'
$issPath = Join-Path $PSScriptRoot 'GestionWifiC.iss'

if (-not (Test-Path $csprojPath)) {
    throw "No se encontró el proyecto en: $csprojPath"
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$csprojXml = Get-Content -Path $csprojPath
    $Version = ($csprojXml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1)
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = '1.0.0'
    }
}

Write-Host "==> Compilando instalador de GestionWifiC v$Version" -ForegroundColor Cyan

if (-not $SkipPublish) {
    if (Test-Path $publishDir) {
        Remove-Item -Path $publishDir -Recurse -Force
    }

    Write-Host "==> Publicando aplicación autocontenida (win-x64)..." -ForegroundColor Cyan
    & dotnet publish $csprojPath `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:Version=$Version `
        -p:PublishReadyToRun=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $publishDir

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish falló con código de salida $LASTEXITCODE"
    }
}

function Find-Iscc {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) { return $candidate }
    }
    return $null
}

$iscc = Find-Iscc
if (-not $iscc) {
    throw "No se encontró Inno Setup 6 (ISCC.exe). Instálalo con: winget install JRSoftware.InnoSetup"
}

Write-Host "==> Generando instalador con Inno Setup ($iscc)..." -ForegroundColor Cyan
& $iscc "/DMyAppVersion=$Version" $issPath

if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe falló con código de salida $LASTEXITCODE"
}

$outputExe = Join-Path $PSScriptRoot "output\GestionWifiC-Setup-$Version.exe"
if (Test-Path $outputExe) {
    $sizeMb = [math]::Round((Get-Item $outputExe).Length / 1MB, 2)
    Write-Host "==> Instalador creado correctamente: $outputExe ($sizeMb MB)" -ForegroundColor Green
}
