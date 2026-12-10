# Kill all dotnet processes running the app
Write-Host "Stopping all dotnet.exe processes..." -ForegroundColor Yellow

Get-Process dotnet -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "Killing process $($_.Id)..." -ForegroundColor Red
    try {
        Stop-Process -Id $_.Id -Force -ErrorAction Stop
        Write-Host "  ✓ Stopped process $($_.Id)" -ForegroundColor Green
    }
    catch {
        Write-Host "  ✗ Failed to stop $($_.Id): $($_.Exception.Message)" -ForegroundColor Red
        Write-Host "  → Try closing the terminal window manually or use Task Manager" -ForegroundColor Cyan
    }
}

Start-Sleep -Seconds 2

Write-Host ""
Write-Host "Building application..." -ForegroundColor Yellow
dotnet build

if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "✓ Build successful! Starting application..." -ForegroundColor Green
    Write-Host ""
    Write-Host "Navigate to: http://localhost:5000/Dashboard/HR/Documents" -ForegroundColor Cyan
    Write-Host ""
    dotnet run
}
else {
    Write-Host ""
    Write-Host "✗ Build failed. Check errors above." -ForegroundColor Red
}
