$adb = "C:\Users\mezig\AppData\Local\Android\sdk\platform-tools\adb.exe"

# Clear old logs
& $adb -s 095973739D043967 logcat -c
Write-Host "Log cleared. Opening app on phone now..."

# Launch the app
& $adb -s 095973739D043967 shell am start -n com.example.cleanapp/.MainActivity
Write-Host "App launched. Waiting 5 seconds for crash..."
Start-Sleep -Seconds 5

# Get Flutter crash output
Write-Host "=== FLUTTER/DART ERRORS ==="
& $adb -s 095973739D043967 logcat -d -s "flutter" "*:E" 2>&1 | Select-String -Pattern "Error|Exception|FATAL|crash|fail" | Select-Object -First 40

Write-Host ""
Write-Host "=== FULL FATAL ERRORS ==="
& $adb -s 095973739D043967 logcat -d "*:F" 2>&1 | Select-Object -First 30

Write-Host ""
Write-Host "=== ALL FLUTTER OUTPUT ==="
& $adb -s 095973739D043967 logcat -d -s "flutter" 2>&1 | Select-Object -First 50
