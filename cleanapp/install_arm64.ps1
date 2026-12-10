$adb = "C:\Users\mezig\AppData\Local\Android\sdk\platform-tools\adb.exe"
$d = "095973739D043967"

Write-Host "Checking all supported ABIs on phone..."
& $adb -s $d shell getprop ro.product.cpu.abilist
& $adb -s $d shell getprop ro.product.cpu.abilist32
& $adb -s $d shell getprop ro.product.cpu.abilist64

Write-Host ""
Write-Host "Checking if 64-bit libs exist on device..."
& $adb -s $d shell ls /system/lib64 2>&1 | Select-Object -First 3
& $adb -s $d shell file /system/bin/app_process64 2>&1

Write-Host ""
Write-Host "Android version details..."
& $adb -s $d shell getprop ro.build.version.release
& $adb -s $d shell getprop ro.build.version.sdk
& $adb -s $d shell getprop ro.product.model
& $adb -s $d shell getprop ro.product.board
