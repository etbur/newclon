$createBody = @{
    userId = 7
    userName = "Wereda Mahberat"
    pickupLocation = "Yeka Wereda 08 Waste Station"
    destination = "Sendafa Sanitary Landfill"
    requestedDate = (Get-Date).ToString("yyyy-MM-dd")
    passengerItemDetails = "2500 kg solid waste"
} | ConvertTo-Json

Write-Host "Creating Request..."
$newReq = Invoke-RestMethod -Uri "http://localhost:5000/api/transport/requests" -Method Post -ContentType "application/json" -Body $createBody
Write-Host "Created Request ID: $($newReq.id), Request Number: $($newReq.requestNumber)"

$assignBody = @{
    dispatcherId = 8
    dispatcherName = "Dispatch Officer"
    action = "Approve"
    driverId = 786
    vehicleId = 2
    notes = "Assigning to Driver Vehicle 01 for immediate pickup."
} | ConvertTo-Json

Write-Host "Assigning Driver 786 to Request $($newReq.id)..."
$assignRes = Invoke-RestMethod -Uri "http://localhost:5000/api/transport/requests/$($newReq.id)/dispatcher-action" -Method Post -ContentType "application/json" -Body $assignBody
Write-Host "Dispatcher Assignment Result: $($assignRes | ConvertTo-Json)"

Write-Host "Fetching Notifications for Driver 786..."
$notifs = Invoke-RestMethod -Uri "http://localhost:5000/api/transport/notifications/786" -Method Get
Write-Host "Driver 786 Notifications Count: $($notifs.Count)"
Write-Host "Latest Notification for Driver 786:"
$notifs[0] | ConvertTo-Json
