$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "DevAdmin Login Status:" $login.StatusCode

# 2. Update user 468
$form = @{
    UserId = 468
    Name = "City Staff Officer"
    Email = "citystaff@addisababa.et"
    Role = "citystaff"
    Password = "123456"
    IsActive = "true"
}

$update = Invoke-WebRequest -Uri 'http://localhost:5000/admin/users/update' -Method POST -Body $form -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "Update User 468 Status:" $update.StatusCode "Location:" $update.Headers.Location

# 3. Test Login as City Staff
$staffSess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$staffLogin = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='citystaff@addisababa.et'; Password='123456' } -WebSession $staffSess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
Write-Host "City Staff Login Status:" $staffLogin.StatusCode "Redirect:" $staffLogin.Headers.Location
