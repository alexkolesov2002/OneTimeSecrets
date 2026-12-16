# Запуск всего стека (SQL Server + API) и открытие Swagger UI в браузере.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host 'Поднимаю контейнеры (SQL Server + API)...' -ForegroundColor Cyan
docker compose up --build -d
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Не удалось запустить контейнеры. Проверьте, что Docker Desktop запущен.' -ForegroundColor Red
    exit 1
}

Write-Host 'Ожидаю готовности API...' -ForegroundColor Cyan
$url = 'http://localhost:5080/health/ready'
$ready = $false
for ($i = 0; $i -lt 90; $i++) {
    try {
        $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 2
        if ($response.StatusCode -eq 200) { $ready = $true; break }
    } catch {
        Start-Sleep -Seconds 2
    }
}

if (-not $ready) {
    Write-Host 'API не ответил за отведённое время. Логи: docker compose logs api' -ForegroundColor Red
    exit 1
}

Write-Host ''
Write-Host 'Готово!' -ForegroundColor Green
Write-Host 'Swagger UI: http://localhost:5080/swagger'
Write-Host 'Health:     http://localhost:5080/health/live'
Write-Host 'Остановка:  docker compose down    (с удалением данных: docker compose down -v)'
Start-Process 'http://localhost:5080/swagger'
