# PowerShell script to run the employee sub_city_id migration
# Run this from CleaningManagmentSystem directory

Write-Host "=== Yeka Cleaning - Employee Migration Script ===" -ForegroundColor Cyan
Write-Host ""

# Database configuration
$dbServer = "localhost"
$dbName = "yeka_cleaning"
$dbUser = "root"
$dbPassword = "root"

Write-Host "Connecting to database: $dbName at $dbServer" -ForegroundColor Yellow

# Check if MySQL is accessible
try {
    # Try using mysql command
    $mysqlPath = "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe"
    
    if (Test-Path $mysqlPath) {
        Write-Host "Found MySQL at: $mysqlPath" -ForegroundColor Green
        
        # Run the migration
        Write-Host "Running migration script..." -ForegroundColor Yellow
        & $mysqlPath -u $dbUser -p$dbPassword $dbName -e "source Migrations/Add_SubCityId_To_Employees.sql"
        
        if ($LASTEXITCODE -eq 0) {
            Write-Host "Migration completed successfully!" -ForegroundColor Green
        } else {
            Write-Host "Migration failed with exit code: $LASTEXITCODE" -ForegroundColor Red
        }
    } else {
        Write-Host "MySQL not found at default location." -ForegroundColor Red
        Write-Host "Please run the SQL manually:" -ForegroundColor Yellow
        Write-Host "1. Open MySQL Workbench or phpMyAdmin" -ForegroundColor White
        Write-Host "2. Connect to 'yeka_cleaning' database" -ForegroundColor White
        Write-Host "3. Run the file: Migrations/Add_SubCityId_To_Employees.sql" -ForegroundColor White
    }
} catch {
    Write-Host "Error: $_" -ForegroundColor Red
    Write-Host ""
    Write-Host "Alternative: Run SQL manually" -ForegroundColor Yellow
    Write-Host "Copy and paste this SQL into your MySQL client:" -ForegroundColor White
    Write-Host ""
    
    $sql = @"
USE yeka_cleaning;

ALTER TABLE employees ADD COLUMN sub_city_id INT NULL AFTER employment_status;

ALTER TABLE employees 
ADD CONSTRAINT fk_employees_sub_city 
FOREIGN KEY (sub_city_id) REFERENCES sub_cities(id) ON DELETE SET NULL;

CREATE INDEX idx_employees_sub_city ON employees(sub_city_id, employment_status);

SELECT 'Migration completed' AS status;
"@
    
    Write-Host $sql -ForegroundColor Cyan
}

Write-Host ""
Write-Host "Press any key to exit..." -ForegroundColor Gray
$null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")
