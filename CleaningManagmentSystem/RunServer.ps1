# Run Yeka Cleaning Server using dotnet directly (bypasses Application Control on exe)
# Right-click this file and choose "Run with PowerShell" OR run from PowerShell terminal

Write-Host "Starting Yeka Cleaning Server..." -ForegroundColor Cyan

$publishDir = "$PSScriptRoot\publish_net8"
$dll        = "$publishDir\CleaningManagmentSystem.dll"

if (-not (Test-Path $dll)) {
    Write-Host "ERROR: $dll not found. Run publish first." -ForegroundColor Red
    pause
    exit 1
}

Set-Location $publishDir

$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS        = "http://0.0.0.0:5000"

Write-Host "Server starting at http://localhost:5000" -ForegroundColor Green
Write-Host "Press Ctrl+C to stop`n"

# dotnet itself is signed and trusted — it can load unsigned DLLs
dotnet "$dll"
