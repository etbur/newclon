@echo off
echo Building...
dotnet build "%~dp0CleaningManagmentSystem.csproj" -c Debug 2>&1
if %errorlevel% neq 0 (
    echo Build failed!
    pause
    exit /b 1
)
echo Starting app at http://localhost:5000 ...
echo (Running via dotnet DLL to bypass Application Control policy)
dotnet "%~dp0bin\Debug\net10.0\CleaningManagmentSystem.dll"
pause
