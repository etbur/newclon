$staffSess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$staffLogin = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='citystaff@addisababa.et'; Password='123456' } -WebSession $staffSess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue
$lines = $staffLogin.Content -split "`n"
for ($i = 0; $i -lt $lines.Length; $i++) {
    if ($lines[$i] -match 'alert|error|Invalid|Password|Email') {
        Write-Host "Line $i : $($lines[$i].Trim())"
    }
}
