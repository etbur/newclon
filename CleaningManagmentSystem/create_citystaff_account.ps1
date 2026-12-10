$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing
Write-Host "DevAdmin Login -> Status:" $login.StatusCode

# 2. Create City Staff User
$create = Invoke-WebRequest -Uri 'http://localhost:5000/admin/users/create' -Method POST -Body @{
    Name = "City Staff Officer"
    Email = "citystaff@addisababa.et"
    Password = "123456"
    Role = "citystaff"
    IsActive = "true"
} -WebSession $sess -MaximumRedirection 0 -UseBasicParsing
Write-Host "Create City Staff -> Status:" $create.StatusCode "Redirect:" $create.Headers.Location

# 3. Test Login as City Staff
$staffSess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$staffLogin = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='citystaff@addisababa.et'; Password='123456' } -WebSession $staffSess -MaximumRedirection 0 -UseBasicParsing
Write-Host "City Staff Login -> Status:" $staffLogin.StatusCode "Redirect:" $staffLogin.Headers.Location
