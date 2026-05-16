[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [string]$ProjectPath = ".\src\User.SimHubTasmotaPlugin\User.SimHubTasmotaPlugin.csproj"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$resolvedProjectPath = Join-Path $repoRoot $ProjectPath

$msBuildCandidates = @(
    "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe",
    "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe"
)

$msBuild = $msBuildCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $msBuild) {
    throw "MSBuild.exe was not found. Install Visual Studio with MSBuild support or update redeploy.ps1 with your MSBuild path."
}

if (-not (Test-Path -LiteralPath $resolvedProjectPath)) {
    throw "Project file not found: $resolvedProjectPath"
}

if (-not $env:SIMHUB_INSTALL_PATH) {
    throw "SIMHUB_INSTALL_PATH is not set. Expected something like C:\Program Files (x86)\SimHub\"
}

Write-Host "Building and deploying SimHub plugin..." -ForegroundColor Cyan
Write-Host "Configuration: $Configuration"
Write-Host "MSBuild: $msBuild"
Write-Host "Project: $resolvedProjectPath"
Write-Host "SimHub: $env:SIMHUB_INSTALL_PATH"

& $msBuild $resolvedProjectPath `
    /t:Restore,Build `
    /p:Configuration=$Configuration `
    /p:DeployToSimHub=true `
    /nologo `
    /v:minimal

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Deploy complete. Restart SimHub to load the updated plugin." -ForegroundColor Green
