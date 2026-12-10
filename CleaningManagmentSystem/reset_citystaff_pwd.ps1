$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "DevAdmin Login Status:" $login.StatusCode

# 2. Reset City Staff (User ID 471) Password to 123456
$reset = Invoke-WebRequest -Uri 'http://localhost:5000/admin/users/reset-password' -Method POST -Body @{ UserId = 471; Password = "123456" } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "Reset Status:" $reset.StatusCode "Location:" $reset.Headers['Location']

# 3. Test Login as City Staff
$staffSess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$staffLogin = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='citystaff@addisababa.et'; Password='123456' } -WebSession $staffSess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "City Staff Login Status:" $staffLogin.StatusCode "Redirect:" $staffLogin.Headers['Location']
