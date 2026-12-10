$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "DevAdmin Login Status:" $login.StatusCode

# 2. Toggle active status for User 468
$toggle = Invoke-WebRequest -Uri 'http://localhost:5000/admin/users/toggle' -Method POST -Body @{ UserId = 468 } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "Toggle User 468 Status:" $toggle.StatusCode

# 3. Test Login as City Staff
$staffSess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$staffLogin = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='citystaff@addisababa.et'; Password='123456' } -WebSession $staffSess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "City Staff Login Status:" $staffLogin.StatusCode "Redirect:" $staffLogin.Headers['Location']
