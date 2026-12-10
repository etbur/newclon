$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
# 1. Login as DevAdmin
$login = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='devadmin'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue

# 2. Search for citystaff
$res = Invoke-WebRequest -Uri 'http://localhost:5000/Dashboard/SuperAdmin/Users?searchQuery=citystaff' -WebSession $sess -UseBasicParsing
$lines = $res.Content -split "`n"
$inTable = $false
foreach ($l in $lines) {
    if ($l -match '<tbody>') { $inTable = $true }
    if ($l -match '</tbody>') { $inTable = $false }
    if ($inTable) {
        Write-Host $l.Trim()
    }
}
