<#
.SYNOPSIS
    Starts the PMS-2027 API and, unless told otherwise, the Vite dev server.

.DESCRIPTION
    One command to bring the whole project up on this machine. It clears an orphaned PMS.Api.exe left
    by an earlier run (which otherwise fails the build with MSB3027), starts the API with seeding on,
    waits for /health/live, then starts the frontend pointed at the same port.

    Ctrl+C stops both. Closing the window leaves nothing running.

.PARAMETER Port
    API port. Default 5278, matching launchSettings.json and the Vite proxy default.

.PARAMETER WebPort
    Vite port. Default 5173.

.PARAMETER NoWeb
    Start the API only. Use when Node is unavailable or you only need the API and Scalar.

.PARAMETER NoSeed
    Skip seeding. Seeding is idempotent, so leaving it on is safe.

.PARAMETER NoBuild
    Skip the build step and run the existing binaries.

.EXAMPLE
    .\scripts\run.ps1

.EXAMPLE
    .\scripts\run.ps1 -Port 5300 -NoWeb
#>
[CmdletBinding()]
param(
    [int]$Port = 5278,
    [int]$WebPort = 5173,
    [switch]$NoWeb,
    [switch]$NoSeed,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$apiProject = Join-Path $repoRoot 'src/PMS.Api'
$webRoot = Join-Path $repoRoot 'web'
$nodeRoot = 'C:\Program Files\nodejs'

$apiProcess = $null
$webProcess = $null

function Write-Step {
    param([string]$Message)
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Write-Ok {
    param([string]$Message)
    Write-Host "    $Message" -ForegroundColor DarkGray
}

function Test-HttpOk {
    param([string]$Url)

    try {
        $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 2
        return $response.StatusCode -eq 200
    }
    catch {
        return $false
    }
}

function Wait-ForHttp {
    param(
        [string]$Url,
        [int]$TimeoutSeconds = 60,
        [string]$Label
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)

    while ((Get-Date) -lt $deadline) {
        if (Test-HttpOk -Url $Url) {
            return $true
        }

        Start-Sleep -Milliseconds 500
    }

    Write-Host "    $Label did not answer at $Url within $TimeoutSeconds seconds." -ForegroundColor Red
    return $false
}

function Stop-Tree {
    param([System.Diagnostics.Process]$Process)

    if ($null -eq $Process) {
        return
    }

    try {
        if (-not $Process.HasExited) {
            # /T kills the child tree: dotnet run spawns PMS.Api.exe, npm spawns node.
            & taskkill.exe /T /F /PID $Process.Id 2>&1 | Out-Null
        }
    }
    catch {
        Write-Verbose "Process $($Process.Id) already gone."
    }
}

function Clear-OrphanedApi {
    $orphans = Get-Process -Name 'PMS.Api' -ErrorAction SilentlyContinue

    if ($null -eq $orphans) {
        return
    }

    foreach ($orphan in $orphans) {
        Write-Ok "Stopping orphaned PMS.Api.exe (pid $($orphan.Id))"
        & taskkill.exe /T /F /PID $orphan.Id 2>&1 | Out-Null
    }

    Start-Sleep -Milliseconds 500
}

try {
    Write-Step "Repository $repoRoot"

    if (-not (Test-Path -LiteralPath $apiProject)) {
        throw "API project not found at $apiProject"
    }

    Clear-OrphanedApi

    if (-not $NoBuild) {
        Write-Step 'Building PMS.sln'
        # Build from the repository root: global.json is resolved from the working directory, so
        # building from elsewhere silently picks a different SDK and its analyzers.
        Push-Location $repoRoot

        try {
            & dotnet build 'PMS.sln' --nologo -v q

            if ($LASTEXITCODE -ne 0) {
                throw "dotnet build failed with exit code $LASTEXITCODE"
            }
        }
        finally {
            Pop-Location
        }

        Write-Ok 'Build succeeded'
    }

    $seedArgument = if ($NoSeed) { '--Seed:Enabled=false' } else { '--Seed:Enabled=true' }
    $apiArguments = @(
        'run',
        '--project', $apiProject,
        '--no-build',
        '--urls', "http://localhost:$Port",
        $seedArgument
    )

    Write-Step "Starting API on http://localhost:$Port"
    $apiProcess = Start-Process -FilePath 'dotnet' `
        -ArgumentList $apiArguments `
        -WorkingDirectory $repoRoot `
        -PassThru `
        -NoNewWindow

    if (-not (Wait-ForHttp -Url "http://localhost:$Port/health/live" -Label 'API')) {
        throw 'The API did not become live.'
    }

    Write-Ok "Live: http://localhost:$Port/health/live"
    Write-Ok "Scalar: http://localhost:$Port/scalar/v1"
    Write-Ok "Forms:  http://localhost:$Port/forms"

    if ($NoWeb) {
        Write-Step 'API only (-NoWeb). Press Ctrl+C to stop.'
        Wait-Process -Id $apiProcess.Id
        return
    }

    if (-not (Test-Path -LiteralPath (Join-Path $webRoot 'package.json'))) {
        throw "Frontend not found at $webRoot"
    }

    $nodeExe = Join-Path $nodeRoot 'node.exe'
    $npmCli = Join-Path $nodeRoot 'node_modules/npm/bin/npm-cli.js'

    if (-not (Test-Path -LiteralPath $nodeExe) -or -not (Test-Path -LiteralPath $npmCli)) {
        throw "npm not found under $nodeRoot. Install Node.js 22+ or set `$nodeRoot in this script."
    }

    Write-Ok "npm via $nodeExe"

    # Vite is launched through a .cmd shim that calls `node` by name, so node must be on PATH too.
    $env:PATH = "$nodeRoot;$env:PATH"

    if (-not (Test-Path -LiteralPath (Join-Path $webRoot 'node_modules'))) {
        Write-Step 'Installing frontend dependencies'
        Push-Location $webRoot

        try {
            & $nodeExe $npmCli install

            if ($LASTEXITCODE -ne 0) {
                throw "npm install failed with exit code $LASTEXITCODE"
            }
        }
        finally {
            Pop-Location
        }
    }

    Write-Step "Starting Vite on http://localhost:$WebPort"
    $env:VITE_API_PROXY_TARGET = "http://localhost:$Port"

    $webProcess = Start-Process -FilePath $nodeExe `
        -ArgumentList @("`"$npmCli`"", 'run', 'dev', '--', '--port', "$WebPort", '--strictPort') `
        -WorkingDirectory $webRoot `
        -PassThru `
        -NoNewWindow

    if (-not (Wait-ForHttp -Url "http://localhost:$WebPort/" -Label 'Vite')) {
        throw 'Vite did not become ready.'
    }

    Write-Ok "Frontend: http://localhost:$WebPort"
    Write-Ok "Proxy:    /api and /health -> http://localhost:$Port"

    Write-Host ''
    Write-Host 'Both services are running. Press Ctrl+C to stop.' -ForegroundColor Green
    Write-Host ''

    Wait-Process -Id $apiProcess.Id, $webProcess.Id
}
catch {
    Write-Host ''
    Write-Host "FAILED: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
finally {
    Write-Step 'Stopping services'
    Stop-Tree -Process $webProcess
    Stop-Tree -Process $apiProcess
    Clear-OrphanedApi
    Write-Ok 'Stopped'
}
