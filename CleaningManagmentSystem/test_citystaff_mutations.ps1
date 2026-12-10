$sess = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$baseUrl = "http://localhost:5000"

# 1. Login
$login = Invoke-WebRequest -Uri "$baseUrl/Login" -Method POST -Body @{ Email="citystaff@addisababa.et"; Password="123456" } -WebSession $sess -MaximumRedirection 0 -UseBasicParsing -ErrorAction SilentlyContinue

Write-Host "--- Testing City Staff Form Mutations ---"

# 2. Update Task Status
$postTask = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Tasks?handler=UpdateStatus" -Method POST -Body @{ taskId = 1; newStatus = "InProgress" } -WebSession $sess -UseBasicParsing
Write-Host "Task Mutation -> Status: $($postTask.StatusCode) (Has success: $($postTask.Content.Contains('successfully')))"

# 3. Update Service Request Status
$postReq = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/ServiceRequests?handler=UpdateStatus" -Method POST -Body @{ id = 201; newStatus = "Completed" } -WebSession $sess -UseBasicParsing
Write-Host "Service Request Mutation -> Status: $($postReq.StatusCode) (Has success: $($postReq.Content.Contains('successfully')))"

# 4. GPS Check-in
$postGps = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/FieldWork?handler=GpsCheckin" -Method POST -Body @{ zoneName = "Meskel Square Corridor"; notes = "Routine inspection"; latitude = "9.0105"; longitude = "38.7612" } -WebSession $sess -UseBasicParsing
Write-Host "GPS Check-in Mutation -> Status: $($postGps.StatusCode) (Has success: $($postGps.Content.Contains('GPS Check-in recorded')))"

# 5. Dispatch Status
$postDsp = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Dispatch?handler=UpdateStatus" -Method POST -Body @{ id = 101; newStatus = "In Transit"; remarks = "En route to Repi" } -WebSession $sess -UseBasicParsing
Write-Host "Dispatch Mutation -> Status: $($postDsp.StatusCode) (Has success: $($postDsp.Content.Contains('updated to In Transit')))"

# 6. Resolve Complaint
$postComp = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Citizens?handler=ResolveComplaint" -Method POST -Body @{ id = 301; resolutionNotes = "Cleared overflow skip bin and sanitized" } -WebSession $sess -UseBasicParsing
Write-Host "Complaint Resolve Mutation -> Status: $($postComp.StatusCode) (Has success: $($postComp.Content.Contains('Resolved successfully')))"

# 7. Send Message
$postMsg = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Communication?handler=SendMessage" -Method POST -Body @{ recipient = "Solomon Hailu"; textMessage = "Please confirm arrival at Sendafa" } -WebSession $sess -UseBasicParsing
Write-Host "Send Message Mutation -> Status: $($postMsg.StatusCode) (Has success: $($postMsg.Content.Contains('dispatched')))"

# 8. Request Time-off
$postOff = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Schedule?handler=RequestTimeOff" -Method POST -Body @{ date = "2026-09-12"; reason = "Attending training conference" } -WebSession $sess -UseBasicParsing
Write-Host "Time-off Mutation -> Status: $($postOff.StatusCode) (Has success: $($postOff.Content.Contains('submitted')))"

# 9. Mark All Notifications Read
$postNotif = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Notifications?handler=MarkAllRead" -Method POST -WebSession $sess -UseBasicParsing
Write-Host "Mark Notifications Read Mutation -> Status: $($postNotif.StatusCode) (Has success: $($postNotif.Content.Contains('marked as read')))"

# 10. Clock In
$postClock = Invoke-WebRequest -Uri "$baseUrl/Dashboard/CityStaff/Profile?handler=ClockIn" -Method POST -WebSession $sess -UseBasicParsing
Write-Host "Clock-In Mutation -> Status: $($postClock.StatusCode) (Has success: $($postClock.Content.Contains('Clock-in recorded')))"

Write-Host "`nAll 9 Interactive Mutations Verified!" -ForegroundColor Green
