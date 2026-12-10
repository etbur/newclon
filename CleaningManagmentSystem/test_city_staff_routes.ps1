$ErrorActionPreference = 'Continue'
$baseUrl = "http://localhost:5000"

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "   AUDITING CITY STAFF PORTAL & SIDEBAR STRUCTURE         " -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$loginSuccess = $false

try {
    $login = Invoke-WebRequest -Uri "$baseUrl/Login" -Method POST -Body @{ Email = "citystaff@addisababa.et"; Password = "123456" } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing
    $loginSuccess = ($login.StatusCode -eq 302 -or $login.StatusCode -eq 200)
} catch {
    if ($_.Exception.Response -and $_.Exception.Response.StatusCode.value__ -eq 302) {
        $loginSuccess = $true
    }
}

if (-not $loginSuccess) {
    Write-Host "❌ Login failed for citystaff@addisababa.et" -ForegroundColor Red
    exit 1
}

Write-Host "✅ [PASS] Successfully authenticated as citystaff@addisababa.et" -ForegroundColor Green

$routes = @(
    "/Dashboard/CityStaff/Index",
    "/Dashboard/CityStaff/Tasks?status=Assigned",
    "/Dashboard/CityStaff/Tasks?status=InProgress",
    "/Dashboard/CityStaff/Tasks?status=Completed",
    "/Dashboard/CityStaff/Tasks?status=Pending",
    "/Dashboard/CityStaff/ServiceRequests?status=New",
    "/Dashboard/CityStaff/ServiceRequests?status=Assigned",
    "/Dashboard/CityStaff/ServiceRequests?status=InProgress",
    "/Dashboard/CityStaff/ServiceRequests?status=Completed",
    "/Dashboard/CityStaff/FieldWork?tab=Today",
    "/Dashboard/CityStaff/FieldWork?tab=Visits",
    "/Dashboard/CityStaff/FieldWork?tab=Locations",
    "/Dashboard/CityStaff/FieldWork?tab=GpsCheckin",
    "/Dashboard/CityStaff/Dispatch?tab=Assignments",
    "/Dashboard/CityStaff/Dispatch?tab=PickupDelivery",
    "/Dashboard/CityStaff/Dispatch?tab=Status",
    "/Dashboard/CityStaff/Citizens?tab=List",
    "/Dashboard/CityStaff/Citizens?tab=Complaints",
    "/Dashboard/CityStaff/Citizens?tab=Feedback",
    "/Dashboard/CityStaff/Reports?period=Daily",
    "/Dashboard/CityStaff/Reports?period=Weekly",
    "/Dashboard/CityStaff/Reports?period=Monthly",
    "/Dashboard/CityStaff/Reports?period=Performance",
    "/Dashboard/CityStaff/Communication?tab=Messages",
    "/Dashboard/CityStaff/Communication?tab=Announcements",
    "/Dashboard/CityStaff/Communication?tab=Notifications",
    "/Dashboard/CityStaff/Schedule",
    "/Dashboard/CityStaff/Notifications",
    "/Dashboard/CityStaff/Profile?tab=Attendance",
    "/Dashboard/CityStaff/Profile?tab=Documents"
)

$passed = 0
$failed = 0

foreach ($r in $routes) {
    try {
        $resp = Invoke-WebRequest -Uri "$baseUrl$r" -WebSession $sess -UseBasicParsing
        if ($resp.StatusCode -eq 200 -and $resp.Content.Length -gt 100 -and -not $resp.Content.Contains("An unhandled exception")) {
            Write-Host "  ✅ [200 OK] $r ($($resp.Content.Length) bytes)" -ForegroundColor Green
            $passed++
        } else {
            Write-Host "  ❌ [$($resp.StatusCode)] $r" -ForegroundColor Red
            $failed++
        }
    } catch {
        Write-Host "  ❌ [ERROR] $r : $($_.Exception.Message)" -ForegroundColor Red
        $failed++
    }
}

Write-Host "`n==========================================================" -ForegroundColor Cyan
Write-Host "   RESULTS: $passed Passed, $failed Failed out of $($routes.Count)" -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan
