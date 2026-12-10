$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue

# 2. Get Users page
$usersPage = Invoke-WebRequest -Uri 'http://localhost:5000/Dashboard/SuperAdmin/Users' -WebSession $sess -UseBasicParsing
$lines = $usersPage.Content -split "`n"
for ($i=0; $i -lt $lines.Length; $i++) {
    if ($lines[$i] -match '<tr>|<td|UserId') {
        if ($lines[$i] -match 'addisababa|citystaff|cityadmin|cityhr') {
            Write-Host "Line $i : $($lines[$i].Trim())"
        }
    }
}
