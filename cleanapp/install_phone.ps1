$adb = "C:\Users\mezig\AppData\Local\Android\sdk\platform-tools\adb.exe"
$apk = "c:\Users\mezig\Videos\last cleaning\yeka-main\cleanapp\android\app\build\outputs\flutter-apk\app-release.apk"

Write-Host "Checking phone connection..."
& $adb devices

Write-Host ""
Write-Host "Installing APK to phone..."
& $adb -s 095973739D043967 install -r $apk

Write-Host ""
Write-Host "Done. Check your phone screen."
