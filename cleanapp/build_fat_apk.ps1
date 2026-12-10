$adb = "C:\Users\mezig\AppData\Local\Android\sdk\platform-tools\adb.exe"
$cleanapp = "c:\Users\mezig\Videos\last cleaning\yeka-main\cleanapp"

Write-Host "Building fat APK (arm32 + arm64)..."
Set-Location $cleanapp
flutter build apk --release --split-per-abi 2>&1

# After split-per-abi, check what was built
Write-Host ""
Write-Host "=== Built APKs ==="
Get-ChildItem "$cleanapp\android\app\build\outputs\apk\release\*.apk" -ErrorAction SilentlyContinue |
    ForEach-Object { Write-Host "$($_.Name)  $([math]::Round($_.Length/1MB,1))MB  $($_.LastWriteTime)" }

# The armeabi-v7a APK is for 32-bit phones like Infinix X6516
$apk32 = "$cleanapp\android\app\build\outputs\apk\release\app-armeabi-v7a-release.apk"
$apk64 = "$cleanapp\android\app\build\outputs\apk\release\app-arm64-v8a-release.apk"

# Try 32-bit first, then 64-bit
$apkToInstall = if (Test-Path $apk32) { $apk32 } elseif (Test-Path $apk64) { $apk64 } else { $null }

if ($apkToInstall) {
    Write-Host ""
    Write-Host "Installing: $(Split-Path $apkToInstall -Leaf)"
    & $adb -s 095973739D043967 install -r $apkToInstall
    Write-Host ""
    Write-Host "Done. Open the app on your phone."
} else {
    Write-Host "No APK found. Build may have failed."
}
