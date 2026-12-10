$adb = "C:\Users\mezig\AppData\Local\Android\sdk\platform-tools\adb.exe"
$d = "095973739D043967"

Write-Host "=== Phone CPU Info ==="
& $adb -s $d shell getprop ro.product.cpu.abi
& $adb -s $d shell getprop ro.product.cpu.abilist
Write-Host ""
Write-Host "=== Android version ==="
& $adb -s $d shell getprop ro.build.version.release
& $adb -s $d shell getprop ro.build.version.sdk
Write-Host ""
Write-Host "=== 64-bit check ==="
& $adb -s $d shell uname -m
