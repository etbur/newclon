# Fix Employee Search Issue - Sub-City Admin

**Issue:** Employee search in "Create User from Employee" modal returns no results or shows employees from all sub-cities.

**Root Cause:** The `employees` table is missing the `sub_city_id` column needed for sub-city filtering.

---

## 🚀 Quick Fix (Run This First)

### Option 1: Run Migration Script (Recommended)

```powershell
# Navigate to project directory
cd C:\Users\2M\Music\yeka-main\CleaningManagmentSystem

# Run the migration using MySQL command line
mysql -u root -p yeka_cleaning < Migrations/Add_SubCityId_To_Employees.sql
```

### Option 2: Manual SQL Commands

```sql
-- Connect to your database
USE yeka_cleaning;

-- Add sub_city_id column
ALTER TABLE employees 
ADD COLUMN sub_city_id INT NULL AFTER employment_status;

-- Add foreign key constraint
ALTER TABLE employees 
ADD CONSTRAINT fk_employees_sub_city 
FOREIGN KEY (sub_city_id) REFERENCES sub_cities(id) ON DELETE SET NULL;

-- Add performance index
CREATE INDEX idx_employees_sub_city 
ON employees(sub_city_id, employment_status);
```

---

## 📋 Step-by-Step Fix Guide

### Step 1: Verify Current State

Check if the column exists:

```sql
SELECT COUNT(*) as column_exists
FROM information_schema.COLUMNS 
WHERE TABLE_SCHEMA = 'yeka_cleaning' 
AND TABLE_NAME = 'employees' 
AND COLUMN_NAME = 'sub_city_id';
```

**Result:**
- `0` = Column doesn't exist (needs migration)
- `1` = Column exists (check data)

### Step 2: Run Migration

**Using MySQL Workbench:**
1. Open MySQL Workbench
2. Connect to `yeka_cleaning` database
3. Open the file: `CleaningManagmentSystem/Migrations/Add_SubCityId_To_Employees.sql`
4. Click "Execute" (⚡ icon)
5. Check for success message

**Using Command Line:**
```bash
mysql -u root -p yeka_cleaning < Migrations/Add_SubCityId_To_Employees.sql
```

**Using phpMyAdmin:**
1. Select `yeka_cleaning` database
2. Go to "SQL" tab
3. Copy-paste the migration script
4. Click "Go"

### Step 3: Assign Employees to Sub-Cities

Now you need to assign existing employees to their correct sub-cities.

#### Method A: Bulk Assignment by Department/Location

If employees have department names that indicate their sub-city:

```sql
-- Example: Assign based on department name
UPDATE employees e
SET e.sub_city_id = (
    SELECT id FROM sub_cities 
    WHERE LOWER(name) = 'yeka' LIMIT 1
)
WHERE LOWER(e.department) LIKE '%yeka%' 
AND e.sub_city_id IS NULL;

UPDATE employees e
SET e.sub_city_id = (
    SELECT id FROM sub_cities 
    WHERE LOWER(name) = 'bole' LIMIT 1
)
WHERE LOWER(e.department) LIKE '%bole%' 
AND e.sub_city_id IS NULL;

-- Repeat for other sub-cities...
```

#### Method B: Manual Assignment via SQL

```sql
-- Get list of sub-cities and their IDs
SELECT id, name, code FROM sub_cities ORDER BY name;

-- Assign specific employees to Yeka (sub_city_id = 3 for example)
UPDATE employees 
SET sub_city_id = 3 
WHERE id IN (1, 2, 3, 4, 5);  -- Replace with actual employee IDs

-- Or by name
UPDATE employees 
SET sub_city_id = 3 
WHERE first_name IN ('Hiwot', 'Abebe', 'Tigist');
```

#### Method C: Use HR Dashboard (Recommended)

Create a simple admin page to assign employees to sub-cities:

1. Go to HR Dashboard
2. Navigate to Employee Management
3. For each employee, select their sub-city from dropdown
4. Save changes

### Step 4: Verify Assignment

```sql
-- Check employee distribution
SELECT 
    COALESCE(sc.name, 'Unassigned') AS sub_city,
    COUNT(*) AS total_employees,
    SUM(CASE WHEN e.employment_status = 'Active' THEN 1 ELSE 0 END) AS active
FROM employees e
LEFT JOIN sub_cities sc ON sc.id = e.sub_city_id
GROUP BY sc.name
ORDER BY total_employees DESC;
```

**Expected Output:**
```
+-------------+------------------+--------+
| sub_city    | total_employees  | active |
+-------------+------------------+--------+
| Yeka        | 45               | 42     |
| Bole        | 38               | 35     |
| Arada       | 32               | 30     |
| Unassigned  | 5                | 2      |
+-------------+------------------+--------+
```

### Step 5: Test Employee Search

1. **Login as Sub-City Admin** (e.g., Yeka Admin)
2. **Navigate to:** Dashboard > Users > Add User
3. **Search for employee:** Type "Hiwot" or any employee name
4. **Verify:**
   - ✅ Only employees from Yeka sub-city appear
   - ✅ Each result shows "🏙 Yeka" badge
   - ✅ No employees from other sub-cities

5. **Login as City Admin**
6. **Search again** - should see employees from all sub-cities
7. **Verify:** Mixed sub-city badges (Yeka, Bole, Arada, etc.)

---

## 🔧 Troubleshooting

### Issue: "No employees found in your sub-city"

**Cause:** Employees exist but `sub_city_id` is NULL

