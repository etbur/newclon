$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue

# 2. Get Users page
$usersPage = Invoke-WebRequest -Uri 'http://localhost:5000/Dashboard/SuperAdmin/Users' -WebSession $sess -UseBasicParsing
$lines = $usersPage.Content -split "`n"
foreach ($line in $lines) {
    if ($line -match 'citystaff|City Staff|468') {
        Write-Host $line.Trim()
    }
}
