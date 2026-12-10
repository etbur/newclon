@echo off
echo ========================================
echo  Kill and Restart HR System
echo ========================================
echo.

echo [1/3] Stopping all dotnet processes...
taskkill /F /IM dotnet.exe 2>nul
if %errorlevel%==0 (
    echo   SUCCESS: Stopped all dotnet.exe processes
) else (
    echo   FAILED: Could not stop processes (try Task Manager)
)
echo.

timeout /t 3 /nobreak >nul

echo [2/3] Building application...
dotnet build
echo.

if %errorlevel%==0 (
    echo [3/3] Starting application...
    echo.
    echo ========================================
    echo  Open: http://localhost:5000/Dashboard/HR/Documents
    echo ========================================
    echo.
    dotnet run
) else (
    echo BUILD FAILED - Check errors above
    pause
)
