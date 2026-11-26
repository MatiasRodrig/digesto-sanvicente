param(
    [ValidateSet("LocalIndex", "MariaDb")]
    [string]$Mode = "LocalIndex",
    [int]$ApiPort = 5050,
    [int]$WebPort = 5173,
    [string]$DbHost = "localhost",
    [int]$DbPort = 3306,
    [string]$DbName = "digesto_san_vicente",
    [string]$DbUser = "root",
    [string]$DbPassword = "admin",
    [switch]$NoBrowser
)

$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ApiProject = Join-Path $RootDir "backend\DigestoSanVicente.Api\DigestoSanVicente.Api.csproj"
$FrontendDir = Join-Path $RootDir "frontend"

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "  Digesto Juridico HCD San Vicente - Inicio Rapido Local" -ForegroundColor Cyan
Write-Host "  Modo de almacenamiento: $Mode" -ForegroundColor Gray
if ($Mode -eq "MariaDb") {
    Write-Host "  Base de datos: $DbUser@$DbHost`:$DbPort/$DbName" -ForegroundColor Gray
}
Write-Host "============================================================" -ForegroundColor Cyan

foreach ($cmd in @("dotnet", "npm")) {
    if (-not (Get-Command $cmd -ErrorAction SilentlyContinue)) {
        Write-Error "No se encontro '$cmd' en el PATH del sistema."
        exit 1
    }
}

if (-not (Test-Path (Join-Path $FrontendDir "node_modules"))) {
    Write-Host "[1/3] Instalando dependencias del frontend (npm install)..." -ForegroundColor Yellow
    Push-Location $FrontendDir
    try {
        npm install
        if ($LASTEXITCODE -ne 0) { throw "Fallo npm install." }
    }
    finally {
        Pop-Location
    }
}

Write-Host "[2/3] Compilando API .NET..." -ForegroundColor Yellow
dotnet build $ApiProject --nologo -v q
if ($LASTEXITCODE -ne 0) {
    Write-Error "Error al compilar la API .NET."
    exit 1
}

$apiProc = $null
$webProc = $null

function Stop-ProcessTree([System.Diagnostics.Process]$proc) {
    if ($null -ne $proc -and -not $proc.HasExited) {
        & taskkill /PID $proc.Id /T /F 2>$null | Out-Null
    }
}

try {
    Write-Host "[3/3] Iniciando Backend (:$ApiPort) y Frontend (:$WebPort)..." -ForegroundColor Yellow

    $apiArgs = "run --no-build --project `"$ApiProject`" -- --Storage:Mode=$Mode --urls http://localhost:$ApiPort"
    if ($Mode -eq "MariaDb") {
        $connStr = "Server=$DbHost;Port=$DbPort;Database=$DbName;User=$DbUser;Password=$DbPassword;AllowUserVariables=True;AllowPublicKeyRetrieval=True;CharSet=utf8mb4;"
        $apiArgs += " --ConnectionStrings:MariaDb=`"$connStr`""
    }
    $apiProc = Start-Process -FilePath "dotnet" -ArgumentList $apiArgs -WorkingDirectory $RootDir -NoNewWindow -PassThru

    $webArgs = "/c npm run dev -- --port $WebPort"
    $webProc = Start-Process -FilePath "cmd.exe" -ArgumentList $webArgs -WorkingDirectory $FrontendDir -NoNewWindow -PassThru

    $apiUrl = "http://localhost:$ApiPort/api/health"
    $webUrl = "http://localhost:$WebPort"
    $apiReady = $false
    $webReady = $false

    $timeoutSeconds = if ($Mode -eq "MariaDb") { 90 } else { 35 }
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline -and (-not $apiReady -or -not $webReady)) {
        if ($apiProc.HasExited) {
            throw "La API .NET se cerro inesperadamente (codigo $($apiProc.ExitCode))."
        }
        if ($webProc.HasExited) {
            throw "El servidor Vite se cerro inesperadamente (codigo $($webProc.ExitCode))."
        }

        if (-not $apiReady) {
            try {
                $resp = Invoke-WebRequest -Uri $apiUrl -UseBasicParsing -TimeoutSec 2
                if ($resp.StatusCode -eq 200) { $apiReady = $true }
            }
            catch { }
        }

        if (-not $webReady) {
            try {
                $resp = Invoke-WebRequest -Uri $webUrl -UseBasicParsing -TimeoutSec 2
                if ($resp.StatusCode -eq 200) { $webReady = $true }
            }
            catch { }
        }

        if (-not $apiReady -or -not $webReady) {
            Start-Sleep -Milliseconds 500
        }
    }

    Write-Host ""
    Write-Host "============================================================" -ForegroundColor Green
    Write-Host "  Servicios listos para pruebas:" -ForegroundColor Green
    Write-Host "  Frontend : $webUrl" -ForegroundColor White
    Write-Host "  API      : $apiUrl" -ForegroundColor White
    Write-Host "  Modo     : $Mode" -ForegroundColor White
    Write-Host "  Presiona Ctrl+C para detener ambos servicios." -ForegroundColor Yellow
    Write-Host "============================================================" -ForegroundColor Green

    if (-not $NoBrowser -and $webReady) {
        Start-Process $webUrl | Out-Null
    }

    while (-not $apiProc.HasExited -and -not $webProc.HasExited) {
        Start-Sleep -Milliseconds 500
    }
}
finally {
    Write-Host ""
    Write-Host "Deteniendo Backend y Frontend..." -ForegroundColor Yellow
    Stop-ProcessTree $webProc
    Stop-ProcessTree $apiProc
    Write-Host "Servicios detenidos." -ForegroundColor Gray
}
