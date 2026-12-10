# Force kill and restart script
Write-Host "=== Force Kill and Restart ===" -ForegroundColor Cyan

# Try multiple methods to kill processes
Write-Host "`n[Step 1] Attempting to stop all blocking processes..." -ForegroundColor Yellow

# Method 1: Taskkill
Write-Host "  Using taskkill /F /IM..." -ForegroundColor Gray
taskkill /F /IM dotnet.exe 2>$null
taskkill /F /IM "CleaningManagmentSystem.exe" 2>$null

# Method 2: PowerShell Stop-Process
Write-Host "  Using Stop-Process cmdlet..." -ForegroundColor Gray
Get-Process -Name "dotnet" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Get-Process | Where-Object { $_.Path -like "*CleaningManagmentSystem*" } | Stop-Process -Force -ErrorAction SilentlyContinue

# Method 3: Find and kill by port 5000
Write-Host "  Checking for port 5000 listeners..." -ForegroundColor Gray
$netstat = netstat -ano | Select-String ":5000"
if ($netstat) {
    $netstat | ForEach-Object {
        if ($_ -match "LISTENING\s+(\d+)") {
            $pid = $matches[1]
            Write-Host "    Found process on port 5000: PID $pid" -ForegroundColor Gray
            Stop-Process -Id $pid -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Host "`n[Step 2] Waiting 3 seconds..." -ForegroundColor Yellow
Start-Sleep -Seconds 3

Write-Host "`n[Step 3] Building application..." -ForegroundColor Yellow
dotnet build --no-restore

if ($LASTEXITCODE -ne 0) {
    Write-Host "`n⚠️  Build failed. The file may still be locked." -ForegroundColor Red
    Write-Host "Please do manually:" -ForegroundColor Yellow
    Write-Host "  1. Press Ctrl+Shift+Esc to open Task Manager" -ForegroundColor White
    Write-Host "  2. Go to Details tab" -ForegroundColor White
    Write-Host "  3. Find dotnet.exe or any process using the DLL" -ForegroundColor White
    Write-Host "  4. Right-click → End Task" -ForegroundColor White
    Write-Host "  5. Run: dotnet build && dotnet run" -ForegroundColor White
    Read-Host "`nPress Enter to exit"
    exit 1
}

Write-Host "`n[Step 4] Starting application..." -ForegroundColor Green
Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "  Open: http://localhost:5000/Dashboard/HR/Documents" -ForegroundColor Green
Write-Host "========================================`n" -ForegroundColor Cyan

dotnet run