**Fix:**
```sql
-- Check unassigned employees
SELECT id, CONCAT(first_name, ' ', last_name) AS name, department
FROM employees 
WHERE sub_city_id IS NULL 
AND employment_status = 'Active';

-- Assign them to correct sub-city
UPDATE employees 
SET sub_city_id = 3  -- Replace with correct sub-city ID
WHERE id IN (/* list of employee IDs */);
```

### Issue: Search shows employees from other sub-cities

**Cause:** `sub_city_id` assigned incorrectly

**Fix:**
```sql
-- Verify an employee's sub-city
SELECT 
    e.id,
    CONCAT(e.first_name, ' ', e.last_name) AS name,
    e.department,
    e.sub_city_id,
    sc.name AS sub_city_name
FROM employees e
LEFT JOIN sub_cities sc ON sc.id = e.sub_city_id
WHERE e.id = 123;  -- Replace with employee ID

-- Correct if wrong
UPDATE employees 
SET sub_city_id = 3  -- Correct sub-city ID
WHERE id = 123;
```

### Issue: "Column 'sub_city_id' doesn't exist" error

**Cause:** Migration didn't run or failed

**Fix:**
1. Check error logs from migration
2. Run migration script again
3. Verify database user has ALTER table permissions

```sql
-- Grant permissions if needed
GRANT ALTER, CREATE, INDEX ON yeka_cleaning.* TO 'your_user'@'localhost';
FLUSH PRIVILEGES;
```

### Issue: Foreign key constraint fails

**Cause:** Invalid `sub_city_id` values in data

**Fix:**
```sql
-- Find invalid sub-city IDs
SELECT DISTINCT e.sub_city_id
FROM employees e
LEFT JOIN sub_cities sc ON sc.id = e.sub_city_id
WHERE e.sub_city_id IS NOT NULL 
AND sc.id IS NULL;

-- Set invalid IDs to NULL
UPDATE employees 
SET sub_city_id = NULL 
WHERE sub_city_id NOT IN (SELECT id FROM sub_cities);

-- Then try adding foreign key again
ALTER TABLE employees 
ADD CONSTRAINT fk_employees_sub_city 
FOREIGN KEY (sub_city_id) REFERENCES sub_cities(id) ON DELETE SET NULL;
```

---

## 📊 Verification Checklist

After running the migration, verify everything works:

- [ ] `sub_city_id` column exists in `employees` table
- [ ] Foreign key constraint `fk_employees_sub_city` exists
- [ ] Index `idx_employees_sub_city` exists
- [ ] All active employees assigned to correct sub-cities
- [ ] Sub-city admin can search and see only their employees
- [ ] City admin can search and see all sub-city employees
- [ ] Developer admin can search and see all employees (including agency)
- [ ] Employee search results show sub-city badge
- [ ] "No employees found" message appears when sub-city has no employees

---

## 🎯 Quick Test Script

Run this to test the feature:

```sql
-- 1. Get a sub-city admin's session info
SELECT id, name, email, role, sub_city_id 
FROM users 
WHERE role IN ('superadmin', 'subcityadmin') 
AND sub_city_id > 0 
LIMIT 1;

-- 2. Get their sub-city's employees
SELECT 
    e.id,
    CONCAT(e.first_name, ' ', e.last_name) AS name,
    e.department,
    sc.name AS sub_city
FROM employees e
LEFT JOIN sub_cities sc ON sc.id = e.sub_city_id
WHERE e.sub_city_id = 3  -- Replace with actual sub-city ID
AND e.employment_status = 'Active'
ORDER BY e.first_name;

-- 3. Verify count matches
SELECT COUNT(*) AS employee_count
FROM employees 
WHERE sub_city_id = 3 
AND employment_status = 'Active';
```

---

## 💡 Best Practices

### When Adding New Employees

Always set `sub_city_id` when creating employees:

```sql
INSERT INTO employees (
    first_name, last_name, phone_number, email_address,
    department, employment_status, sub_city_id, created_at
) VALUES (
    'Hiwot', 'Mekonnen', '+251911234567', 'hiwot@yeka.et',
    'HR Department', 'Active', 3, NOW()  -- 3 = Yeka sub-city ID
);
```

### When Transferring Employees Between Sub-Cities

Update both `sub_city_id` and `department`:

```sql
UPDATE employees 
SET sub_city_id = 5,  -- New sub-city (e.g., Bole)
    department = 'Bole HR Department',
    updated_at = NOW()
WHERE id = 123;
```

### Agency Employees

Set `sub_city_id` to `NULL` for city-wide agency employees:

```sql
UPDATE employees 
SET sub_city_id = NULL
WHERE department LIKE '%Agency%' 
OR employment_type = 'Agency';
```

---

## 📞 Support

If you encounter issues after following this guide:

1. **Check application logs:** `CleaningManagmentSystem/logs/`
2. **Check database logs:** MySQL error log
3. **Verify database structure:** Run verification queries above
4. **Contact:** System administrator or developer

---

## 🔄 Rollback (If Needed)

If you need to remove the changes:

```sql
-- Remove foreign key
ALTER TABLE employees DROP FOREIGN KEY fk_employees_sub_city;

-- Remove index
DROP INDEX idx_employees_sub_city ON employees;

-- Remove column (WARNING: This deletes all sub-city assignments!)
ALTER TABLE employees DROP COLUMN sub_city_id;
```

**Note:** Only rollback if absolutely necessary. You'll lose all sub-city assignments!

---

**Status:** ✅ **Migration Ready**  
**Compatibility:** MySQL 5.7+, MariaDB 10.2+  
**Tested:** Development environment  
**Impact:** Improves sub-city admin user experience and data security
