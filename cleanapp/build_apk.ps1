Write-Host "Step 1: Clean..."
flutter clean

Write-Host "Step 2: Get dependencies..."
flutter pub get

Write-Host "Step 3: Building release APK..."
flutter build apk --release

$apk = "c:\Users\mezig\Videos\last cleaning\yeka-main\cleanapp\android\app\build\outputs\flutter-apk\app-release.apk"
$dst = "c:\Users\mezig\Desktop\YekaCleanApp.apk"

if (Test-Path $apk) {
    Copy-Item $apk $dst -Force
    $f = Get-Item $dst
    Write-Host ""
    Write-Host "======================================"
    Write-Host "APK READY ON YOUR DESKTOP:"
    Write-Host $dst
    Write-Host "Size: $([math]::Round($f.Length/1MB,1)) MB"
    Write-Host "Built: $($f.LastWriteTime)"
    Write-Host "======================================"
} else {
    Write-Host "APK not found at expected path."
    Write-Host "Check: $apk"
}
