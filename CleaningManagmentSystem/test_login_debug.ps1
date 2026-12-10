$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$post = Invoke-WebRequest -Uri 'http://localhost:5000/Login' -Method POST -Body @{ Email='citystaff@addisababa.et'; Password='123456' } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing
Write-Host $post.Content
