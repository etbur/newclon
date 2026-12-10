# Test the employee search API endpoint
# Run this while the application is running

Write-Host "=== Testing Employee Search API ===" -ForegroundColor Cyan
Write-Host ""

$baseUrl = "http://localhost:5000"  # Adjust if your app runs on different port
$searchQuery = "Hiwot"  # Change this to test different searches

Write-Host "Testing URL: $baseUrl/admin/users/search-employees?q=$searchQuery" -ForegroundColor Yellow
Write-Host ""

try {
    # Make the API request
    $response = Invoke-WebRequest -Uri "$baseUrl/admin/users/search-employees?q=$searchQuery" -Method GET -UseBasicParsing
    
    Write-Host "Response Status: $($response.StatusCode)" -ForegroundColor Green
    Write-Host ""
    Write-Host "Response Content:" -ForegroundColor White
    $response.Content | ConvertFrom-Json | ConvertTo-Json -Depth 10
    
} catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    
    if ($_.Exception.Response) {
        $statusCode = $_.Exception.Response.StatusCode.value__
        Write-Host "Status Code: $statusCode" -ForegroundColor Red
        
        if ($statusCode -eq 401) {
            Write-Host ""
            Write-Host "Authentication required. You need to be logged in." -ForegroundColor Yellow
            Write-Host "Test from browser while logged in as sub-city admin instead." -ForegroundColor Yellow
        }
    }
}

Write-Host ""
Write-Host "=== Direct Browser Test ===" -ForegroundColor Cyan
Write-Host "1. Make sure the application is running (dotnet run)" -ForegroundColor White
Write-Host "2. Login as sub-city admin" -ForegroundColor White
Write-Host "3. Open browser developer tools (F12)" -ForegroundColor White
Write-Host "4. Go to Console tab" -ForegroundColor White
Write-Host "5. Paste this JavaScript:" -ForegroundColor White
Write-Host ""
Write-Host @"
fetch('/admin/users/search-employees?q=Hiwot')
  .then(r => r.json())
  .then(data => console.log('Results:', data))
  .catch(err => console.error('Error:', err));
"@ -ForegroundColor Cyan

Write-Host ""
Write-Host "Press any key to exit..." -ForegroundColor Gray
$null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")
