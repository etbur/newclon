# Simple seed script
Write-Host "Seeding employees..." -ForegroundColor Cyan

$sqlFile = "Migrations\Seed_Employees_All_SubCities.sql"

if (-not (Test-Path $sqlFile)) {
    Write-Host "Error: SQL file not found" -ForegroundColor Red
    exit 1
}

# Try to find MySQL
$mysql = $null
$paths = @(
    "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe",
    "C:\xampp\mysql\bin\mysql.exe"
)

foreach ($p in $paths) {
    if (Test-Path $p) {
        $mysql = $p
        break
    }
}

if ($mysql) {
    Write-Host "Running seed script..." -ForegroundColor Yellow
    & $mysql -u root -proot yeka_cleaning -e "source $sqlFile"
    Write-Host "Done! Restart your app and test." -ForegroundColor Green
} else {
    Write-Host "MySQL not found. Run manually in MySQL Workbench:" -ForegroundColor Yellow
    Write-Host "  File: $sqlFile" -ForegroundColor White
}
