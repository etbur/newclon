# Run this as Administrator
Write-Host "Step 1: Kill all Flutter/Dart processes..." -ForegroundColor Yellow
Stop-Process -Name "dart" -Force -ErrorAction SilentlyContinue
Stop-Process -Name "flutter" -Force -ErrorAction SilentlyContinue
Stop-Process -Name "java" -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

Write-Host "Step 2: Remove locked Dart SDK cache..." -ForegroundColor Yellow
$cache = "C:\Users\mezig\flutter\bin\cache"
if (Test-Path $cache) {
    Remove-Item $cache -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "Cache removed."
} else {
    Write-Host "Cache not found, skipping."
}

Write-Host "Step 3: Switch Flutter back to stable..." -ForegroundColor Yellow
Set-Location "C:\Users\mezig\flutter"
git checkout stable 2>&1
git pull 2>&1 | Select-Object -First 3

Write-Host "Step 4: Initialize Flutter..." -ForegroundColor Yellow
Set-Location "c:\Users\mezig\Videos\last cleaning\yeka-main\cleanapp"
flutter doctor 2>&1 | Select-Object -First 10

Write-Host ""
Write-Host "Step 5: Build 32-bit APK for Infinix X6516..." -ForegroundColor Yellow
flutter build apk --release --split-per-abi 2>&1 | Select-String -Pattern "Built|Error|FAIL|success" -SimpleMatch

Write-Host ""
Write-Host "Step 6: Install on phone via USB..." -ForegroundColor Yellow
$adb = "C:\Users\mezig\AppData\Local\Android\sdk\platform-tools\adb.exe"
$apk = "c:\Users\mezig\Videos\last cleaning\yeka-main\cleanapp\android\app\build\outputs\apk\release\app-armeabi-v7a-release.apk"

if (Test-Path $apk) {
    $f = Get-Item $apk
    Write-Host "APK: app-armeabi-v7a-release.apk  $([math]::Round($f.Length/1MB,1))MB"
    & $adb -s 095973739D043967 uninstall com.example.cleanapp 2>&1 | Out-Null
    $result = & $adb -s 095973739D043967 install $apk 2>&1
    Write-Host "Install result: $result"
    
    Write-Host ""
    Write-Host "Step 7: Launch app on phone..." -ForegroundColor Yellow
    & $adb -s 095973739D043967 shell am start -n com.example.cleanapp/.MainActivity 2>&1
    
    Write-Host ""
    Write-Host "Watching for crashes (press Ctrl+C to stop)..." -ForegroundColor Cyan
    & $adb -s 095973739D043967 logcat -s "flutter,AndroidRuntime" 2>&1
} else {
    Write-Host "APK not found at: $apk" -ForegroundColor Red
    Write-Host "Build may have failed."
}
