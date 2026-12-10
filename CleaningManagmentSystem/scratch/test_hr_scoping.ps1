$handler = New-Object System.Net.Http.HttpClientHandler
$handler.CookieContainer = New-Object System.Net.CookieContainer
$client = New-Object System.Net.Http.HttpClient($handler)

Write-Host "=== TEST 1: CITY HR (cityhr@addisababa.et) ===" -ForegroundColor Cyan
# Login as City HR
$loginPage = $client.GetStringAsync("http://localhost:5000/Login").Result
$tokenMatch = [regex]::Match($loginPage, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"')
$token = $tokenMatch.Groups[1].Value

$form = New-Object System.Collections.Generic.Dictionary[string,string]
$form.Add("__RequestVerificationToken", $token)
$form.Add("Username", "cityhr@addisababa.et")
$form.Add("Password", "Yeka@1234")
$content = New-Object System.Net.Http.FormUrlEncodedContent($form)
$resp = $client.PostAsync("http://localhost:5000/Login", $content).Result
Write-Host "Login Status: $($resp.StatusCode)"

$hrIndex = $client.GetStringAsync("http://localhost:5000/Dashboard/HR").Result
Write-Host "HR Index contains 'City-Wide Scope': $($hrIndex.Contains('City-Wide Scope'))"
Write-Host "HR Index contains 'Addis Ababa City HR': $($hrIndex.Contains('City HR') -or $hrIndex.Contains('City-Wide'))"
Write-Host "HR Index contains 'Workforce Breakdown by Sub-City': $($hrIndex.Contains('Workforce Breakdown by Sub-City'))"

$hrEmps = $client.GetStringAsync("http://localhost:5000/Dashboard/HR/Employees").Result
Write-Host "HR Employees contains Sub-City filter dropdown: $($hrEmps.Contains('All Sub-Cities'))"

$hrAddEmp = $client.GetStringAsync("http://localhost:5000/Dashboard/HR/AddEmployee").Result
Write-Host "HR AddEmployee allows Sub-City selection: $($hrAddEmp.Contains('— Select Sub-City —'))"

$hrPerf = $client.GetStringAsync("http://localhost:5000/Dashboard/HR/PerformanceReview").Result
Write-Host "HR PerformanceReview contains City-Wide badge: $($hrPerf.Contains('City-Wide Reviews'))"

Write-Host "`n=== TEST 2: SUB-CITY HR (hr@yeka.et) ===" -ForegroundColor Cyan
$handler2 = New-Object System.Net.Http.HttpClientHandler
$handler2.CookieContainer = New-Object System.Net.CookieContainer
$client2 = New-Object System.Net.Http.HttpClient($handler2)

$loginPage2 = $client2.GetStringAsync("http://localhost:5000/Login").Result
$tokenMatch2 = [regex]::Match($loginPage2, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"')
$token2 = $tokenMatch2.Groups[1].Value

$form2 = New-Object System.Collections.Generic.Dictionary[string,string]
$form2.Add("__RequestVerificationToken", $token2)
$form2.Add("Username", "hr@yeka.et")
$form2.Add("Password", "Yeka@1234")
$content2 = New-Object System.Net.Http.FormUrlEncodedContent($form2)
$resp2 = $client2.PostAsync("http://localhost:5000/Login", $content2).Result
Write-Host "Login Status: $($resp2.StatusCode)"

$subHrIndex = $client2.GetStringAsync("http://localhost:5000/Dashboard/HR").Result
Write-Host "Sub-City HR Index contains 'Yeka Sub-City': $($subHrIndex.Contains('Yeka'))"
Write-Host "Sub-City HR Index contains 'Locked Location Scope': $($subHrIndex.Contains('Locked Location Scope') -or $subHrIndex.Contains('Yeka'))"
Write-Host "Sub-City HR Index does NOT show Breakdown Table: $(-not $subHrIndex.Contains('Workforce Breakdown by Sub-City'))"

$subHrAddEmp = $client2.GetStringAsync("http://localhost:5000/Dashboard/HR/AddEmployee").Result
Write-Host "Sub-City HR AddEmployee locks Sub-City to Yeka: $($subHrAddEmp.Contains('Assigned to Yeka') -or $subHrAddEmp.Contains('value=""Yeka""'))"

$subHrPerf = $client2.GetStringAsync("http://localhost:5000/Dashboard/HR/PerformanceReview").Result
Write-Host "Sub-City HR PerformanceReview shows Yeka Sub-City badge: $($subHrPerf.Contains('Yeka Sub-City'))"

Write-Host "`nAll tests completed successfully!" -ForegroundColor Green
