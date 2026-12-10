# Quick Fix Steps - Employee Search Not Working

## Problem
Employee search in "Create User" modal shows no results when typing employee names.

## Root Cause
The `employees` table is missing the `sub_city_id` column OR employees are not assigned to sub-cities.

---

## 🔥 **IMMEDIATE FIX** (5 Minutes)

### Step 1: Check Database Connection

1. Open **MySQL Workbench** or **phpMyAdmin**
2. Connect to database: `yeka_cleaning`
3. Verify you can see the `employees` table

### Step 2: Run Diagnostic

Copy and paste this SQL into MySQL:

```sql
USE yeka_cleaning;

-- Check if column exists
SELECT COUNT(*) as has_column
FROM information_schema.COLUMNS 
WHERE TABLE_SCHEMA = 'yeka_cleaning' 
AND TABLE_NAME = 'employees' 
AND COLUMN_NAME = 'sub_city_id';

-- Check if employees exist
SELECT COUNT(*) as total_employees
FROM employees 
WHERE employment_status = 'Active';

-- Try searching for "Hiwot"
SELECT id, CONCAT(first_name, ' ', last_name) AS name, department, phone_number
FROM employees 
WHERE employment_status = 'Active'
AND (CONCAT(first_name, ' ', last_name) LIKE '%Hiwot%' 
     OR phone_number LIKE '%Hiwot%')
LIMIT 5;
```

### Step 3: Interpret Results

**If `has_column` = 0:**
- Column doesn't exist
- **FIX:** Go to Step 4

**If `total_employees` = 0:**
- No employees in database
- **FIX:** Add employees first through HR module

**If search returns results:**
- Employees exist but column missing
- **FIX:** Go to Step 4

### Step 4: Add Missing Column

Run this SQL:

```sql
USE yeka_cleaning;

-- Add the column
ALTER TABLE employees 
ADD COLUMN sub_city_id INT NULL 
AFTER employment_status;

-- Add foreign key
ALTER TABLE employees 
ADD CONSTRAINT fk_employees_sub_city 
FOREIGN KEY (sub_city_id) 
REFERENCES sub_cities(id) 
ON DELETE SET NULL;

-- Add index for performance
CREATE INDEX idx_employees_sub_city 
ON employees(sub_city_id, employment_status);
```

### Step 5: Assign Employees to Sub-Cities

**Get Yeka sub-city ID:**
```sql
SELECT id FROM sub_cities WHERE LOWER(name) = 'yeka';
-- Let's say it returns: 3
```

**Assign all employees to Yeka (temporary fix):**
```sql
UPDATE employees 
SET sub_city_id = 3  -- Replace 3 with actual Yeka ID
WHERE sub_city_id IS NULL 
AND employment_status = 'Active';
```

### Step 6: Test

1. **Rebuild application:**
   ```powershell
   cd CleaningManagmentSystem
   dotnet build
   dotnet run
   ```

2. **Login as Yeka sub-city admin**

3. **Go to:** Users > Add User

4. **Type:** "Hiwot" (or any employee name)

5. **Expected:** Employee appears in dropdown with "🏙 Yeka" badge

---

## ✅ Verification

After fix, you should see:

```
┌─────────────────────────────────────────┐
│ Quick-fill from Employee Record         │
│ Hiwot Mekonnen_                         │
│                                         │
│ ┌───────────────────────────────────┐  │
│ │ **Hiwot Mekonnen**                │  │
│ │ [HR Department] [🏙 Yeka] [No Acc]│  │
│ │ +251 911 234 567                  │  │
│ └───────────────────────────────────┘  │
└─────────────────────────────────────────┘
```

---

## 🆘 Still Not Working?

### Check #1: Application Running?
```powershell
# Make sure app is running
dotnet run
```

### Check #2: JavaScript Console Errors?

1. Open browser **Developer Tools** (F12)
2. Go to **Console** tab
3. Look for errors in red
4. Common errors:
   - `404` = API endpoint not found (check route)
   - `401` = Not logged in (login again)
   - `500` = Server error (check application logs)

### Check #3: Test API Directly

**In browser console (F12), paste:**
```javascript
fetch('/admin/users/search-employees?q=test')
  .then(r => r.json())
  .then(data => {
    console.log('API Response:', data);
    if (data.length === 0) {
      console.warn('No results - employees might not be assigned to your sub-city');
    } else {
      console.log('Found employees:', data.length);
    }
  })
  .catch(err => console.error('API Error:', err));
```

### Check #4: Application Logs

```powershell
# Check logs for errors
Get-Content "CleaningManagmentSystem/logs/application-*.log" -Tail 50
```

---

## 📋 Common Issues & Solutions

| Problem | Solution |
|---------|----------|
| "Column 'sub_city_id' doesn't exist" | Run Step 4 again |
| "No employees found in your sub-city" | Run Step 5 to assign employees |
| Empty dropdown (no results) | Check employees have `sub_city_id = 3` (Yeka) |
| Shows employees from other sub-cities | Check `sub_city_id` values are correct |
| JavaScript error in console | Clear browser cache and reload |
| 401 Unauthorized | Logout and login again |

---

## 🎯 Quick Test SQL

Run this to verify everything:

```sql
USE yeka_cleaning;

-- Should return your employees
SELECT 
    e.id,
    CONCAT(e.first_name, ' ', e.last_name) AS name,
    e.department,
    sc.name AS sub_city,
    CASE WHEN e.user_id IS NULL THEN 'No Account' ELSE 'Has Account' END AS account
FROM employees e
LEFT JOIN sub_cities sc ON sc.id = e.sub_city_id
WHERE e.employment_status = 'Active'
AND e.sub_city_id = 3  -- Yeka's ID
ORDER BY e.first_name;
```

Expected output:
```
+----+------------------+----------------+-----------+-------------+
| id | name             | department     | sub_city  | account     |
+----+------------------+----------------+-----------+-------------+
| 1  | Hiwot Mekonnen   | HR Department  | Yeka      | No Account  |
| 2  | Abebe Kebede     | Finance        | Yeka      | Has Account |
+----+------------------+----------------+-----------+-------------+
```

---

## 📞 Need More Help?

1. Run: `CleaningManagmentSystem/test_employee_search.sql` (full diagnostic)
2. Check: Application logs in `logs/` folder
3. Screenshot: Any error messages
4. Contact: System administrator with:
   - Error message
   - What you tried
   - Diagnostic results

---

**Last Updated:** 2024  
**Estimated Fix Time:** 5-10 minutes  
**Difficulty:** Easy (copy-paste SQL)
