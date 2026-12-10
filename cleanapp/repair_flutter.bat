@echo off
echo ============================================
echo FLUTTER REPAIR SCRIPT - Run as Administrator
echo ============================================

echo.
echo Step 1: Killing all dart/flutter processes...
taskkill /F /IM dart.exe /T 2>nul
taskkill /F /IM java.exe /T 2>nul
taskkill /F /IM flutter_tools.snapshot /T 2>nul
timeout /t 3 /nobreak >nul

echo Step 2: Taking ownership of locked Dart SDK...
takeown /F "C:\Users\mezig\flutter\bin\cache" /R /D Y >nul 2>&1
icacls "C:\Users\mezig\flutter\bin\cache" /grant "%USERNAME%":F /T >nul 2>&1

echo Step 3: Deleting locked Dart SDK...
rd /s /q "C:\Users\mezig\flutter\bin\cache\dart-sdk" 2>nul
if exist "C:\Users\mezig\flutter\bin\cache\dart-sdk" (
    echo FAILED - Try restarting Windows and running this again
) else (
    echo Dart SDK deleted successfully
)

echo Step 4: Switching Flutter to stable...
cd /d "C:\Users\mezig\flutter"
git checkout stable 2>&1

echo Step 5: Re-downloading Dart SDK...
flutter doctor 2>&1

echo.
echo ============================================
echo DONE. Now run: flutter run
echo ============================================
pause
