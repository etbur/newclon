[Reflection.Assembly]::LoadFrom("C:\Users\mezig\Videos\hr\yeka-main\CleaningManagmentSystem\bin3\Debug\net10.0\MySqlConnector.dll") | Out-Null
$conn = New-Object MySqlConnector.MySqlConnection("Server=localhost;Database=yeka_cleaning;User ID=root;Password=;")
$conn.Open()
$cmd = $conn.CreateCommand()
$cmd.CommandText = "SELECT id, name, email, role, password, is_default_password FROM users WHERE email LIKE '%citystaff%' OR role LIKE '%citystaff%'"
$reader = $cmd.ExecuteReader()
$found = $false
while ($reader.Read()) {
    $found = $true
    $id = $reader["id"]
    $name = $reader["name"]
    $email = $reader["email"]
    $role = $reader["role"]
    $pwd = $reader["password"]
    $def = $reader["is_default_password"]
    Write-Host "FOUND: ID=$id | Name=$name | Email=$email | Role=$role | Pwd=$pwd | DefPwd=$def"
}
if (-not $found) {
    Write-Host "NO CITYSTAFF USER FOUND IN DB!"
}
$conn.Close()
